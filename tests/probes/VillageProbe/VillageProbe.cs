using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Events;
using PlaceKit.People;
using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Villages;

namespace VillageProbe;

public class VillageProbe : Mod;

/// <summary>Looks at the coast with its villages once a player is there. Writes "number what value" to $VILLAGES/report.txt. Only with VILLAGES set.</summary>
public partial class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("VILLAGES");

	private static readonly bool OnlyEvents = Environment.GetEnvironmentVariable("VILLAGE_EVENTS") == "1";

	private static readonly bool IsRenewed = Environment.GetEnvironmentVariable("VILLAGE_RENEW") == "1";
	private static readonly Point mark = new(60, 60); // In the sky, where nothing is built.

	public override void PostSetupContent()
	{
		if (IsRenewed)
			WorldTravel.Renewal.Request(ModContent.GetInstance<VillageCoast>());
	}

	private readonly List<string> lines = new();
	private IEnumerator<int> steps; // Each step says how many updates to wait.
	private int wait = 60;

	public override void PostUpdateEverything()
	{
		if (Folder == null || !(IsDeep ? SubworldSystem.IsActive<VillageDeep>() : SubworldSystem.IsActive<VillageCoast>()) || !Main.player.Any(player => player.active) || --wait > 0)
			return;
		steps ??= (IsDeep ? DeepSteps() : Steps()).GetEnumerator();
		wait = steps.MoveNext() ? steps.Current : int.MaxValue;
	}

	private void Say(string number, string what, object value)
	{
		lines.Add($"{number}\t{what}\t{FormattableString.Invariant($"{value}")}");
		File.AppendAllText(Folder + "/progress.txt", $"{DateTime.Now:T} {lines[^1]}\n");
	}

	private static Player Visitor => Main.player.First(player => player.active);

	private static void Visit(Place place)
	{
		Visitor.Bottom = place.SpotsOf("square").First().World;
		Visitor.velocity = Vector2.Zero;
		Visitor.statLife = Visitor.statLifeMax2;
	}

	private IEnumerable<int> Steps()
	{
		if (IsRenewed)
		{
			Say("C4", "the old world is still there", Main.tile[mark.X, mark.Y].HasTile ? 1 : 0);
			Say("C4", "villages missing in the new world", 5 - Atlas.All.Count(place => place.Is("village")));
			WorldGen.PlaceTile(mark.X, mark.Y, TileID.Stone, true, true);
			Finish("renewed");
			yield break;
		}
		if (File.Exists(Folder + "/people.txt"))
		{
			Say("U8", "a tile that is lost after a restart", Main.tile[mark.X, mark.Y].HasTile ? 0 : 1);
			Say("U8", "people who are different after a restart", string.Join("\n", People()) == File.ReadAllText(Folder + "/people.txt") ? 0 : 1);
			Finish("again");
			yield break;
		}
		WorldGen.PlaceTile(mark.X, mark.Y, TileID.Stone, true, true);
		Dump();
		LookAround();
		CheckMonsters();
		File.WriteAllText(Folder + "/people.txt", string.Join("\n", People()));
		File.WriteAllLines(Folder + "/first.txt", lines);

		Place tested = Atlas.All.First(place => place.Is("market"));
		foreach (int pause in OnlyEvents ? Events(tested).Concat(LookAtLaw(tested)) : Days())
			yield return pause;
		Finish("report");
	}

	/// <summary>Everybody goes to bed, and in the morning from there to work: on foot, up and down stairs, ropes and cliffs. Many updates at once, so it is fast.</summary>
	private IEnumerable<int> Days()
	{
		int[] guests = { NPCID.Guide, NPCID.TravellingMerchant, NPCID.TownCat, NPCID.SkeletonMerchant, NPCID.BoundGoblin };
		List<NPC> arrived = guests.Select(type => NPC.NewNPCDirect(null, (int)Main.player.First(player => player.active).Center.X, 200 * 16, type)).ToList();
		foreach (NPC guest in arrived)
			guest.UpdateNPC(guest.whoAmI);
		Say("C3", "people of the main world who stay", arrived.Count(guest => guest.active));
		NPC slime = NPC.NewNPCDirect(null, (int)Main.player.First(player => player.active).Center.X, 200 * 16, NPCID.BlueSlime);
		slime.UpdateNPC(slime.whoAmI);
		Say("C3", "a monster that is sent away", slime.active ? 0 : 1);
		slime.active = false;
		foreach (Place place in Atlas.All)
		{
			(Main.dayTime, Main.time) = (true, 20000);
			var people = place.Get<Population>();
			List<Resident> bodies = new();
			List<NPC> sheep = new();
			var homes = place.SpotsOf("sheep").ToList();
			for (int i = 0; i < 300 && (bodies.Count < people.All.Count || sheep.Count < homes.Count); i++) // The place that the simulated player reports itself can arrive late.
			{
				Visit(place);
				yield return 1;
				bodies = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident body && body.Home == place).Select(npc => (Resident)npc.ModNPC).ToList();
				sheep = Main.npc.Where(npc => npc.active && npc.type == ModContent.NPCType<Sheep>() && place.Area.Contains(npc.Center.ToTileCoordinates())).ToList();
			}
			Say("U5", $"{place.Name}: people who do not appear", people.All.Count - bodies.Count);
			Say("U9", $"{place.Name}: sheep too few or too many", Math.Abs(homes.Count - sheep.Count));
			float farthest = 0;
			for (int i = 0; i < 60 * 60 && sheep.Count > 0; i++) // A minute of their life.
			{
				sheep.ForEach(npc => npc.UpdateNPC(npc.whoAmI));
				farthest = Math.Max(farthest, sheep.Max(npc => homes.Min(home => Vector2.Distance(home.Tile.ToWorldCoordinates(8, 0), npc.Bottom) / 16)));
			}
			Say("U9", $"{place.Name}: sheep outside of their pasture", farthest > 4 ? 1 : 0);
			if (homes.Count > 0)
				Say("U9", $"{place.Name}: sheep that never walk", farthest < 1 ? 1 : 0);
			place.Get<Happening>().Stop(); // A raid can begin by chance, and then everybody hides instead.
			Walk(place, bodies, "bed", false, 10000, body => body.Habit is Patrol || IsInBed(body)); // One guard stays up.
			Walk(place, bodies, "work", true, 16000, body => body.HasArrived && body.Habit is Work);
		}
	}

	/// <param name="longest">Seconds. Across a whole village it takes about 60.</param>
	private void Walk(Place place, List<Resident> bodies, string where, bool isDay, double time, Func<Resident, bool> isThere, int longest = 80, string number = "U5")
	{
		(Main.dayTime, Main.time, Main.raining) = (isDay, time, false);
		var before = bodies.ToDictionary(body => body, body => body.NPC.Bottom);
		var ways = new Dictionary<Resident, string>(); // To understand why somebody is stuck.
		int jumps = 0, updates = 0, begun = Paths.Planner?.Begun ?? 0;
		long begin = System.Diagnostics.Stopwatch.GetTimestamp();
		for (; updates < longest * 60 && (updates < 120 || !bodies.All(isThere)); updates++)
		{
			Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			foreach (Resident body in bodies)
			{
				if (updates % 60 == 0)
					ways[body] = Walker.Of(body.NPC).ToString();
				body.NPC.UpdateNPC(body.NPC.whoAmI);
				if (Vector2.Distance(before[body], body.NPC.Bottom) > 40)
				{
					jumps++;
					Say("info", $"{body.Persona.Job.Name} was brought to {where} from {before[body] / 16} to", $"{body.NPC.Bottom / 16}, on the way: {ways[body]}");
				}
				before[body] = body.NPC.Bottom;
			}
		}
		Say(number, $"{place.Name}: people who do not get to {where} on foot in {longest} s", bodies.Count(body => !isThere(body)) + jumps);
		Say("info", $"{place.Name} to {where}", FormattableString.Invariant($"{updates / 60} s, {System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMilliseconds / updates:0.000} ms per update, {(Paths.Planner?.Begun ?? 0) - begun} maps of the way for {bodies.Count} people"));
		foreach (Resident body in bodies.Where(body => !isThere(body)))
			Say("info", $"{body.Persona.Job.Name} {body.Habit.Name} is late, at", body.NPC.Bottom / 16);
	}

	private IEnumerable<int> Events(Place tested)
	{
		// Layer 4 without a special case: an attack and a festival at the same place.
		(Main.dayTime, Main.time) = (true, 20000);
		foreach (PlaceEvent what in new PlaceEvent[] { ModContent.GetInstance<GoblinRaid>(), ModContent.GetInstance<VillageFestival>() })
		{
			bool fits = Atlas.All.All(what.Fits);
			Say("U7", $"{what.Name} does not fit everywhere", fits ? 0 : 1);
			tested.Get<Happening>().Start(what);
			Say("U7", $"{what.Name} does not begin", tested.Get<Happening>().Event == what ? 0 : 1);
			int most = 0, seconds = 0;
			for (; tested.Get<Happening>().Event != null && seconds < 100; seconds++)
			{
				Visit(tested);
				most = Math.Max(most, Main.npc.Count(npc => npc.active && npc.ModNPC is RaidingGoblin));
				if (what is VillageFestival && seconds == 25)
					break;
				if (seconds > 12)
				{
					foreach (NPC npc in Main.npc.Where(npc => npc.active && npc.ModNPC is RaidingGoblin && npc.Distance(Visitor.Center) < 700))
						npc.SimpleStrikeNPC(40, 1);
				}
				yield return 60;
			}
			if (what is GoblinRaid)
			{
				Say("U7", "attack without goblins", most > 0 ? 0 : 1);
				Say("U7", "attack does not end", tested.Get<Happening>().Event == null ? 0 : 1);
				Say("info", "seconds of the attack", seconds);
			}
			else
			{
				Vector2 square = tested.SpotsOf("square").First().World;
				int there = Main.npc.Count(npc => npc.active && npc.ModNPC is Resident body && body.Home == tested && npc.Distance(square) < 30 * 16);
				for (int i = 0; i < 40 && there == 0 && tested.Get<Happening>().Event != null; i++) // On a slow computer they are still on their way.
				{
					yield return 60;
					there = Main.npc.Count(npc => npc.active && npc.ModNPC is Resident body && body.Home == tested && npc.Distance(square) < 30 * 16);
				}
				Say("U7", "festival without people at the square", there > 0 ? 0 : 1);
				Say("info", "people at the square", there);
			}
			tested.Get<Happening>().Stop();
		}
	}

	private void Finish(string name)
	{
		File.WriteAllLines($"{Folder}/{name}.new", lines);
		File.Move($"{Folder}/{name}.new", $"{Folder}/{name}.txt", true);
	}

	private static bool IsInBed(Resident body)
	{
		Point bed = body.Home.SpotsOf("bed").ElementAt(body.Persona.Bed).Tile;
		return body.HasArrived && Math.Abs(body.NPC.Bottom.Y - bed.Y * 16) < 20 && Math.Abs(body.NPC.Center.X - bed.X * 16 - 8) < 24;
	}

	private static IEnumerable<string> People() => Atlas.All.SelectMany(place => place.Get<Population>().All.Select(who => $"{place.Key} {place.Area} {who.Id} {who.Name} {who.Seed} {who.Bed} {who.Job.Name}"));

	// The finished world.

	private void LookAround()
	{
		Say("C2", "/travel does not find the villages", new[] { "village", "VILLAGECOAST", "coast" }.All(word => WorldTravel.TravelCommand.Find(word) == ModContent.GetInstance<WorldTravel.Villages.VillageCoast>()) ? 0 : 1);
		Say("C2", "/travel does not find the island, or finds a world that is not there", WorldTravel.TravelCommand.Find("island") == ModContent.GetInstance<WorldTravel.Island.Island>() && WorldTravel.TravelCommand.Find("moon") == null ? 0 : 1);
		Prepared.Look(Say);
		Say("U1", "villages missing", 5 - Atlas.All.Count(place => place.Is("village")));
		Say("V13", "villages without an altar", Atlas.All.Count(place => place.Is("village") && !place.Get<PlaceKit.Hearts.Heart>().IsStanding));
		Say("U1", "columns that cannot be walked from the pier to the last village", CannotWalk(out int stop));
		Say("info", "walked to", stop);
		bool[,] reached = Reach();
		var work = Atlas.All.SelectMany(place => place.Get<Population>().All.Select(who => who.Job)).ToHashSet();
		Say("U6", "jobs of our own that nobody has", PlaceContent.All<Job>().Cast<Job>().Count(job => job.Mod is WorldTravel.WorldTravel && job is not (Cook or TaxCollector or Mayor or Official) && !work.Contains(job))); // The first three are only in the town; EconomyDays counts them. Officials come later, see LookAtLaw.
		foreach (Place place in Atlas.All)
		{
			IReadOnlyList<Persona> people = place.Get<Population>().All;
			List<Spot> beds = place.SpotsOf("bed").ToList();
			Say("info", place.Key, $"{place.Area}, {people.Count} people, {beds.Count} beds, jobs {string.Join(" ", people.Select(who => who.Job.Name))}");
			var store = place.Get<PlaceKit.Orders.Storehouse>();
			Say("D3", $"{place.Name}: no storehouse with supplies", store.Items.Count() > 10 ? 0 : 1);
			PlaceKit.Orders.Blueprint plan = ModContent.GetInstance<WorldTravel.Villages.Cottage>().Draw(place);
			WorldTravel.Villages.Style style = WorldTravel.Villages.Style.Of(place);
			int[] things = { style.Bed, style.Door, style.Table, style.Platform };
			plan.Put(style.Platform, 5, plan.Height - 1);
			int[] drawn = { plan.ItemFor(7, plan.Height - 1, false), plan.ItemFor(1, plan.Height - 1, false), plan.ItemFor(3, plan.Height - 1, false), plan.ItemFor(5, plan.Height - 1, false) };
			Say("D6", $"{place.Name}: furniture of the cottage that is something else: {string.Join(" ", drawn)}, not {string.Join(" ", things)}", things.Zip(drawn).Count(pair => pair.First != pair.Second));
			Say("D6", $"{place.Name}: no ground for a new house", place.Get<PlaceKit.Orders.Buildings>().FindSite(ModContent.GetInstance<WorldTravel.Villages.Cottage>().Draw(place)) == null ? 1 : 0);
			if (place.Is("forest"))
			{
				var garden = place.Get<PlaceKit.Orders.Garden>();
				garden.Look();
				Say("D19", "planter boxes that are missing", 14 - garden.Boxes.Count);
				Say("D19", "herbs without a box of their own", 7 - garden.Boxes.Select(PlaceKit.Orders.Garden.SeedFor).Distinct().Count());
				Say("D18", "no trees that belong to the village", garden.Trees.Count > 2 ? 0 : 1);
			}
			Say("U4", $"{place.Name}: people without a bed of their own", people.Count - people.Where(who => who.Bed >= 0).Select(who => beds[who.Bed]).Distinct().Count());
			if (place.SpotsOf("mine").Any())
				Say("U10", "places in the mountains that do not look like snow", place.Spots.Count(spot => SnowAround(spot.Tile) < SceneMetrics.SnowTileThreshold));
			Say("U4", $"{place.Name}: fewer than 6 people", Math.Max(0, 6 - people.Count));
			Say("U4", $"{place.Name}: beds that are not there", beds.Count(bed => !IsFurniture(bed.Tile, TileID.Beds)));
			Say("U6", $"{place.Name}: without a guard", people.Any(who => who.Job is Guard) ? 0 : 1);
			Say("U6", $"{place.Name}: people without work here", people.Count(who => !place.SpotsOf(who.Job.Spot).Any()));
			Say("U1", $"{place.Name}: spots that cannot be reached", place.Spots.Count(spot => !Around(reached, spot.Tile)));
			foreach (Spot spot in place.Spots.Where(spot => !Around(reached, spot.Tile)))
				Say("info", $"unreachable {spot.Kind}", spot.Tile);
		}
	}

	private static bool IsFurniture(Point tile, int type) => Main.tile[tile.X, tile.Y - 1] is { HasTile: true } above && above.TileType == type;

	private static bool Around(bool[,] reached, Point tile)
	{
		for (int x = tile.X - 2; x <= tile.X + 1; x++)
		{
			if (reached[x, tile.Y - 1])
				return true;
		}
		return false;
	}

	private static bool IsWall(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && TileLoader.OpenDoorID(tile) < 0;

	/// <summary>Counts what the game counts to choose the background.</summary>
	private static int SnowAround(Point middle)
	{
		int count = 0;
		for (int x = middle.X - Main.buffScanAreaWidth / 2; x < middle.X + Main.buffScanAreaWidth / 2; x++)
		{
			for (int y = middle.Y - Main.buffScanAreaHeight / 2; y < middle.Y + Main.buffScanAreaHeight / 2; y++)
				count += Main.tile[x, y] is { HasTile: true, TileType: TileID.SnowBlock or TileID.IceBlock } ? 1 : 0;
		}
		return count;
	}

	private static bool IsRope(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && Main.tileRope[tile.TileType];

	private static bool CanStand(int x, int feet)
	{
		for (int y = feet - 3; y < feet; y++)
		{
			if (IsWall(x, y))
				return false;
		}
		return IsRope(x, feet) || Main.tile[x, feet] is { HasTile: true } tile && Main.tileSolid[tile.TileType];
	}

	/// <summary>Walks to the right like somebody who neither jumps nor digs: one row up at most.</summary>
	private static int CannotWalk(out int stop)
	{
		int feet = Main.spawnTileY, end = Atlas.All.Max(place => place.Area.Right);
		for (stop = Main.spawnTileX; stop < end; stop++)
		{
			int next = feet - 1;
			while (next < feet + 12 && !CanStand(stop, next))
				next++;
			if (next == feet + 12 && Enumerable.Range(stop - 3, 4).FirstOrDefault(x => IsRope(x, feet - 1)) is int rope and > 0) // Up a cliff.
			{
				for (next = feet - 1; IsRope(rope, next - 1); next--)
				{
				}
			}
			if (next == feet + 12)
				return end - stop;
			feet = next;
		}
		return 0;
	}

	/// <summary>Everything that can be reached without digging, with doors open. A place is the left foot of a player.</summary>
	private static bool[,] Reach()
	{
		var reached = new bool[Main.maxTilesX, Main.maxTilesY];
		var open = new Queue<Point>();
		Visit(Main.spawnTileX, Main.spawnTileY - 1);
		while (open.TryDequeue(out Point at))
		{
			Visit(at.X - 1, at.Y);
			Visit(at.X + 1, at.Y);
			Visit(at.X, at.Y - 1);
			Visit(at.X, at.Y + 1);
		}
		return reached;

		void Visit(int x, int y)
		{
			if (!WorldGen.InWorld(x, y, 30) || reached[x, y])
				return;
			for (int i = x; i < x + 2; i++)
			{
				for (int j = y - 2; j <= y; j++)
				{
					if (IsWall(i, j))
						return;
				}
			}
			reached[x, y] = true;
			open.Enqueue(new Point(x, y));
		}
	}

	/// <summary>For art/scripts/render_coast.py: size, spawn, then ten numbers for each tile.</summary>
	private static void Dump()
	{
		using var writer = new BinaryWriter(File.Create(Folder + "/tiles.bin"));
		foreach (int number in new[] { Main.maxTilesX, Main.maxTilesY, Main.spawnTileX, Main.spawnTileY })
			writer.Write(number);
		for (int y = 0; y < Main.maxTilesY; y++)
		{
			for (int x = 0; x < Main.maxTilesX; x++)
			{
				Tile tile = Main.tile[x, y];
				writer.Write((short)(tile.HasTile ? tile.TileType : -1));
				writer.Write((short)tile.WallType);
				writer.Write(tile.TileFrameX);
				writer.Write(tile.TileFrameY);
				writer.Write((short)tile.WallFrameX);
				writer.Write((short)tile.WallFrameY);
				writer.Write((short)tile.LiquidAmount);
				writer.Write((short)((tile.IsHalfBlock ? 5 : (int)tile.Slope) + 16 * tile.TileColor));
			}
		}
		File.WriteAllLines(Folder + "/names.txt", Enumerable.Range(TileID.Count, TileLoader.TileCount - TileID.Count).Select(type => $"{type} {TileLoader.GetTile(type).Texture} {(Main.tileSolid[type] ? 1 : 0)}"));
	}
}
