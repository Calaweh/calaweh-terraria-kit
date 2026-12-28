using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;
using Terraria.GameContent.Generation;
using Terraria.WorldBuilding;
using WorldKit.Lands;
using WorldKit.Segments;

namespace WorldProbe;

public class WorldProbe : Mod { }

/// <summary>Two or more small worlds beside each other.</summary>
public class LongTest : Subworld
{
	public static readonly int[] Seeds = (Environment.GetEnvironmentVariable("WORLD_SEEDS") ?? "11,22,11").Split(',').Select(int.Parse).ToArray();

	public override int Width => 4200 * Seeds.Length;
	public override int Height => 1200;
	public override bool ShouldSave => true;
	public override List<GenPass> Tasks => new() { new PassLegacy("Parts", (progress, _) =>
	{
		long start = Stopwatch.GetTimestamp();
		SegmentBuilder.Build(Seeds, 4200, progress);
		Recorder.Seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
		Recorder.Moved = LongMap.Segments.Select(one => Recorder.Mark(one.Left, one.Width)).ToArray();
	}) };
}

public class Snow : Land
{
	public override float Score(Patch patch) => patch.PartOf(Terraria.ID.TileID.SnowBlock, Terraria.ID.TileID.IceBlock);
}

public class Jungle : Land
{
	public override float Score(Patch patch) => patch.PartOf(Terraria.ID.TileID.Mud, Terraria.ID.TileID.JungleGrass);
}

public class Sea : Land
{
	public override float Score(Patch patch) => patch.ToSea < 60 ? 1 : 0;
}

public class Recorder : ModSystem
{
	public static double Seconds;
	public static ulong[] Moved = Array.Empty<ulong>();
	private static readonly List<List<(string Name, ulong Mark)>> passes = new();
	private const int Inside = 500, Below = 700; // Columns at the ends and rows that are compared. The sea and falling sand change the rest.
	private static readonly List<ulong> made = new();
	private readonly List<string> lines = new();
	private int time;

	public override void Load() => On_WorldGen.GenerateWorld += (orig, seed, progress) =>
	{
		orig(seed, progress);
		made.Add(Mark(0, Main.maxTilesX));
	};

	public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
	{
		var marks = new List<(string, ulong)>();
		passes.Add(marks);
		for (int i = tasks.Count; i > 0; i--)
		{
			string name = tasks[i - 1].Name;
			tasks.Insert(i, new PassLegacy("Mark", (_, _) => marks.Add((name, Mark(0, Main.maxTilesX)))));
		}
	}

	// What ruins are made of, before and after.
	private static readonly HashSet<int> ofRuins = new() { 41, 43, 44, 481, 482, 483, 38, 226, 237, 273, 10, 137, 21, 467 }, wallsOfRuins = new() { 0, 5, 87, 112, 147 };

	/// <summary>Of the land, without what becomes ruins.</summary>
	public static ulong Mark(int left, int width)
	{
		ulong mark = 14695981039346656037;
		for (int x = left + Inside; x < left + width - Inside; x++)
		{
			for (int y = 0; y < Below; y++)
			{
				Tile tile = Main.tile[x, y];
				bool isPlain = !tile.HasTile || ofRuins.Contains(tile.TileType);
				mark = (mark ^ (uint)(isPlain ? 0 : tile.TileType + 1) ^ (ulong)(Main.wallDungeon[tile.WallType] || wallsOfRuins.Contains(tile.WallType) ? 0 : tile.WallType) << 16) * 1099511628211;
			}
		}
		return mark;
	}

	private void Say(string requirement, string what, double value, double limit, string unit = "") => lines.Add(FormattableString.Invariant($"check\t{requirement}\t{what}\t{value}\t{limit}\t{unit}"));

