using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Layouts;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FlagProbe;

public class FlagProbe : Mod { }

public class Mason : Job
{
	public override bool Builds => true;
	public override int[] Gear => new int[] { ItemID.IronHammer };
	public override int Pickaxe => ItemID.GoldPickaxe;
}

/// <summary>A house of a player in a village with a flag. Monsters break it, the player picks some of it up, digs elsewhere, and uses the flag. For flag_test.py, which is the player.</summary>
public class Siege : ModSystem
{
	private const int Left = 500, Floor = 140, Width = 100;

	private static readonly string Output = Environment.GetEnvironmentVariable("FLAG_RESULT");
	private static readonly FieldInfo clock = typeof(Main).GetField("_gameUpdateCount", BindingFlags.Static | BindingFlags.NonPublic);
	private static readonly Point flag = new(Left + 30, Floor - 4), house = new(Left + 45, Floor - 8);
	private static readonly Point dug = house; // The upper left corner: the player takes it for themselves.
	private static readonly Point changed = new(house.X + 2, house.Y); // Here they put stone instead.

	private readonly List<string> lines = new();
	private int time = -1;
	private Place place;
	private NPC goblin;
	private int broken, picked, before;
	private Item[] taken;

	private void Say(string what, bool isRight) => lines.Add($"D20|{what}|{(isRight ? 0 : 1)}|0|");
	private void Say(string what, double value, double limit) => lines.Add(FormattableString.Invariant($"D20|{what}|{value}|{limit}|"));
	private void Note(string text) => lines.Add("#" + text);

	private static bool IsHouse(int x, int y) => y == 0 || x == 11 || x == 0 && y < 5; // With a doorway on the left.
	private static int CountHouse(int type) => Enumerable.Range(0, 12).Sum(x => Enumerable.Range(0, 8).Count(y => IsHouse(x, y) && Main.tile[house.X + x, house.Y + y] is { HasTile: true } tile && tile.TileType == type));
	private static int CountWalls() => Enumerable.Range(0, 11).Sum(x => Enumerable.Range(1, 7).Count(y => Main.tile[house.X + x, house.Y + y].WallType == WallID.Wood));

	private Layout Layout => place.Get<Layout>();
	private Storehouse Store => place.Get<Storehouse>();

	public override void PostUpdateEverything()
	{
		if (Output == null || !Main.player[0].active || time == -2)
			return;
		time++;
		Main.player[0].Center = new Vector2(house.X * 16, Floor * 16 - 30);
		Main.player[0].velocity = Vector2.Zero;
		try
		{
			Step();
		}
		catch (Exception error)
		{
			Say(error.ToString().Replace("\n", " ").Replace("|", "/"), false);
			Finish();
		}
	}

