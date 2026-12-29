using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace VillageProbe;

/// <summary>The town that is one building over a mine. Only with VILLAGE_WORLD=deep.</summary>
public partial class Recorder
{
	private static readonly bool IsDeep = Environment.GetEnvironmentVariable("VILLAGE_WORLD") == "deep";

	private IEnumerable<int> DeepSteps()
	{
		Dump();
		Place place = Atlas.All.FirstOrDefault(known => known.Is("deep"));
		Say("O1", "no town", place == null ? 1 : 0);
		if (place == null)
		{
			Finish("first");
			yield break;
		}
		LookAtTown(place);
		Prepared.Look(Say);
		Finish("first");
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") == "cycle")
		{
			foreach (int step in Cycle(place))
				yield return step;
			yield break;
		}
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") == "economy")
		{
			foreach (int step in EconomyDays(place))
				yield return step;
			yield break;
		}

		(Main.dayTime, Main.time) = (true, 16000);
		var people = place.Get<Population>();
		List<Resident> bodies = new();
		for (int i = 0; i < 600 && bodies.Count < people.All.Count; i++)
		{
			Visit(place);
			yield return 1;
			bodies = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident body && body.Home == place).Select(npc => (Resident)npc.ModNPC).ToList();
		}
		Say("O12", "people who do not appear", people.All.Count - bodies.Count);
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") == "ruin")
		{
			foreach (int step in Ruin(place, bodies))
				yield return step;
			Finish("report");
			yield break;
		}
		place.Get<Happening>().Stop();
		Board board = place.Get<Board>();
		board.All.ToList().ForEach(order => board.End(order, false));
		Walk(place, bodies, "bed", false, 10000, body => body.Habit is Patrol || body.Habit is Watch && body.HasArrived || IsInBed(body), 150, "O12");
		Walk(place, bodies, "work", true, 16000, body => body.HasArrived && body.Habit is Work or Watch, 150, "O12");