	private void Check()
	{
		var parts = LongMap.Segments;
		Say("LW1", "parts that are missing", LongTest.Seeds.Length - parts.Count, 0);
		Say("LW1", "parts that are not as the game made them", parts.Select((one, i) => made[parts.Count - 1 - i] == Moved[i] ? 0 : 1).Sum(), 0);
		// Later steps of the game remember something of the world before, so plants, pots and gems may differ.
		string[] land = passes[0].Zip(passes[^1]).TakeWhile(two => two.First.Name != "Spider Caves").Where(two => two.First != two.Second).Select(two => two.First.Name).ToArray();
		lines.Add($"info\tsame land\t{passes[0].TakeWhile(one => one.Name != "Spider Caves").Count()} of {passes[0].Count} steps compared {string.Join(", ", land)}");
		Say("LW1", "steps that make another land from the same seed", land.Length, 0);
		CheckLands();
		Say("LW1", "time for one small part", Seconds / parts.Count, 25, "s");
		Say("LW7", "chests without their tile", Main.chest.Count(chest => chest != null && !(Main.tile[chest.x, chest.y].HasTile && Terraria.ID.TileID.Sets.IsAContainer[Main.tile[chest.x, chest.y].TileType])), 0);
		Say("LW7", "parts without chests", parts.Count(one => !Main.chest.Any(chest => chest != null && LongMap.At(chest.x)?.Left == one.Left)), 0);
		Say("LW4", "guides", Main.npc.Count(npc => npc.active && npc.type == Terraria.ID.NPCID.Guide), 1);
		CheckRuins(parts);
		var tag = new Terraria.ModLoader.IO.TagCompound();
		var map = ModContent.GetInstance<LongMap>();
		var before = parts.ToArray();
		map.SaveWorldData(tag);
		map.ClearWorld();
		map.LoadWorldData(tag);
		Say("LW7", "parts that are lost by saving", before.Except(LongMap.Segments).Count(), 0);
		Say("LW3", "places in the game that could not be changed", WorldKit.Seas.SeaRules.Missing, 0);
		foreach (Segment one in before.Skip(1))
		{
			int seam = one.Left, dry = 0, steps = 0, level = 0, last = 0;
			for (int x = seam - 100; x <= seam + 100; x++)
			{
				int water = 50;
				while (water < 900 && Main.tile[x, water].LiquidAmount == 0 && !WorldGen.SolidTile(x, water))
					water++;
				int floor = water;
				while (floor < 900 && !WorldGen.SolidTile(x, floor))
					floor++;
				dry += floor - water < 8 ? 1 : 0;
				if (last != 0)
					(steps, level) = (Math.Max(steps, Math.Abs(floor - last)), Math.Max(level, Math.Abs(water - top)));
				(last, top) = (floor, water);
			}
			Say("LW2", $"columns without deep water at {seam}", dry, 0);
			Say("LW2", $"highest step of the sea floor at {seam}", steps, 8);
			Say("LW2", $"highest step of the water at {seam}", level, 1);
			CheckCut(seam);
			Say("LW3", $"no ocean at {seam}", WorldGen.oceanDepths(seam, top + 5) && WorldGen.oceanDepths(seam - 200, top + 5) && !WorldGen.oceanDepths(seam + 1500, top + 5) ? 0 : 1, 0);
			Say("LW3", $"no monsters of the sea at {seam}", SeaMonsters(seam, top) > 0 ? 0 : 1, 0);
		}
	}