	private void Step()
	{
		if (time == 0)
			Build();
		if (time == 5)
			FlagCarePlant();
		if (time == 73)
		{
			Say("the flag does not belong to the place", Layout.HasFlag);
			for (int i = 0; i < 3; i++)
				place.Get<Population>().Add(ModContent.GetInstance<Mason>());
			Store.Nearest(place.Center);
			Store.Put(ItemID.Wood, 60);
			Store.Put(ItemID.WoodWall, 60);
			goblin = NPC.NewNPCDirect(null, (house.X - 10) * 16, Floor * 16, NPCID.GoblinWarrior);
			(goblin.aiStyle, goblin.damage) = (-1, 0);
			var breaker = new Breaker(100);
			Say("a house can be broken in peace", !Breaking.May(goblin, breaker, house.X + 4, house.Y));
			Atlas.SetState<Attacked>(place);
			Say("the layout is not open", Layout.IsOpen && Layout.HasPlan);
			Say("the house cannot be broken in danger", Breaking.May(goblin, breaker, house.X + 4, house.Y));
			Say("the flag or its ground can be broken", !Breaking.May(goblin, breaker, flag.X, flag.Y + 1) && !Breaking.May(goblin, breaker, flag.X, Floor));
			Say("a house outside can be broken", !Breaking.May(goblin, breaker, Left + Width + 6, Floor - 1));
			File.WriteAllText(Output + ".dig", $"{dug.X} {dug.Y} {changed.X} {changed.Y}"); // The player digs these two.
		}
		if (time == 190)
		{
			Say("the player could not dig", !Main.tile[dug.X, dug.Y].HasTile && !Main.tile[changed.X, changed.Y].HasTile);
			Say("what the player dug counts as material of the place", Loot.Count, 0);
			foreach (Item item in Main.item)
				item.active = false;
			WorldGen.PlaceTile(changed.X, changed.Y, TileID.Stone, true, true);
			typeof(Ground).GetMethod("Note", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { changed.X, changed.Y });
			before = CountHouse(TileID.WoodBlock);
			for (int i = 0; i < 8; i++)
				Breaking.Hit(goblin, new Breaker(100), new Rectangle((house.X + 5) * 16, house.Y * 16, 7 * 16, 5 * 16));
		}
		if (time > 190 && time < 230)
			Breaking.Hit(goblin, new Breaker(100), new Rectangle((house.X + 5) * 16, house.Y * 16, 7 * 16, 5 * 16));
		if (time == 240)
		{
			for (int x = 6; x < 9; x++)
				WorldGen.KillWall(house.X + x, house.Y + 3);
			broken = before - CountHouse(TileID.WoodBlock);
			Say($"monsters broke {broken} blocks", broken >= 10);
			int marked = Loot.Count;
			Say("nothing fell down", marked > 0);
			Item[] fallen = Main.item.Where(item => item.active && item.type == ItemID.Wood).ToArray();
			taken = fallen.Take((fallen.Length + 1) / 2).ToArray();
			foreach (Item item in taken) // The player picks them up: this is how their computer says it.
			{
				picked += item.stack;
				item.playerIndexTheItemIsReservedFor = 0;
			}
		}
		if (time == 241)
		{
			foreach (Item item in taken)
				item.active = false;
		}
		if (time == 243)
		{
			Say($"picked up {picked}, remembered {Layout.OwedBy(Main.player[0].name, ItemID.Wood)}", picked > 0 && Layout.OwedBy(Main.player[0].name, ItemID.Wood) == picked);
			Layout.Use(Main.player[0]);
			Say("they rebuild while it is dangerous", place.Get<Board>().All.OfType<Build>().Any() == false);
			var saved = new Terraria.ModLoader.IO.TagCompound();
			Layout.Save(saved);
			using var file = new MemoryStream();
			Terraria.ModLoader.IO.TagIO.ToStream(saved, file);
			Layout.Load(saved);
			Note($"saved with {file.Length} bytes");
			Say("a debt is lost when the world is closed", Layout.IsOpen && Layout.OwedBy(Main.player[0].name, ItemID.Wood) == picked);
			Atlas.SetState<Calm>(place);
			Say("the layout stays open in peace", !Layout.IsOpen && Layout.HasPlan && !Breaking.May(goblin, new Breaker(100), house.X + 1, house.Y));
			before = Store.Count(ItemID.Wood);
			File.WriteAllText(Output + ".use", $"{place.Id} {picked}"); // Now the player uses the flag, and has one piece less than they picked up.
		}
		if (time > 243 && place.Get<Board>().All.OfType<Build>().Any(build => build.IsLayout) || time == 600)
		{
			Rebuild();
			Finish();
		}
	}

	private void Rebuild()
	{
		int fell = Store.Count(ItemID.Wood) - before;
		Say($"came back into the storehouse: {fell} of {broken}, the player kept one", fell == broken - 1);
		Say("the people have nothing to do", place.Get<Board>().All.OfType<Build>().Any(build => build.IsLayout));
		int missing = Layout.CountMissing(), seconds = Live(150, () => !Layout.HasPlan);
		Note($"{missing} parts rebuilt in {seconds} s");
		if (Layout.HasPlan)
			Note(Missing());
		Say($"not rebuilt: {Layout.CountMissing()}", !Layout.HasPlan);
		Say($"the house has {CountHouse(TileID.WoodBlock)} blocks of wood", CountHouse(TileID.WoodBlock) == 12 + 7 + 4 - 2);
		Say($"it has {CountWalls()} background walls", CountWalls() == 73);
		Say("what the player dug came back", !Main.tile[dug.X, dug.Y].HasTile);
		Say("what the player changed is gone", Main.tile[changed.X, changed.Y].TileType == TileID.Stone);
		Say("the rebuilt house is not the player's anymore", place.Get<Ground>().IsFromPlayer(house.X + 8, house.Y) && Built.IsFromPlayer(house.X + 8, house.Y));
		WorldGen.KillTile(flag.X, flag.Y, noItem: true);
		Atlas.UpdateSecond(place);
		Say("a flag that is gone still counts", !Layout.HasFlag);
	}

