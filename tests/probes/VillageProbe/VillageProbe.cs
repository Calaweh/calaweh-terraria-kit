using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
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
public class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("VILLAGES");

	private static readonly bool OnlyEvents = Environment.GetEnvironmentVariable("VILLAGE_EVENTS") == "1";

	private readonly List<string> lines = new();
	private IEnumerator<int> steps; // Each step says how many updates to wait.
	private int wait = 60;

	public override void PostUpdateEverything()
	{
		if (Folder == null || !SubworldSystem.IsActive<VillageCoast>() || !Main.player.Any(player => player.active) || --wait > 0)
			return;
		steps ??= Steps().GetEnumerator();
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
		if (File.Exists(Folder + "/people.txt"))
		{
			Say("U8", "people who are different after a restart", string.Join("\n", People()) == File.ReadAllText(Folder + "/people.txt") ? 0 : 1);
			Finish("again");
			yield break;
		}
		Dump();
		LookAround();
		File.WriteAllText(Folder + "/people.txt", string.Join("\n", People()));
		File.WriteAllLines(Folder + "/first.txt", lines);

		Place tested = Atlas.All.First(place => place.Is("market"));
		foreach (int pause in OnlyEvents ? Events(tested) : Night(tested))
			yield return pause;
		Finish("report");
	}

	private IEnumerable<int> Night(Place tested)
	{
		// Everybody goes to bed, and those who sleep upstairs climb there.
		(Main.dayTime, Main.time) = (true, 20000);
		Visit(tested);
		var bodies = new List<Resident>();
		int movedAway = 0; // The place that the simulated player reports itself can arrive after the first visit, on a slow computer.
		for (int i = 0; i < 600 && bodies.Count < tested.Get<Population>().All.Count; i++)
		{
			yield return 1;
			movedAway += Visitor.Distance(tested.SpotsOf("square").First().World) > 600 ? 1 : 0;
			Visit(tested);
			bodies = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident body && body.Home == tested).Select(npc => (Resident)npc.ModNPC).ToList();
		}
		Say("info", "times the visitor was sent away", movedAway);
		Say("U5", "people who do not appear", tested.Get<Population>().All.Count - bodies.Count);
		(Main.dayTime, Main.time) = (false, 10000);
		int jumps = 0, late = bodies.Count;
		var before = bodies.ToDictionary(body => body, body => body.NPC.Bottom);
		for (int i = 0; i < 55 * 60 && late > 0; i++)
		{
			Visit(tested);
			Main.time = 10000;
			foreach (Resident body in bodies)
			{
				if (Vector2.Distance(before[body], body.NPC.Bottom) > 40)
					jumps++;
				before[body] = body.NPC.Bottom;
			}
			late = bodies.Count(body => !IsInBed(body));
			yield return 1;
		}
		Say("U5", "people who did not get to their bed on foot in 55 s", late + jumps);
		foreach (Resident body in bodies.Where(body => !IsInBed(body)))
			Say("info", $"{body.Persona.DisplayName} at {body.NPC.Bottom / 16}, bed", tested.SpotsOf("bed").ElementAt(body.Persona.Bed).Tile);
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
		Say("U1", "villages missing", 5 - Atlas.All.Count(place => place.Is("village")));
		Say("U1", "columns that cannot be walked from the pier to the last village", CannotWalk(out int stop));
		Say("info", "walked to", stop);
		bool[,] reached = Reach();
		var work = Atlas.All.SelectMany(place => place.Get<Population>().All.Select(who => who.Job)).ToHashSet();
		Say("U6", "jobs of our own that nobody has", PlaceContent.All<Job>().Cast<Job>().Count(job => job.Mod is WorldTravel.WorldTravel && !work.Contains(job)));
		foreach (Place place in Atlas.All)
		{
			IReadOnlyList<Persona> people = place.Get<Population>().All;
			List<Spot> beds = place.SpotsOf("bed").ToList();
			Say("info", place.Key, $"{place.Area}, {people.Count} people, {beds.Count} beds, jobs {string.Join(" ", people.Select(who => who.Job.Name))}");
			Say("U4", $"{place.Name}: people without a bed of their own", people.Count - people.Where(who => who.Bed >= 0).Select(who => beds[who.Bed]).Distinct().Count());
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

	private static bool CanStand(int x, int feet)
	{
		for (int y = feet - 3; y < feet; y++)
		{
			if (IsWall(x, y))
				return false;
		}
		return Main.tile[x, feet] is { HasTile: true } tile && Main.tileSolid[tile.TileType];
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
				writer.Write((short)(tile.IsHalfBlock ? 5 : (int)tile.Slope));
			}
		}
		File.WriteAllLines(Folder + "/names.txt", Enumerable.Range(TileID.Count, TileLoader.TileCount - TileID.Count).Select(type => $"{type} {TileLoader.GetTile(type).Texture} {(Main.tileSolid[type] ? 1 : 0)}"));
	}
}