	/// <summary>Between two columns beside each other the ground changes a little everywhere. At a cut it changes much more.</summary>
	private void CheckCut(int seam)
	{
		const int near = 84, far = 300; // Nothing is new farther away, see SeamMixer.
		int first = (int)Main.worldSurface + 120, last = Main.maxTilesY - 10;
		static int Kind(Tile tile) => tile.HasTile && Main.tileSolid[tile.TileType] ? 1 : tile.LiquidAmount > 0 ? 2 : 0;
		double Changes(int x, int from, int to) => Enumerable.Range(from, to - from).Count(y => Kind(Main.tile[x, y]) != Kind(Main.tile[x + 1, y])) / (double)(to - from);
		foreach ((string name, int from, int to) in new[] { ("rock", first, Main.UnderworldLayer), ("hell", Main.UnderworldLayer, last) })
		{
			double[] others = Enumerable.Range(near, far - near).SelectMany(away => new[] { Changes(seam - away, from, to), Changes(seam + away, from, to) }).Order().ToArray();
			double usual = others[others.Length * 99 / 100]; // Caves of the game have straight sides too.
			(double most, int where) = Enumerable.Range(seam - near, 2 * near).Select(x => (Changes(x, from, to), x - seam)).Max();
			lines.Add(FormattableString.Invariant($"info\tcut\t{name} at {seam}: elsewhere {usual:0.000} of the rows change in the strongest columns, here {most:0.000} at {where}"));
			Say("LW8", $"how much stronger the strongest cut in the {name} is at {seam}", most / usual, 1.5);
		}
		int pools = 0; // Lava or water with a drop beside it.
		for (int x = seam - near; x < seam + near; x++)
		{
			for (int y = first; y < last - 1; y++)
				pools += Kind(Main.tile[x, y]) == 2 && (Kind(Main.tile[x, y + 1]) == 0 || Kind(Main.tile[x + 1, y]) == 0 && Kind(Main.tile[x + 1, y + 1]) == 0) ? 1 : 0;
		}
		Say("LW8", $"lava and water that hangs in the air at {seam}", pools, 400);
	}

	private void CheckRuins(IReadOnlyList<Segment> parts)
	{
		int altars = 0;
		foreach (Segment one in parts)
		{
			int untouched = 0, bricks = 0, shimmer = 0, temple = 0;
			for (int x = one.Left; x < one.Right; x++)
			{
				for (int y = 0; y < Main.maxTilesY; y++)
				{
					Tile tile = Main.tile[x, y];
					untouched += Ruins.IsUntouched(tile) ? 1 : 0;
					bricks += tile.HasTile && tile.TileType == Terraria.ID.TileID.GrayBrick ? 1 : 0;
					temple += tile.HasTile && tile.TileType == Terraria.ID.TileID.StoneSlab ? 1 : 0;
					shimmer += tile.LiquidAmount > 0 && tile.LiquidType == Terraria.ID.LiquidID.Shimmer ? 1 : 0;
					altars += tile.HasTile && tile.TileType == Terraria.ID.TileID.LihzahrdAltar ? 1 : 0;
				}
			}
			lines.Add($"info\truins\tfrom {one.Left}: {untouched} tiles as the game made them, {bricks} bricks and {temple} slabs, {shimmer} shimmer");
			if (one.Left == 0)
				Say("LW4", "no dungeon or no lake of shimmer in the first part", untouched > 5000 && shimmer > 50 ? 0 : 1, 0);
			else
			{
				Say("LW4", $"dungeon, temple and shimmer that are left in the part from {one.Left}", untouched, 0);
				Say("LW4", $"no ruins in the part from {one.Left}", bricks > 3000 && temple > 1000 ? 0 : 1, 0);
			}
		}
		Say("LW4", "altars of the temple, tiles", altars, 6);
		Say("LW4", "no altar at all", altars == 0 ? 1 : 0, 0);
	}

	private void CheckLands()
	{
		long start = Stopwatch.GetTimestamp();
		List<Patch> surface = Survey.Surface(), caves = Survey.Caves();
		double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		foreach (Segment one in LongMap.Segments)
			lines.Add($"info\tlands from {one.Left}\t{string.Join(" ", surface.Where(patch => LongMap.At(patch.Area.X)?.Left == one.Left).Select(patch => patch.Land?.Name ?? "-"))}; {caves.Count(patch => LongMap.At(patch.Area.X)?.Left == one.Left)} caves");
		foreach (Land land in new Land[] { ModContent.GetInstance<Snow>(), ModContent.GetInstance<Jungle>(), ModContent.GetInstance<Sea>() })
			Say("I23", $"parts without any {land.Name}", LongMap.Segments.Count(one => !surface.Any(patch => patch.Land == land && LongMap.At(patch.Area.X)?.Left == one.Left)), 0);
		Say("I23", "parts without a cave", LongMap.Segments.Count(one => !caves.Any(patch => LongMap.At(patch.Area.X)?.Left == one.Left)), 0);
		Say("I23", "ground in the sky or under the caves", surface.Count(patch => patch.Ground.Any(y => y < 120 || y > Main.rockLayer)), 0);
		Say("I23", "looking at the whole map", time, 3000, "ms");
	}