		// The mine.
		place.Get<Buildings>().RememberAll();
		int before = OreIn(place);
		var quarry = (Quarry)board.Post(new Quarry { Area = place.Area, Count = 1000 });
		for (int i = 0; i < 20 && quarry.Workers.Count < 6; i++)
		{
			(Main.dayTime, Main.time) = (true, 16000);
			yield return 20;
		}
		Say("O10", "miners who do not take the work", 6 - quarry.Workers.Count);
		var veins = quarry.Workers.ToDictionary(id => id, _ => 0);
		int seconds = 0;
		for (; seconds < 240; seconds++) // Four minutes at once.
		{
			for (int i = 0; i < 60; i++)
			{
				Tick(); // Much of the work is only done in some updates.
				Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
				foreach (Resident body in bodies)
					body.NPC.UpdateNPC(body.NPC.whoAmI);
			}
		}
		Say("O10", "less than 60 pieces of ore dug in 4 minutes", Math.Max(0, 60 - quarry.Dug));
		Say("O10", "less than 60 pieces of ore more in the storehouse", Math.Max(0, 60 - (OreIn(place) - before)));
		Say("info", "ore dug, and in the storehouse", $"{quarry.Dug}, {OreIn(place) - before}");
		foreach (Resident body in bodies.Where(body => body.Persona.Order == quarry))
			Say("info", $"miner at {body.NPC.Bottom / 16}, bag", string.Join(" ", body.Persona.Bag.Items.Select(item => $"{item.Name} {item.stack}")));
		Say("O10", "holes in the houses after the work", Buildings.CountMissing(place.Get<Buildings>().All[0].Plan, place.Get<Buildings>().All[0].At));
		var watch = System.Diagnostics.Stopwatch.StartNew();
		place.Get<Buildings>().CountMissing();
		Say("info", "looking for damage, ms", watch.Elapsed.TotalMilliseconds);
		foreach (int step in Wall(place, bodies))
			yield return step;
		// The boxes have nothing below them. The game checks that when something changes beside them, so all of them are asked here.
		int CountHay(int type)
		{
			int found = 0;
			for (int x = place.Area.Left; x < place.Area.Right; x++)
			{
				for (int y = place.Area.Top; y < place.Area.Bottom; y++)
				{
					if (Main.tile[x, y] is { HasTile: true } tile && tile.TileType == type)
					{
						WorldGen.TileFrame(x, y);
						found += Main.tile[x, y].HasTile ? 1 : 0;
					}
				}
			}
			return found;
		}
		(int rows, int hay) = (CountHay(ModContent.Find<ModTile>("WorldTravel/VillageHayBox").Type), CountHay(ModContent.Find<ModTile>("WorldTravel/VillageWheat").Type));
		Say("O29", "blocks of the planter boxes and the hay that are missing", Math.Abs(72 - rows) + Math.Abs(14 * 12 - hay));
		place.Get<Garden>().Look();
		Point[] boxes = place.Get<Garden>().Boxes.ToArray();
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") == null)
			Say("O31", "no planter boxes, or more than 12", boxes.Length is > 0 and <= 12 ? 0 : 1);
		// The check of the wall has ended all orders, also that of the herbalist with seeds in the bag.
		int Bare() => boxes.Count(box => !Main.tile[box.X, box.Y - 1].HasTile);
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") != null) // The short run has not waited for the first sowing.
		{
			foreach (Point box in boxes.Where(box => !Main.tile[box.X, box.Y - 1].HasTile))
			{
				var seed = new Item(Garden.SeedFor(box));
				WorldGen.PlaceTile(box.X, box.Y - 1, seed.createTile, true, true, -1, seed.placeStyle);
			}
		}
		if (boxes.Length > 0) // So that it is always seen whether somebody sows again.
		{
			Point plucked = boxes[0];
			if (Main.tile[plucked.X, plucked.Y - 1].HasTile)
				WorldGen.KillTile(plucked.X, plucked.Y - 1, noItem: true);
			// The only seeds of this kind are in the bag of the gardener who comes last. Work that goes to anybody else leads to nothing.
			int seed = Garden.SeedFor(plucked);
			var store = place.Get<Storehouse>();
			store.Take(seed, store.Count(seed));
			foreach (Persona who in people.All)
				who.Bag.Take(seed, who.Bag.Count(seed));
			people.All.Last(who => who.Job.Gardens && who.Down == 0).Bag.Add(seed, boxes.Count(box => Garden.SeedFor(box) == seed && !Main.tile[box.X, box.Y - 1].HasTile));
		}
		(int bare, int waited) = (Bare(), 0);
		for (; waited < 120 && Bare() > 0; waited++)
		{
			Atlas.UpdateSecond(place); // Here work is given out.
			Live(bodies, 1, () => false);
		}
		Say("info", "boxes without a herb after the other checks, and seconds until all are sown", $"{bare}, {waited}");
		if (Bare() > 0)
		{
			Say("info", "state, and orders", $"{place.State.Name} normal {place.State.IsNormal}; {string.Join("; ", place.Get<Board>().All.Select(order => $"{order.GetType().Name} age {order.Age} pause {order.Pause} by {string.Join(",", order.Workers.Select(id => people.ById(id)?.Job.Name))}"))}");
			foreach (Resident body in bodies.Where(body => body.Persona.Job.Gardens || body.Persona.Bag.Items.Any(Garden.IsSeed)))
				Say("info", $"{body.Persona.Job.Name} at {body.NPC.Bottom / 16}", $"habit {body.Habit?.GetType().Name}, order {body.Persona.Order?.GetType().Name}, {string.Join(" ", body.Persona.Bag.Items.Where(Garden.IsSeed).Select(item => $"{item.Name} {item.stack}"))}");
			Say("info", "empty", string.Join(" ", boxes.Where(box => !Main.tile[box.X, box.Y - 1].HasTile).Select(box => $"{box} kind {Lang.GetItemNameValue(Garden.SeedFor(box))}")));
			Say("info", "seeds in the storehouse", string.Join(" ", place.Get<Storehouse>().Items.Where(Garden.IsSeed).Select(item => $"{item.Name} {item.stack}")));
		}
		Say("O31", "boxes in which nobody has sown", Bare());
		Appear(place);
		Finish("report");
	}

	private static readonly System.Reflection.FieldInfo count = typeof(Main).GetField("_gameUpdateCount", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

	private static void Tick() => count.SetValue(null, Main.GameUpdateCount + 1);

	private static void Live(List<Resident> bodies, int seconds, Func<bool> isEnough)
	{
		for (int i = 0; i < seconds * 60 && !isEnough(); i++)
		{
			Tick();
			Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (npc.ModNPC is Resident body ? bodies.Contains(body) : !npc.friendly)
					npc.UpdateNPC(npc.whoAmI);
			}
			foreach (Projectile shot in Main.ActiveProjectiles)
				shot.Update(shot.whoAmI);
		}
	}

	/// <summary>Half of the city wall is blown up, and more of it while they already work.</summary>
	private IEnumerable<int> Ruin(Place place, List<Resident> bodies)
	{
		const int longest = 2400; // Seconds.
		Spot post = place.SpotsOf(Watch.Spot).First();
		int outside = post.Tile.X + 2, ground = post.Tile.Y;
		var buildings = place.Get<Buildings>();
		foreach (Order order in place.Get<Board>().All.ToList())
			place.Get<Board>().End(order, false);
		buildings.RememberAll();
		int before = buildings.CountMissing(), needed = 0;
		void Blow(int top, int bottom)
		{
			WorldGen.gen = true;
			for (int x = outside - 12; x <= outside; x++)
			{
				for (int y = ground - top; y < ground - bottom; y++)
				{
					WorldGen.KillTile(x, y, noItem: true);
					Main.tile[x, y].WallType = 0;
				}
			}
			WorldGen.gen = false;
		}
		Blow(4, 0);
		int broken = 0, left = int.MaxValue;
		float least = 1, most = 0;
		for (; needed < longest && left > before; needed++)
		{
			(Main.dayTime, Main.time) = (true, 16000);
			Live(bodies, 1, () => false);
			Atlas.UpdateSecond(place);
			if (needed == 60)
				Blow(20, 4);
			left = needed < 60 ? int.MaxValue : buildings.CountMissing();
			broken = Math.Max(broken, needed < 60 ? 0 : left - before);
			if (place.Get<Board>().All.OfType<Build>().FirstOrDefault() is Build build)
				(least, most) = (Math.Min(least, build.DonePart), Math.Max(most, build.DonePart));
			if (needed % 300 == 0)
				Say("info", $"after {needed} s", $"{(needed < 60 ? 0 : left - before)} parts; " + string.Join("; ", place.Get<Board>().All.OfType<Build>().Select(order => $"{order.DonePart:P0}, missing {Lang.GetItemNameValue(order.Missing)}, {order.Workers.Count} workers")));
			if (needed % 40 == 0)
				yield return 1;
		}
		Say("info", "parts that were broken, and seconds until all was repaired", $"{broken}, {needed}");
		Say("O18", "less than 200 parts were broken", Math.Max(0, 200 - broken));
		Say("O18", "parts of the ruined wall that are not repaired", left - before);
		Say("O18", "progress below 0 or above 100 %", least < 0 || most > 1 ? 1 : 0);
	}

	/// <summary>Guards against monsters that stand outside, in peace; then a hole in the wall.</summary>
	private IEnumerable<int> Wall(Place place, List<Resident> bodies)
	{
		List<Spot> posts = place.SpotsOf(Watch.Spot).ToList();
		int outside = posts[0].Tile.X + 2, ground = posts[0].Tile.Y;
		List<Resident> guards = bodies.Where(body => body.Persona.Job.Fights).ToList();
		foreach (Order order in place.Get<Board>().All.ToList())
			place.Get<Board>().End(order, false);
		(Main.dayTime, Main.time) = (true, 16000);
		if (Environment.GetEnvironmentVariable("VILLAGE_PART") == "spawns")
			yield break;
		Array.ForEach(Main.npc, npc => npc.active &= npc.friendly);
		Live(bodies, 60, () => guards.All(body => body.Habit is Watch && body.HasArrived));
		Say("O15", "guards who do not come to their post", guards.Count(body => body.Habit is not Watch || !body.HasArrived));
		Say("O17", "the town is in danger before anything happens", place.State.IsDangerous ? 1 : 0);
		Visitor.Bottom = new Vector2((outside - 8) * 16, ground * 16);
		var enemies = new List<NPC>();
		for (int i = 0; i < 4; i++)
			enemies.Add(NPC.NewNPCDirect(Visitor.GetSource_FromThis(), (outside + 6 + i * 4) * 16, ground * 16, NPCID.GoblinPeon));
		int seconds = 0, left = 0, inside = 0, killed = 0;
		for (; seconds < 90 && enemies.Any(npc => npc.active && npc.type == NPCID.GoblinPeon); seconds++)
		{
			Live(bodies, 1, () => false);
			Visitor.Bottom = new Vector2((outside - 8) * 16, ground * 16); // Without a player close by, monsters vanish.
			Visitor.statLife = Visitor.statLifeMax2;
			left = Math.Max(left, guards.Count(body => body.NPC.Center.X / 16 > outside));
			killed += enemies.RemoveAll(npc => npc.life <= 0);
			inside = Math.Max(inside, enemies.Count(npc => npc.active && npc.Center.X / 16 < outside));
		}
		Say("O15", "goblins outside that were not shot in 90 s", 4 - killed);
		Say("O15", "guards who went outside", left);
		Say("O16", "goblins who came through the wall", inside);
		Say("info", "seconds for four goblins", seconds);
		foreach (NPC npc in enemies)
			npc.active = false;
		yield return 1;

		// A hole.
		place.Get<Buildings>().RememberAll();
		int before = place.Get<Buildings>().CountMissing();
		WorldGen.gen = true; // Nothing drops and nothing is sent.
		for (int y = ground - 3; y < ground; y++)
		{
			for (int x = outside - 1; x <= outside; x++)
				WorldGen.KillTile(x, y, noItem: true);
		}
		for (int y = ground - 14; y < ground - 11; y++)
			WorldGen.KillTile(outside, y, noItem: true);
		WorldGen.gen = false;
		int broken = place.Get<Buildings>().CountMissing() - before;
		int needed = 0;
		for (int i = 0; i < 480 && place.Get<Buildings>().CountMissing() > before; i++)
		{
			needed = i + 1;
			(Main.dayTime, Main.time) = (true, 16000);
			Live(bodies, 1, () => false);
			Atlas.UpdateSecond(place); // The place itself has to notice it.
			if (i % 40 == 0)
				yield return 1;
		}
		if (place.Get<Buildings>().CountMissing() > before)
			Say("info", "repair", string.Join("; ", place.Get<Board>().All.Select(order => $"{order.GetType().Name} missing {order.Missing} workers {string.Join(",", order.Workers.Select(id => bodies.First(body => body.Persona.Id == id)).Select(body => $"{body.Persona.Job.Name} {body.NPC.Bottom / 16}"))}")));
		Say("info", "seconds until the wall was repaired", needed);
		Say("O18", "less than 9 parts were broken", Math.Max(0, 9 - broken));
		Say("O18", "parts of the wall that are not repaired", place.Get<Buildings>().CountMissing() - before);
		Say("O18", "stairs that are not stairs any more", Enumerable.Range(ground - 3, 3).Count(y => Main.tile[outside - 1, y] is not { HasTile: true, Slope: SlopeType.SlopeDownRight }));
	}

	internal static bool Crowded;

	/// <summary>What the game would let appear on the ground of the town.</summary>
	private void Appear(Place place)
	{
		Point field = place.SpotsOf("field").First().Tile, wall = place.SpotsOf(Watch.Spot).First().Tile;
		// A hole as the miners dig them, between the houses and the mine. There monsters may appear.
		for (int x = field.X + 14; x <= field.X + 28; x++)
		{
			for (int y = field.Y + 36; y <= field.Y + 42; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.ClearEverything();
				if (y == field.Y + 42)
					(tile.HasTile, tile.TileType) = (true, TileID.Stone);
			}
		}
		// Monsters appear 62 to 84 tiles beside a player: from the hill before the wall, that is on the meadow in the town.
		foreach ((string where, Point spot) in new[] { ("square", place.SpotsOf("square").First().Tile), ("field", field), ("hill", new Point(wall.X - 40, wall.Y)) })
		{
			int corrupt = 0; // As much as the game counts around a player.
			for (int x = spot.X - 100; x <= spot.X + 100; x++)
			{
				for (int y = spot.Y - 62; y <= spot.Y + 62; y++)
					corrupt += Main.tile[x, y] is { HasTile: true } tile && TileID.Sets.CorruptBiome[tile.TileType] > 0 ? 1 : 0;
			}
			if (where == "hill") // Right behind the wall, with the corruption on its other side: there the game may count it.
				Say("info", "corrupt tiles around the hill at the wall, of 300 that count", corrupt);
			else
				Say("O6", $"{where} counts as corrupted", corrupt >= 300 ? 1 : 0);
			foreach (bool isDay in new[] { true, false })
			{
				List<string> seen = Attempt(place, spot, isDay);
				Say("O27", $"monsters that appear around the {where}, {(isDay ? "day" : "night")}", seen.Count);
				if (seen.Count > 0)
					Say("info", "for example", string.Join("; ", seen.Take(6)));
			}
		}
		Say("O27", "no monsters in the holes under the town", holes > 0 ? 0 : 1);
		// Without the fences they have to come, or the numbers above say nothing.
		var hill = new Point(wall.X - 40, wall.Y);
		for (int x = hill.X - 100; x <= hill.X; x++)
		{
			for (int y = hill.Y - 70; y < hill.Y + 10; y++)
				Main.tile[x, y].WallType = 0;
		}
		Say("O27", "without fences nothing appears either", Attempt(place, hill, false).Count > 0 ? 0 : 1);
	}

	private int holes;

	private List<string> Attempt(Place place, Point spot, bool isDay)
	{
		Visitor.Bottom = spot.ToWorldCoordinates(8, 0);
		(Main.dayTime, Main.time) = (isDay, 10000);
		NPC.fireFlyChance = 1000; // The game only sets it when evening comes. With 0 every monster of the night is a firefly.
		foreach (NPC npc in Main.ActiveNPCs)
			npc.active = false;
		var seen = new HashSet<string>();
		(int all, int below) = (0, 0);
		Crowded = true;
		for (int i = 0; i < 3000; i++)
		{
			(Visitor.townNPCs, Visitor.nearbyActiveNPCs) = (0, 0); // Many people keep monsters away by themselves. Here only the walls count.
			NPC.SpawnNPC();
			foreach (NPC npc in Main.ActiveNPCs)
			{
				all++;
				Point at = npc.Bottom.ToTileCoordinates();
				if (npc.ModNPC is not Resident && !npc.friendly && !npc.CountsAsACritter && place.Area.Contains(at))
				{
					if (at.Y < Main.spawnTileY + 20)
						seen.Add($"{npc.TypeName} {at.X},{at.Y}");
					else
						below++;
				}
				npc.active = false;
			}
		}
		Crowded = false;
		holes += below;
		Say("info", $"at {spot}: all that appeared, monsters in the town, and in holes under it", $"{all}, {seen.Count}, {below}");
		return seen.ToList();
	}

	private static int OreIn(Place place) => place.Get<Storehouse>().Items.Where(item => item.createTile >= 0 && TileID.Sets.Ore[item.createTile]).Sum(item => item.stack);

	private void LookAtTown(Place place)
	{
		IReadOnlyList<Persona> people = place.Get<Population>().All;
		List<Spot> beds = place.SpotsOf("bed").ToList();
		Say("info", place.Key, $"{place.Area}, {people.Count} people, {beds.Count} beds");
		bool[,] reached = Reach();
		Say("O8", "spots that cannot be reached", place.Spots.Count(spot => !Around(reached, spot.Tile)));
		foreach (Spot spot in place.Spots.Where(spot => !Around(reached, spot.Tile)))
			Say("info", $"unreachable {spot.Kind}", spot.Tile);
		Say("O8", "fewer than 24 people with a bed of their own", Math.Max(0, 24 - people.Where(who => who.Bed >= 0).Select(who => beds[who.Bed]).Distinct().Count()));
		Say("O8", "beds that are not there", beds.Count(bed => !IsFurniture(bed.Tile, TileID.Beds)));
		Say("O8", "less than half of the beds under the ground", beds.Count(bed => bed.Tile.Y > Main.spawnTileY) * 2 >= beds.Count ? 0 : 1);
		Say("O8", "people without work here", people.Count(who => !place.SpotsOf(who.Job.Spot).Any()));
		int ore = 0, open = 0, all = 0;
		var kinds = new HashSet<int>();
		for (int x = place.Area.Left; x < place.Area.Right; x++)
		{
			for (int y = Main.spawnTileY + 50; y < place.Area.Bottom; y++)
			{
				all++;
				open += Main.tile[x, y].HasTile ? 0 : 1;
				if (DigOre.IsOre(x, y))
				{
					ore++;
					kinds.Add(Main.tile[x, y].TileType);
				}
			}
		}
		Say("O9", "fewer than 4 kinds of ore around the galleries", Math.Max(0, 4 - kinds.Count));
		Say("O9", "caves are not between 8 % and 45 % of the ground", open * 100 / all is >= 8 and <= 45 ? 0 : 1);
		Say("info", "ore, and open part around the galleries", FormattableString.Invariant($"{ore} of {kinds.Count} kinds, {100.0 * open / all:0} %"));
	}
}

public class ManyMonsters : GlobalNPC
{
	public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
	{
		if (Recorder.Crowded)
			(spawnRate, maxSpawns) = (1, 200);
	}
}