	private void Build()
	{
		for (int x = Left - 5; x < Left + Width + 15; x++)
		{
			for (int y = Floor - 45; y < Floor + 20; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y >= Floor)
					WorldGen.PlaceTile(x, y, TileID.Stone, true, true);
			}
		}
		place = new Place("siege") { Name = "Siege", Area = new Rectangle(Left, Floor - 45, Width, 60), Spots = { new Spot("square", new Point(Left + 20, Floor)) } };
		Atlas.Add(place);
		(Main.dayTime, Main.time, Main.raining) = (true, 20000, false);
		MethodInfo note = typeof(Ground).GetMethod("Note", BindingFlags.Static | BindingFlags.NonPublic);
		Persona first = place.Get<Population>().Add(ModContent.GetInstance<Resting>()); // Only places with people remember who builds.
		for (int x = 0; x < 12; x++)
		{
			for (int y = 0; y < 8; y++)
			{
				if (!IsHouse(x, y))
				{
					Main.tile[house.X + x, house.Y + y].WallType = WallID.Wood;
					continue;
				}
				WorldGen.PlaceTile(house.X + x, house.Y + y, TileID.WoodBlock, true, true);
				note.Invoke(null, new object[] { house.X + x, house.Y + y });
				Built.Note(house.X + x, house.Y + y);
			}
		}
		WorldGen.PlaceTile(Left + Width + 6, Floor - 1, TileID.WoodBlock, true, true);
		Built.Note(Left + Width + 6, Floor - 1);
	}

	/// <summary>What is wrong, and what everybody does. Tiles are counted from the corner of the house.</summary>
	private string Missing()
	{
		var plan = (Blueprint)typeof(Layout).GetField("plan", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Layout);
		Point at = place.Area.Location;
		var wrong = Enumerable.Range(0, plan.Width * plan.Height).Select(i => (X: i % plan.Width, Y: i / plan.Width))
			.Where(p => !plan.IsRight(p.X, p.Y, at, false) || !plan.IsRight(p.X, p.Y, at, true))
			.Select(p => $"({at.X + p.X - house.X},{at.Y + p.Y - house.Y}: {plan[p.X, p.Y].Tile}/{plan[p.X, p.Y].Wall}, there {Main.tile[at.X + p.X, at.Y + p.Y].HasTile} {Main.tile[at.X + p.X, at.Y + p.Y].TileType})");
		var people = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident).Select(npc => $"{((Resident)npc.ModNPC).Persona.Job.Name} {npc.Bottom.ToTileCoordinates() - house} {((Resident)npc.ModNPC).Persona.Order?.GetType().Name} {string.Join(",", ((Resident)npc.ModNPC).Persona.Bag.Items.Select(item => item.Name + item.stack))}");
		var build = place.Get<Board>().All.OfType<Build>().FirstOrDefault();
		object Of(string field) => typeof(Build).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(build);
		if (build != null)
		{
			Note($"DIAG store stone {Store.Count(ItemID.StoneBlock)}; jobs {string.Join(" ", (Dictionary<int, (int X, int Y, bool Wall)>)Of("jobs"))}; fetching {string.Join(" ", (Dictionary<int, (int Item, int Count)>)Of("fetching"))}; none {string.Join(" ", (HashSet<int>)Of("none"))}; skipped {string.Join(" ", (HashSet<(int, int)>)Of("skipped"))}; at {place.Area.Location - house}");
			foreach (NPC npc in Main.npc.Where(npc => npc.active && npc.ModNPC is Resident))
			{
				var body = (Resident)npc.ModNPC;
				Note($"DIAG {body.Persona.Id} {body.Persona.Job.Name} {npc.position / 16 - house.ToVector2()} v {npc.velocity} {body.Habit?.Name} {body.Persona.Order?.GetType().Name} climbing {PathKit.Game.Walker.Of(npc).IsClimbing} blocked {PathKit.Game.Walker.Of(npc).IsBlocked} down {body.Persona.Down} food {body.Persona.Food:F0}");
			}
		}
		return string.Join(" ", wrong) + "; " + string.Join("; ", people) + "; " + string.Join(",", place.Get<Board>().All.Select(order => $"{order.GetType().Name} pause {order.Pause} missing {order.Missing}"));
	}

	/// <summary>As a message of a player would do it.</summary>
	private static void FlagCarePlant()
	{
		int type = ModContent.TileType<LayoutFlagTile>();
		WorldGen.PlaceObject(flag.X, flag.Y + 3, type, true);
		typeof(FlagCare).GetMethod("Plant", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { flag.X, flag.Y + 3, null });
	}

	/// <summary>Lets everybody work faster than the clock.</summary>
	private int Live(int seconds, Func<bool> until)
	{
		for (int i = 0; i < seconds * 60; i++)
		{
			clock.SetValue(null, Main.GameUpdateCount + 1);
			Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			foreach (NPC npc in Main.npc)
			{
				if (npc.active && npc.ModNPC is Resident)
					npc.UpdateNPC(npc.whoAmI);
			}
			if (i % 60 == 0)
				Atlas.UpdateSecond(place);
			if (i % 30 == 0 && until())
				return i / 60;
		}
		return seconds;
	}

	private void Finish()
	{
		time = -2;
		File.WriteAllLines(Output + ".part", lines);
		File.Move(Output + ".part", Output, true);
	}
}