	private static int top;

	private static readonly int[] ofTheSea = { Terraria.ID.NPCID.Shark, Terraria.ID.NPCID.PinkJellyfish, Terraria.ID.NPCID.Crab, Terraria.ID.NPCID.Squid, Terraria.ID.NPCID.SeaSnail };

	private int SeaMonsters(int seam, int water)
	{
		Player player = Main.player.First(player => player.active);
		var before = player.position;
		int count = 0;
		var kinds = new Dictionary<int, int>();
		for (int i = 0; i < 30_000 && count < 3; i++)
		{
			player.position = new Microsoft.Xna.Framework.Vector2(seam * 16, (water + 30) * 16);
			NPC.SpawnNPC();
			foreach (NPC npc in Main.npc.Where(npc => npc.active && !npc.townNPC))
			{
				count += ofTheSea.Contains(npc.type) ? 1 : 0;
				kinds[npc.type] = kinds.GetValueOrDefault(npc.type) + 1;
				npc.active = false;
			}
		}
		player.position = before;
		lines.Add($"info\tmonsters\t{count} of the sea at {seam}: {string.Join(" ", kinds)}; {player.position / 16} active {player.active} {Main.maxTilesX} {Main.rightWorld}");
		return count;
	}

	public override void PostUpdateEverything()
	{
		if (Environment.GetEnvironmentVariable("WORLD") is not string folder || SubworldSystem.Current is not LongTest || ++time != 120)
			return;
		Check();
		lines.AddRange(new[] { $"info\tseconds\t{Seconds:0.0}", $"info\tsize\t{Main.maxTilesX} x {Main.maxTilesY}, surface {Main.worldSurface}, rock {Main.rockLayer}, spawn {Main.spawnTileX},{Main.spawnTileY}, chests {Main.chest.Count(chest => chest != null)}, memory {Environment.WorkingSet >> 20} MB" });
		lines.AddRange(LongMap.Segments.Select(one => $"info\tpart\t{one}"));
		foreach (Segment one in LongMap.Segments.Skip(1)) // Every tile beside a cut, to look at it.
		{
			const int near = 300;
			using var strip = new BinaryWriter(File.Create($"{folder}/seam-{one.Left}.bin"));
			strip.Write(2 * near);
			strip.Write(Main.maxTilesY);
			for (int x = one.Left - near; x < one.Left + near; x++)
			{
				for (int y = 0; y < Main.maxTilesY; y++)
				{
					Tile tile = Main.tile[x, y];
					strip.Write((short)(tile.HasTile ? tile.TileType : -1));
					strip.Write((short)tile.WallType);
					strip.Write((short)(tile.LiquidAmount > 0 ? 1 + tile.LiquidType : 0));
				}
			}
		}
		using (var file = new BinaryWriter(File.Create(folder + "/tiles.bin")))
		{
			const int step = 4;
			file.Write(Main.maxTilesX / step);
			file.Write(Main.maxTilesY / step);
			for (int x = 0; x < Main.maxTilesX / step * step; x += step)
			{
				for (int y = 0; y < Main.maxTilesY / step * step; y += step)
				{
					Tile tile = Main.tile[x, y];
					file.Write((short)(tile.HasTile ? tile.TileType : -1));
					file.Write((short)tile.WallType);
					file.Write((short)(tile.LiquidAmount > 0 ? 1 + tile.LiquidType : 0));
				}
			}
		}
		File.WriteAllLines(folder + "/report.new", lines);
		File.Move(folder + "/report.new", folder + "/report.txt", true);
	}
}
