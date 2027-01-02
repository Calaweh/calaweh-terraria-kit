using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

public class WorkProbe : Mod;

public class Mason : Job
{
	public override bool Builds => true;
	public override bool Gardens => true;
	public override string Spot => "yard";
	public override int[] Gear => new int[] { ItemID.IronAxe, ItemID.IronHammer };
	public override int Pickaxe => ItemID.GoldPickaxe;
	public override Product[] Products => new[] { new Product(ItemID.StoneBlock, 10, 2) };
}

public class Cook : Job
{
	public override string Spot => "yard";
	public override Product[] Products => new[] { new Product(ItemID.BowlofSoup, 5, 1, (ItemID.Mushroom, 1)) };
}

public class Sentry : Job
{
	public override bool Fights => true;
	public override int[] Weapons => new int[] { ItemID.IronBroadsword };
}

public class Supplies : GlobalPlace
{
	public static bool IsOn = true;
	public override void OnFirstStorehouse(Place place, Storehouse store)
	{
		if (!IsOn)
			return;
		store.Put(ItemID.Wood, 400);
		store.Put(ItemID.StoneBlock, 200);
		store.Put(ItemID.BowlofSoup, 60);
		store.Put(ItemID.Rope, 20);
		store.Put(ItemID.Silk, 20);
	}
}

/// <summary>A small house with two floors, a rope and a bed.</summary>
public class Hut : Design
{
	public override bool Fits(Place place) => place.Is("yardtown");

	public override Blueprint Draw(Place place)
	{
		const int width = 11, height = 13;
		var plan = new Blueprint(width, height + 1) { Ground = height };
		for (int x = 0; x < width; x++)
		{
			for (int y = 0; y < height; y++)
			{
				bool isSide = x is 0 or width - 1, isFloor = y is 0 or 6;
				ref Part part = ref plan[x, y];
				part.Tile = isFloor || isSide && y < height - 3 ? TileID.WoodBlock : Part.Empty;
				if (y == 6 && x is 2 or 4)
					(part.Tile, part.FrameY) = (TileID.Platforms, 0);
				if (x == 3 && y >= 5 && y < height - 1)
					part.Tile = TileID.Rope;
				if (!isSide && !isFloor)
					part.Wall = WallID.Wood;
			}
		}
		for (int i = 0; i < 8; i++) // The bed, 4 by 2.
		{
			ref Part part = ref plan[5 + i % 4, height - 2 + i / 4];
			(part.Tile, part.FrameX, part.FrameY) = (TileID.Beds, (short)(i % 4 * 18), (short)(i / 4 * 18));
		}
		plan.Spots.Add(new Spot("bed", new Point(6, height)));
		return plan;
	}
}

/// <summary>Lets people work in a place in the air, faster than the clock.</summary>
public partial class Checks : ModSystem
{
	private static readonly string Output = Environment.GetEnvironmentVariable("WORK_RESULT");
	private static readonly FieldInfo clock = typeof(Main).GetField("_gameUpdateCount", BindingFlags.Static | BindingFlags.NonPublic);

	private const int Left = 500, Floor = 140, Width = 160;

	private readonly List<string> lines = new();
	private readonly List<double> times = new();
	private readonly List<(double Ways, double People, double Second)> parts = new();
	private bool isDone;

	private void Say(string requirement, string what, bool right) => lines.Add($"{requirement}|{what}|{(right ? 0 : 1)}|0|");
	private void Say(string requirement, string what, double value, double limit, string unit) => lines.Add(FormattableString.Invariant($"{requirement}|{what}|{value:F4}|{limit}|{unit}"));
	private void Note(string text) => lines.Add("#" + text);

	public override void PostUpdateEverything()
	{
		if (Output == null || isDone || !Main.player[0].active)
			return;
		isDone = true;
		Action[][] parts = { new Action[] { CheckBag, CheckDigging, CheckRepair, CheckPlayers, CheckSaving }, new Action[] { CheckHouse, CheckNeeds, CheckGarden }, new Action[] { CheckTunnel, CheckHiring, CheckTearing }, new Action[] { CheckUnseen, CheckTrade }, new Action[] { CheckSpeed }, new Action[] { CheckWoodcutter, CheckMarket, CheckRobbery }, new Action[] { CheckLodes }, new Action[] { CheckPaidTrade, CheckNeed, CheckWar, CheckSeenWar, CheckRealms }, new Action[] { CheckRevival, CheckHeart, CheckHeartInWar, CheckBell }, new Action[] { CheckFavour, CheckDamage, CheckConsequences, CheckOfficials, CheckPunishment, CheckEnforcers, CheckBargains }, new Action[] { CheckOwnCrop, CheckSpreading, CheckOldCrops, CheckGemTrees }, new Action[] { CheckOffices, CheckVoices, CheckDeals, CheckBands, CheckBandSpeed } };
		foreach (Action check in parts[int.Parse(Environment.GetEnvironmentVariable("WORK_PART"))])
		{
			try
			{
				check();
			}
			catch (Exception error)
			{
				Say("D4", $"{check.Method.Name}: {error.GetType().Name} {error.Message} {error.StackTrace?.Replace("\n", " ").Replace("|", "/")}"[..Math.Min(700, 40 + (error.StackTrace?.Length ?? 0))], false);
			}
			foreach (Place place in Atlas.All.ToList())
				Remove(place);
		}
		File.WriteAllLines(Output + ".new", lines);
		File.Move(Output + ".new", Output, true);
	}

	private static void Remove(Place place)
	{
		foreach (Persona who in place.Get<Population>().All.ToList())
			place.Get<Population>().Remove(who);
		foreach (Spot spot in place.SpotsOf("store").ToList())
		{
			int index = Chest.FindChest(spot.Tile.X, spot.Tile.Y - 2);
			if (index >= 0)
				Main.chest[index] = null;
		}
		Atlas.Remove(place);
	}

	/// <summary>A flat piece of ground in the air, with some earth under it.</summary>
	private static Place Build(string key, int left = Left, int width = Width, params Spot[] more)
	{
		for (int x = left - 5; x < left + width + 5; x++)
		{
			for (int y = Floor - 45; y < Floor + 25; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y >= Floor)
					WorldGen.PlaceTile(x, y, y < Floor + 4 ? TileID.Dirt : TileID.Stone, true, true);
			}
		}
		var place = new Place(key) { Name = key, Area = new Rectangle(left, Floor - 45, width, 65), Tags = { "yardtown" }, Spots = { new Spot("square", new Point(left + width / 2, Floor)), new Spot("yard", new Point(left + width / 2 + 6, Floor)), new Spot("bed", new Point(left + width / 2 - 12, Floor)) } };
		place.Spots.AddRange(more);
		Atlas.Add(place);
		SetHour(10);
		Main.raining = false;
		Main.player[0].Center = place.SpotsOf("square").First().World - new Vector2(0, 24);
		return place;
	}

	private static void SetHour(float hour)
	{
		Main.dayTime = hour is >= 4.5f and < 19.5f;
		Main.time = (Main.dayTime ? hour - 4.5f : (hour + 24 - 19.5f) % 24) * 3600;
	}

	/// <summary>Lets everybody live until something has happened.</summary>
	private int Live(int seconds, Func<bool> until = null, bool measures = false)
	{
		var watch = new Stopwatch();
		for (int i = 0; i < seconds * 60; i++)
		{
			clock.SetValue(null, Main.GameUpdateCount + 1);
			watch.Restart();
			Paths.Planner?.Update(measures ? Paths.Budget : 1000); // Every way at once: what happens must not depend on how fast this computer is.
			double ways = watch.Elapsed.TotalMilliseconds, people = 0;
			foreach (NPC npc in Main.npc)
			{
				if (npc.active && npc.ModNPC is Resident)
					npc.UpdateNPC(npc.whoAmI);
			}
			people = watch.Elapsed.TotalMilliseconds;
			if (i % 60 == 0)
			{
				foreach (Place place in Atlas.All.ToList())
					Atlas.UpdateSecond(place);
			}
			if (measures)
				parts.Add((ways, people - ways, watch.Elapsed.TotalMilliseconds - people));
			if (measures)
				times.Add(watch.Elapsed.TotalMilliseconds);
			if (i % 30 == 0 && until?.Invoke() == true)
				return i / 60;
		}
		return seconds;
	}

	private static Persona Add<T>(Place place) where T : Job => place.Get<Population>().Add(ModContent.GetInstance<T>(), temper: ModContent.GetInstance<Friendly>());
	private static Resident Body(Persona who, Place place) => place.Get<Population>().BodyOf(who)?.ModNPC as Resident;
	private static string About(Place place) => string.Join("; ", place.Get<Population>().All.Select(who => Body(who, place) is Resident body ? $"{who.Job.Name} {body.Habit?.Name} at {body.NPC.Bottom.X / 16:F0},{body.NPC.Bottom.Y / 16:F0} goal {body.NPC.ai[1]},{body.NPC.ai[2]} hand {body.Hand} order {who.Order?.Kind.Name} [{Walker.Of(body.NPC)}] bag {string.Join(",", who.Bag.Items.Select(i => i.Name + i.stack))}" : "nobody")) + " orders " + string.Join(",", place.Get<Board>().All.Select(o => $"{o.Kind.Name} {o.DonePart:P0} pause {o.Pause} missing {o.Missing}"));

	private void CheckBag()
	{
		var bag = new Bag();
		Say("D1", "a pile does not fit into an empty bag", bag.Add(ItemID.Wood, 30) == 0 && bag.Add(ItemID.Wood, 5) == 0 && bag.Items.Count == 1 && bag.Count(ItemID.Wood) == 35);
		var sword = new Item(ItemID.IronBroadsword);
		sword.Prefix(PrefixID.Legendary);
		bag.Add(sword);
		int left = bag.Add(ItemID.IronPickaxe, 30);
		Say("D1", "a full bag takes more", bag.Items.Count == Bag.Slots && left == 30 - 18);
		Say("D1", "it gives more than it has", bag.Take(ItemID.Wood, 50) == 35 && bag.Count(ItemID.Wood) == 0);
		var copy = new Bag();
		copy.Load(bag.Save());
		Say("D1", "items or their quality are lost when it is saved", copy.Items.Count == bag.Items.Count && copy.Items.Any(item => item.prefix == PrefixID.Legendary));
	}

	private void CheckDigging()
	{
		Place place = Build("dig");
		var point = new Point(Left + 20, Floor);
		int Blows(int pick, int tile, out Blow last)
		{
			var hands = new Hands();
			var bag = new Bag();
			Main.tile[point.X, point.Y].ResetToType((ushort)tile);
			last = Blow.Hit;
			int count = 0;
			while (last == Blow.Hit && count < 50)
				(last, count) = (hands.Dig(point, new Item(pick), bag), count + 1);
			if (last == Blow.Gone && bag.Items.Sum(item => item.stack) != 1)
				Say("D2", $"what was dug is not in the bag: {bag.Items.Count}", false);
			return count;
		}
		int copper = Blows(ItemID.CopperPickaxe, TileID.Stone, out _), gold = Blows(ItemID.GoldPickaxe, TileID.Stone, out _);
		Blows(ItemID.CopperPickaxe, TileID.Ebonstone, out Blow weak);
		Blows(ItemID.NightmarePickaxe, TileID.Ebonstone, out Blow strong);
		Note($"stone: {copper} blows with copper, {gold} with gold");
		Say("D2", "a better pickaxe is not faster", copper > gold);
		Say("D2", "a weak pickaxe digs what it cannot", weak == Blow.TooHard && strong == Blow.Gone);
		Say("D2", "items lie on the ground", !Main.item.Any(item => item.active && item.Center.Distance(point.ToWorldCoordinates()) < 100));
	}

	private void CheckRepair()
	{
		Place place = Build("repair");
		Blueprint hut = new Hut().Draw(place);
		var at = new Point(Left + 40, Floor - hut.Ground);
		for (int stage = 0; stage < 2; stage++)
		{
			for (int i = 0; i < hut.Width * hut.Height; i++)
			{
				(int x, int y) = (i % hut.Width, i / hut.Width);
				if (stage == 0 && hut[x, y].Wall > 0)
					hut.Build(x, y, at, true);
				if (hut[x, y].HasTile && hut[x, y].IsObject == (stage == 1))
					hut.Build(x, y, at, false);
			}
		}
		Persona mason = Add<Mason>(place);
		Live(12);
		var buildings = place.Get<Buildings>();
		Say("D5", $"it does not know what stands there, or finds something wrong: {buildings.All.Count} {buildings.CountMissing()}", buildings.All.Count == 1 && buildings.CountMissing() == 0 && place.Get<Board>().All.Count == 0);
		Say("D3", "there is no storehouse", place.Get<Storehouse>().Nearest(place.Center) != null && place.Get<Storehouse>().Count(ItemID.Wood) == 400);
		for (int x = at.X + 5; x < at.X + 11; x++)
		{
			for (int y = at.Y; y < at.Y + 8; y++)
			{
				WorldGen.KillTile(x, y, noItem: true);
				WorldGen.KillWall(x, y);
			}
		}
		foreach (Item item in Main.item)
			item.active = false;
		int broken = buildings.CountMissing(), wood = place.Get<Storehouse>().Count(ItemID.Wood);
		int time = Live(400, () => buildings.CountMissing() == 0);
		Note($"{broken} parts repaired in {time} s, {wood - place.Get<Storehouse>().Count(ItemID.Wood)} wood");
		if (buildings.CountMissing() > 0)
			Note(About(place));
		Say("D5", "parts that were not repaired", buildings.CountMissing(), 0, "");
		Say("D5", "it cost no wood", wood > place.Get<Storehouse>().Count(ItemID.Wood));
		Live(20);
		Say("D4", "somebody still works although everything is done: " + About(place), place.Get<Board>().All.Count == 0 && mason.Order == null);
		CheckCarried(place, mason);
	}

	/// <summary>Somebody else has found the storehouse empty, but this one still has a piece in the bag: it is put where it belongs.</summary>
	private void CheckCarried(Place place, Persona mason)
	{
		var plan = new Blueprint(1, 1);
		plan[0, 0].Tile = TileID.Stone;
		var build = new Build { Plan = plan, At = new Point(Left + 4, Floor - 1) };
		place.Get<Board>().Post(build);
		((HashSet<int>)typeof(Build).GetField("none", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(build)).Add(ItemID.StoneBlock);
		object Next() => typeof(Build).GetMethod("Next", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(build, new object[] { new Worker(Body(mason, place)) });
		Say("D6", "a part is chosen for which nothing is there", Next() == null);
		mason.Bag.Add(ItemID.StoneBlock, 1);
		Say("D6", "who carries the material does not use it, because the storehouse is empty", Next() != null);
		mason.Bag.Take(ItemID.StoneBlock, 1);
		place.Get<Board>().End(build, false);
	}

	private void CheckHouse()
	{
		Place place = Build("house");
		for (int i = 0; i < 3; i++)
			Add<Mason>(place);
		Live(2);
		place.Get<Storehouse>().Nearest(place.Center);
		Say("D14", "a house cannot begin", place.Get<Growth>().TryBuild(isWanted: true));
		Build order = place.Get<Board>().All.OfType<Build>().FirstOrDefault();
		if (order == null)
			return;
		int beds = place.SpotsOf("bed").Count(), time = Live(900, () => !place.Get<Board>().All.Contains(order));
		int missing = Buildings.CountMissing(order.Plan, order.At);
		Note($"house of {order.Plan.Count} parts after {time} s, {missing} missing");
		if (missing > 0)
			Note(About(place));
		Say("D6", "parts of a new house that are missing", missing, 0, "");
		Say("D6", "the bed does not belong to the place", place.SpotsOf("bed").Count() == beds + 1);
		Say("D6", "a scaffold stays", !Enumerable.Range(order.At.X - 8, order.Plan.Width + 16).Any(x => (x < order.At.X || x >= order.At.X + order.Plan.Width) && Enumerable.Range(Floor - 30, 30).Any(y => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == TileID.Rope)));
	}

	/// <summary>Takes a house down, with its walls, and puts up other walls somewhere else.</summary>
	private void CheckTearing()
	{
		Place place = Build("tear");
		Blueprint hut = new Hut().Draw(place);
		var at = new Point(Left + 40, Floor - hut.Ground);
		for (int stage = 0; stage < 2; stage++)
		{
			for (int i = 0; i < hut.Width * hut.Height; i++)
			{
				(int x, int y) = (i % hut.Width, i / hut.Width);
				if (stage == 0 && hut[x, y].Wall > 0)
					hut.Build(x, y, at, true);
				if (hut[x, y].HasTile && hut[x, y].IsObject == (stage == 1))
					hut.Build(x, y, at, false);
			}
		}
		for (int i = 0; i < 3; i++)
			Add<Mason>(place);
		Live(12);
		int wood = place.Get<Storehouse>().Count(ItemID.Wood), walls = place.Get<Storehouse>().Count(ItemID.WoodWall);
		var area = new Rectangle(at.X, at.Y, hut.Width, hut.Height);
		int Standing() => Enumerable.Range(area.X, area.Width).Sum(x => Enumerable.Range(area.Y, area.Height - 1).Count(y => Main.tile[x, y].HasTile || Main.tile[x, y].WallType > 0));
		int before = Standing();
		var tearing = (TearDown)place.Get<Board>().Post(new TearDown { Area = area });
		int time = Live(400, () => !tearing.IsRunning);
		Say("D21", "what still stands of a house that was taken down", Standing(), 0, "");
		Live(25);
		Note($"{before} tiles taken down in {time} s, wood {wood} to {place.Get<Storehouse>().Count(ItemID.Wood)}, walls {walls} to {place.Get<Storehouse>().Count(ItemID.WoodWall)}");
		if (Standing() > 0)
			Note(About(place));
		Say("D21", "its material is not in the storehouse", place.Get<Storehouse>().Count(ItemID.Wood) >= wood + 30 && place.Get<Storehouse>().Count(ItemID.WoodWall) >= walls + 90);
		Say("D21", "the ground is gone", Enumerable.Range(area.X, area.Width).All(x => Main.tile[x, Floor].HasTile));
		Say("D21", "they build it again", Standing(), 0, "");

		var wall = new Rectangle(at.X, Floor - 5, 8, 5);
		int Papered(int type) => Enumerable.Range(wall.X, wall.Width).Sum(x => Enumerable.Range(wall.Y, wall.Height).Count(y => Main.tile[x, y].WallType == type));
		foreach ((int item, int type) in new[] { ((int)ItemID.WoodWall, (int)WallID.Wood), (ItemID.StoneWall, WallID.Stone) }) // The second ones take the place of the first.
		{
			place.Get<Storehouse>().Put(item, 60);
			Order order = place.Get<Board>().Post(PlaceKit.Orders.Build.Walls(wall, type));
			time = Live(200, () => !order.IsRunning);
			Note($"40 background walls in {time} s");
			Say("D22", "background walls that are missing", 40 - Papered(type), 0, "");
		}
		var again = (TearDown)place.Get<Board>().Post(new TearDown { Area = wall, OnlyWalls = true });
		Live(200, () => !again.IsRunning);
		Say("D21", "background walls that are still there", Papered(WallID.Stone), 0, "");
	}

	private void CheckPlayers()
	{
		Place place = Build("players");
		Add<Mason>(place);
		var mine = new Point(Left + 30, Floor + 1);
		typeof(Ground).GetMethod("Note", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { mine.X, mine.Y });
		Say("D7", "people may take what a player has put there", !Ground.MayDig(place, mine.X, mine.Y) && Ground.MayDig(place, mine.X + 1, mine.Y));
		Say("D7", "people may dig outside of their place", !Ground.MayDig(place, Left - 3, Floor + 5));
		WorldGen.KillTile(mine.X, mine.Y, noItem: true);
		Say("D7", "it is still remembered after it is gone", !place.Get<Ground>().IsFromPlayer(mine.X, mine.Y));
		Main.tile[mine.X, mine.Y].ResetToType(TileID.WoodBlock);
		Say("D7", "people may take buildings", !Ground.MayDig(place, mine.X, mine.Y));
		PlaceKitConfig.Rules.PeopleMayDig = false;
		Say("D7", "people dig although it is forbidden", !Ground.MayDig(place, mine.X + 1, mine.Y));
		PlaceKitConfig.Rules.PeopleMayDig = true;
	}

	/// <summary>A hill that nobody can climb between two halves of a place.</summary>
	private void CheckTunnel()
	{
		Place place = Build("tunnel");
		int hill = Left + 60;
		for (int x = hill; x < hill + 6; x++)
		{
			for (int y = Floor - 40; y < Floor; y++)
				WorldGen.PlaceTile(x, y, TileID.Dirt, true, true);
		}
		Persona mason = Add<Mason>(place);
		Live(1);
		int solid = Count(hill);
		var walk = new Visit { Where = new Point(Left + 30, Floor) };
		place.Get<Board>().Post(walk);
		Resident body = Body(mason, place);
		int opened = solid;
		int time = Live(120, () =>
		{
			opened = Math.Min(opened, Count(hill));
			return !walk.IsRunning;
		});
		Note($"through a hill in {time} s, {solid - opened} tiles open at once");
		Say("D8", "nobody digs through a hill: " + About(place), body.NPC.Center.X / 16 < hill && opened < solid);
		Live(10);
		Say("D8", $"the hole stays open: {Count(hill)} of {solid}", Count(hill) == solid);

		static int Count(int hill)
		{
			int count = 0;
			for (int x = hill; x < hill + 6; x++)
			{
				for (int y = Floor - 40; y < Floor; y++)
					count += Main.tile[x, y].HasTile ? 1 : 0;
			}
			return count;
		}
	}

	private void CheckHiring()
	{
		Place place = Build("hire");
		Player player = Main.player[0];
		Persona mason = Add<Mason>(place);
		for (int x = Left + 100; x < Left + 106; x++)
		{
			for (int y = Floor + 6; y < Floor + 9; y++)
				Main.tile[x, y].ResetToType(TileID.Iron);
		}
		for (int y = Floor - 12; y < Floor; y++)
			Main.tile[Left + 40, y].ResetToType(TileID.Trees);
		Live(2);
		Resident body = Body(mason, place);
		var talk = new Talk(player, body, 1);
		string said = ModContent.GetInstance<HireDigger>().Serve(talk, 1000, out bool works).ToString();
		Say("D9", "nobody takes the order: " + said, works && mason.IsHired && mason.Order is DigOre);
		foreach (Item item in Main.item)
			item.active = false;
		int Lying(int type) => Main.item.Where(item => item.active && item.type == type).Sum(item => item.stack);
		int time = Live(300, () => !mason.IsHired);
		Note($"iron after {time} s: {Lying(ItemID.IronOre)}");
		Say("D9", "ore for the player: " + About(place), Lying(ItemID.IronOre) >= 18);
		Say("D9", "it does not make friends", place.Get<Favour>().Of(player) > 0);
		ModContent.GetInstance<HireWoodcutter>().Serve(talk, 1000, out works);
		time = Live(200, () => !mason.IsHired);
		Note($"wood after {time} s: {Lying(ItemID.Wood)}");
		Say("D9", "wood for the player", works && Lying(ItemID.Wood) >= 5);

		Persona sentry = Add<Sentry>(place);
		Live(2);
		var fighter = Body(sentry, place);
		ModContent.GetInstance<HireFighter>().Serve(new Talk(player, fighter, 1), 0, out works);
		player.Center += new Vector2(40 * 16, 0);
		Live(20);
		Say("D10", $"the fighter does not come along: {fighter.NPC.Distance(player.Center) / 16:F0} tiles", works && fighter.NPC.Distance(player.Center) < 12 * 16);
		NPC zombie = NPC.NewNPCDirect(null, player.Center + new Vector2(100, 0), NPCID.Zombie);
		int life = zombie.life;
		Live(12, () => !zombie.active || zombie.life < life);
		Say("D10", "the fighter does not fight", !zombie.active || zombie.life < life);
		zombie.active = false;
		string bye = ModContent.GetInstance<Dismiss>().Serve(new Talk(player, fighter, 1), 0, out _).ToString();
		Say("D10", "the fighter does not go home: " + bye, !sentry.IsHired);
		Say("D4", "the orders are not told", ModContent.GetInstance<AskOrders>().Serve(talk, 0, out _).ToString().Length > 0 && ModContent.GetInstance<AskBag>().Serve(talk, 0, out _).ToString().Length > 0);
	}

	private void CheckNeeds()
	{
		Place place = Build("needs");
		Persona cook = Add<Cook>(place);
		Live(2);
		var store = place.Get<Storehouse>();
		store.Nearest(place.Center);
		store.Put(ItemID.Mushroom, 30);
		cook.Food = 20;
		int before = store.Count(ItemID.BowlofSoup);
		Live(60, () => cook.Food > 60);
		Say("D11", "somebody hungry does not eat: " + About(place), cook.Food > 60 && store.Count(ItemID.BowlofSoup) < before);
		int mushrooms = store.Count(ItemID.Mushroom);
		before = store.Count(ItemID.BowlofSoup);
		Live(240, () => store.Count(ItemID.BowlofSoup) > before);
		Say("D12", $"work makes nothing, or out of nothing: {mushrooms - store.Count(ItemID.Mushroom)}: " + About(place), store.Count(ItemID.BowlofSoup) > before && store.Count(ItemID.Mushroom) < mushrooms);
		int happy = Living.MoodOf(cook);
		(cook.Food, cook.Energy) = (0, 0);
		Say("D11", "hunger does not change the mood", Living.MoodOf(cook) < happy);
	}

	private void CheckGarden()
	{
		Place place = Build("garden");
		Persona gardener = Add<Mason>(place);
		for (int x = Left; x < Left + Width; x++)
			Main.tile[x, Floor].ResetToType(TileID.Grass);
		for (int tree = Left + 20; tree < Left + 50; tree += 10)
		{
			for (int y = Floor - 12; y < Floor; y++)
				Main.tile[tree, y].ResetToType(TileID.Trees);
		}
		for (int x = Left + 90; x < Left + 97; x++)
			WorldGen.PlaceTile(x, Floor - 1, TileID.PlanterBox, true, true, style: ContentSamples.ItemsByType[x < Left + 93 ? ItemID.DayBloomPlanterBox : ItemID.MoonglowPlanterBox].placeStyle);
		var garden = place.Get<Garden>();
		var store = place.Get<Storehouse>();
		typeof(Ground).GetMethod("Note", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { Left + 96, Floor - 1 });
		garden.Look();
		Say("D18", $"it does not know its trees: {garden.Trees.Count}", garden.Trees.Count == 3);
		Say("D19", $"it takes the planter box of a player, or does not find its own: {garden.Boxes.Count}", garden.Boxes.Count == 6);
		store.Nearest(place.Center);
		store.Put(ItemID.Acorn, 5);
		store.Put(ItemID.DaybloomSeeds, 10);
		store.Put(ItemID.MoonglowSeeds, 10);
		WorldGen.KillTile(Left + 30, Floor - 1, noItem: true);
		bool HasSapling() => Main.tile[Left + 30, Floor - 1] is { HasTile: true } tile && tile.TileType == TileID.Saplings || Garden.IsTree(new Point(Left + 30, Floor));
		int Sown() => Enumerable.Range(Left + 90, 7).Count(x => Main.tile[x, Floor - 2].HasTile);
		int time = Live(150, () => HasSapling() && Sown() == 6);
		Note($"a sapling and {Sown()} herbs in {time} s");
		Say("D18", "a felled tree is not planted again: " + About(place), HasSapling());
		Say("D19", "herbs are not sown, or in the box of a player: " + About(place), Sown() == 6 && !Main.tile[Left + 96, Floor - 2].HasTile);
		Say("D19", "a box has the wrong herb", Enumerable.Range(Left + 90, 6).All(x => Main.tile[x, Floor - 2].TileFrameX / 18 == (x < Left + 93 ? 0 : 1)));
		for (int x = Left + 90; x < Left + 96; x++)
			Main.tile[x, Floor - 2].TileType = TileID.BloomingHerbs;
		int seeds = store.Count(ItemID.DaybloomSeeds) + gardener.Bag.Count(ItemID.DaybloomSeeds);
		time = Live(200, () => store.Count(ItemID.Daybloom) >= 3 && store.Count(ItemID.Moonglow) >= 3);
		Note($"{store.Count(ItemID.Daybloom)} herbs picked in {time} s, seeds {seeds} before, {store.Count(ItemID.DaybloomSeeds) + gardener.Bag.Count(ItemID.DaybloomSeeds)} now");
		Say("D19", "herbs are not brought to the storehouse: " + About(place), store.Count(ItemID.Daybloom) >= 3 && store.Count(ItemID.Moonglow) >= 3);
		store.Take(ItemID.Wood, 9999);
		int before = store.Count(ItemID.Wood);
		for (int y = Floor - 12; y < Floor; y++)
			Main.tile[Left + 30, y].ResetToType(TileID.Trees);
		Live(150, () => store.Count(ItemID.Wood) > before);
		Say("D18", "nobody fells a tree although there is no wood: " + About(place), store.Count(ItemID.Wood) > before);
	}

	private void CheckUnseen()
	{
		Place place = Build("unseen");
		Persona cook = Add<Cook>(place), mason = Add<Mason>(place);
		Live(2);
		var store = place.Get<Storehouse>();
		store.Nearest(place.Center);
		store.Put(ItemID.Mushroom, 30);
		Main.player[0].Center = new Vector2(3000, 3000);
		Seconds(place, 3);
		Say("D13", "people still have bodies", Body(cook, place) == null);
		for (int x = Left + 30; x < Left + 36; x++)
			WorldGen.PlaceTile(x, Floor - 1, TileID.WoodBlock, true, true);
		place.Get<Buildings>().RememberAll();
		for (int x = Left + 30; x < Left + 36; x++)
			WorldGen.KillTile(x, Floor - 1, noItem: true);
		int soup = store.Count(ItemID.BowlofSoup);
		Seconds(place, 60);
		Say("D13", "nothing is repaired or made while nobody is there", place.Get<Buildings>().CountMissing() == 0 && store.Count(ItemID.BowlofSoup) > soup);
		soup = store.Count(ItemID.BowlofSoup);
		var living = place.Get<Living>();
		living.Load(new TagCompound { ["seen"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 800 });
		cook.Food = 100;
		living.UpdateSecond();
		Say("D13", $"nothing happened while the world was closed: {store.Count(ItemID.BowlofSoup) - soup}", store.Count(ItemID.Mushroom) < 20);

		static void Seconds(Place place, int count)
		{
			for (int i = 0; i < count; i++)
				Atlas.UpdateSecond(place);
		}
	}

	private void CheckSaving()
	{
		Place place = Build("saving");
		Persona mason = Add<Mason>(place);
		Live(2);
		mason.Bag.Add(ItemID.Ruby, 7);
		place.Get<Growth>().TryBuild(isWanted: true);
		var tag = new MemoryStream();
		var save = typeof(Place).GetMethod("Save", BindingFlags.Instance | BindingFlags.NonPublic);
		TagIO.ToStream((TagCompound)save.Invoke(place, null), tag);
		long sent = Size((TagCompound)typeof(Place).GetMethod("SaveNear", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(place, null));
		tag.Position = 0;
		var copy = (Place)typeof(Place).GetMethod("Load", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { TagIO.FromStream(tag) });
		Persona again = copy.Get<Population>().All[0];
		Say("D1", "the bag is not saved with the world", again.Bag.Count(ItemID.Ruby) == 7 && again.Weapon == mason.Weapon);
		Say("D4", "an order is not saved", copy.Get<Board>().All.OfType<Build>().FirstOrDefault()?.Plan.Count == place.Get<Board>().All.OfType<Build>().First().Plan.Count);
		Note($"saved {tag.Length} bytes, sent {sent}");
		Say("D17", "bytes that a player gets about a place with one person", sent, 1500, "");

		static long Size(TagCompound tag)
		{
			var stream = new MemoryStream();
			using var writer = new BinaryWriter(stream);
			TagIO.Write(tag, writer);
			return stream.Length;
		}
	}

	private void CheckTrade()
	{
		Place here = Build("here", Left, 100), there = Build("there", Left + 110, 100);
		for (int x = Left + 100; x < Left + 115; x++)
		{
			for (int y = Floor; y < Floor + 5; y++)
				WorldGen.PlaceTile(x, y, TileID.Dirt, true, true);
		}
		Persona trader = Add<Cook>(here), sentry = Add<Sentry>(here), other = Add<Cook>(there);
		Supplies.IsOn = false;
		there.Get<Storehouse>().Nearest(there.Center);
		Supplies.IsOn = true;
		Give(there, 1_000_000);
		here.Get<Storehouse>().Nearest(here.Center);
		Main.player[0].Center = here.SpotsOf("square").First().World - new Vector2(0, 24);
		Live(2);
		Caravan caravan = here.Get<Trade>().Send();
		Say("D15", "nobody goes", caravan != null);
		if (caravan == null)
			return;
		int item = caravan.Item, time = Live(300, () => { if (Body(trader, here) is Resident body) Main.player[0].Center = body.NPC.Center; return !caravan.IsRunning; });
		Note($"caravan there and back in {time} s");
		Say("D15", "the goods do not arrive: " + About(here), there.Get<Storehouse>().Count(item) == 30 && here.Get<Bonds>().With(there) > 0 && there.Get<Bonds>().With(here) > 0);
		Say("D15", "whoever went along is not rewarded", here.Get<Favour>().Of(Main.player[0]) > 0);

		here.Get<Storehouse>().Put(item, 200);
		there.Get<Storehouse>().Take(item, 100);
		caravan = here.Get<Trade>().Send();
		Main.player[0].Center = new Vector2(3000, 3000);
		time = Live(400, () => !caravan.IsRunning);
		Say("D15", $"nothing arrives while nobody looks, {time} s", there.Get<Storehouse>().Count(item) == 30);

		Bonds.Change(here, there, 60);
		Atlas.SetState<Attacked>(there);
		Main.player[0].Center = there.SpotsOf("square").First().World;
		Live(90, () => Body(sentry, here) is Resident guard && there.Area.Contains(guard.NPC.Center.ToTileCoordinates()));
		Say("D16", "no friend comes to help: " + About(here), sentry.Order is Aid && Body(sentry, here) is Resident helper && there.Area.Contains(helper.NPC.Center.ToTileCoordinates()));
		Atlas.SetState<Calm>(there);
		Live(120, () => sentry.Order == null);
		Say("D16", "the guard does not go home", sentry.Order == null);
	}

	/// <summary>Forty people who all build, dig or make something.</summary>
	private void CheckSpeed()
	{
		Place place = Build("speed", Left, 300);
		for (int i = 0; i < 40; i++)
			_ = i % 2 == 0 ? Add<Mason>(place) : Add<Cook>(place);
		Live(3);
		var store = place.Get<Storehouse>();
		store.Nearest(place.Center);
		store.Put(ItemID.Wood, 900);
		Blueprint hut = new Hut().Draw(place);
		for (int i = 0; i < 6; i++)
			place.Get<Board>().Post(new Build { Plan = hut, At = new Point(Left + 10 + i * 20, Floor - hut.Ground) });
		(double Average, double Slowest, int Working) best = (double.MaxValue, double.MaxValue, 0);
		for (int i = 0; i < 4; i++) // The first rounds are slow, because the program is still being compiled. The computer may be busy too.
		{
			times.Clear();
			parts.Clear();
			Live(30, measures: true);
			times.Sort();
			int working = place.Get<Population>().All.Count(who => who.Order != null);
			double slowest = times[(int)(times.Count * 0.99)];
			Note($"40 people, {working} with an order: {times.Average():F3} ms on average (ways {parts.Average(p => p.Ways):F2}, people {parts.Average(p => p.People):F2}, each second {parts.Average(p => p.Second) * 60:F1}), slowest 1% {slowest:F3} ms");
			if (times.Average() < best.Average && working > 8)
				best = (times.Average(), slowest, working);
		}
		Say("D17", "40 people at work, for each update", best.Average, 1, "ms");
		Say("D17", "the slowest 1%", best.Slowest, 3, "ms");
	}
}

/// <summary>Only walks somewhere.</summary>
public class Visit : Order
{
	public Point Where { get; set; }
	public override Progress Work(Worker worker) => worker.GoTo(Where) ? Progress.Done : Progress.GoesOn;
}
