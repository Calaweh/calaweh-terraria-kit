using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using PlaceKit.Orders;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>How much places like each other: from -100 to 100. Trade makes it more. Friends send guards when one of them is attacked.</summary>
public class Bonds : PlaceData
{
	public const int Friends = 20;

	private readonly Dictionary<string, int> all = new();

	public int With(Place other) => all.GetValueOrDefault(other.Key);

	/// <summary>Always the same from both sides.</summary>
	public static void Change(Place one, Place other, int more)
	{
		foreach ((Place place, Place with) in new[] { (one, other), (other, one) })
		{
			var bonds = place.Get<Bonds>();
			bonds.all[with.Key] = Math.Clamp(bonds.With(with) + more, -100, 100);
			bonds.Sync();
		}
	}

	public IEnumerable<Place> All => all.Where(pair => pair.Value >= Friends).Select(pair => Atlas.Find(pair.Key)).Where(place => place != null);

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["with"], tag["much"]) = (all.Keys.ToList(), all.Values.ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		foreach ((string with, int much) in tag.GetList<string>("with").Zip(tag.GetList<int>("much")))
			all[with] = much;
	}
}

/// <summary>Sends goods to places that lack them, and guards to friends in danger.</summary>
public class Trade : PlaceData
{
	private const int Every = 1440, Much = 40, Little = 10, AtOnce = 30; // Seconds; pieces.
	private const int MostHelpers = 2, HelpEvery = 600;

	private int time = Main.rand?.Next(Every) ?? 0, helped = HelpEvery;

	public override void UpdateSecond()
	{
		if (Place.Get<Population>().All.Count == 0 || !PlaceKitConfig.Rules.PlacesTrade)
			return;
		helped++;
		if (Place.State.IsDangerous && helped > HelpEvery)
			AskForHelp();
		if (++time % Every == 0 && Place.State.IsNormal)
			Send();
	}

	/// <summary>Somebody walks to another place with goods. A player can go along, or lie in wait.</summary>
	public Caravan Send()
	{
		var store = Place.Get<Storehouse>();
		Dictionary<int, int> stock = store.Stock();
		foreach (Place other in Atlas.All.Where(other => other != Place && other.State.IsNormal && other.Get<Population>().All.Count > 0).OrderBy(other => Vector2.DistanceSquared(other.Center, Place.Center)).ToList())
		{
			Dictionary<int, int> theirs = other.Get<Storehouse>().Stock();
			int item = stock.Where(pair => pair.Value >= Much && theirs.GetValueOrDefault(pair.Key) < Little).OrderByDescending(pair => pair.Value).Select(pair => pair.Key).FirstOrDefault();
			Persona trader = Place.Get<Population>().All.Where(who => who.Down == 0 && who.Order == null && !who.Job.Fights).MaxBy(who => who.Energy);
			if (item == 0 || trader == null)
				continue;
			var order = new Caravan { For = trader.Id, Item = item, Count = store.Take(item, AtOnce), To = other.Key };
			Place.Get<Board>().Post(order);
			Packets.Tell(Place, "Mods.PlaceKit.Trade.Leaves", other.Name);
			return order;
		}
		return null;
	}

	private void AskForHelp()
	{
		helped = 0;
		foreach (Place friend in Place.Get<Bonds>().All.Where(friend => friend.State.IsNormal))
		{
			foreach (Persona guard in friend.Get<Population>().All.Where(who => who.Job.Fights && who.Down == 0 && !who.IsAway).Take(MostHelpers).ToList())
			{
				friend.Get<Board>().Leave(guard);
				friend.Get<Board>().Post(new Aid { For = guard.Id, To = Place.Key });
			}
			Packets.Tell(Place, "Mods.PlaceKit.Trade.Help", friend.Name);
			return;
		}
	}

	public override void Save(TagCompound tag) => tag["time"] = time % Every;
	public override void Send(TagCompound tag) { }
	public override void Load(TagCompound tag) => time = tag.GetInt("time");
}

/// <summary>
/// A walk to another place and back. While no player is near the walker has no body, and only the point where they would be moves on.
/// </summary>
public abstract class Journey : Order
{
	private const float Pace = 1.0f * 60 / 16; // Tiles per second.
	private const int Seen = 100, Step = 45, AtGoal = 6; // Tiles.

	private bool hasLeft;

	/// <summary>Key of the other place.</summary>
	public string To { get; set; } = "";

	/// <summary>The column where the walker is.</summary>
	public float X { get; set; }

	public bool IsBack { get; private set; }

	public override float Wish => 95;
	public override bool IsFar => true;

	protected Place Goal => IsBack ? Place : Atlas.Find(To);

	/// <summary>In tiles for each second.</summary>
	protected virtual float Speed => Pace;

	/// <summary>In every update at the other place.</summary>
	/// <returns>True when they can go home.</returns>
	protected abstract bool Arrive(Persona who, Resident body);

	/// <summary>In every second on the way there.</summary>
	protected virtual void Travel(Persona who, Vector2 where) { }

	private static Point Gate(Place place) => place.SpotsOf("square").Concat(place.SpotsOf(Storehouse.Spot)).Select(spot => (Point?)spot.Tile).FirstOrDefault() ?? Resident.GroundAt(place.Area.Center) ?? place.Area.Center;

	public override Progress Work(Worker worker)
	{
		if (Goal is not Place goal)
			return Progress.Impossible;
		Point here = worker.NPC.Bottom.ToTileCoordinates(), end = Gate(goal);
		(X, hasLeft) = (here.X, true);
		if (Main.GameUpdateCount % 60 == 0)
			Travel(worker.Persona, worker.NPC.Center);
		if (Math.Abs(here.X - end.X) < AtGoal)
			return Reached(worker.Persona, worker.Body);
		// Not the whole way at once: from hill to hill.
		int x = Math.Abs(end.X - here.X) <= Step ? end.X : here.X + Math.Sign(end.X - here.X) * Step;
		if (worker.Body.HasNoGoal || Math.Abs(worker.Body.GoalX - here.X) < 8 || Math.Sign(worker.Body.GoalX - here.X) != Math.Sign(end.X - here.X))
			next = x == end.X ? end : Resident.GroundAt(new Point(x, here.Y - 1)) ?? Surface(x) ?? end;
		worker.GoTo(next);
		return Progress.GoesOn;
	}

	private Point next;

	private static Point? Surface(int x)
	{
		for (int y = 50; y < Main.worldSurface + 100; y++)
		{
			if (WorldGen.SolidTile(x, y))
				return new Point(x, y);
		}
		return null;
	}

	private Progress Reached(Persona who, Resident body)
	{
		if (IsBack)
			return Progress.Done;
		IsBack = Arrive(who, body);
		return Progress.GoesOn;
	}

	public override Progress WorkUnseen(Persona who)
	{
		if (Goal is not Place goal)
			return Progress.Impossible;
		if (!hasLeft)
			(X, hasLeft) = (Gate(Place).X, true);
		int end = Gate(goal).X;
		if (Math.Abs(X - end) < AtGoal)
			return Reached(who, null);
		X += Math.Sign(end - X) * Math.Min(Speed, Math.Abs(end - X));
		if (Surface((int)X) is not Point ground)
			return Progress.GoesOn;
		Vector2 where = ground.ToWorldCoordinates();
		Travel(who, where);
		foreach (Player player in Main.ActivePlayers)
		{
			if (Vector2.Distance(player.Center, where) < Seen * 16)
			{
				Resident.Appear(Place, who, ground);
				break;
			}
		}
		return Progress.GoesOn;
	}

	public override void Save(TagCompound tag) => (tag["to"], tag["x"], tag["back"], tag["left"]) = (To, X, IsBack, hasLeft);
	public override void Load(TagCompound tag) => (To, X, IsBack, hasLeft) = (tag.GetString("to"), tag.GetFloat("x"), tag.GetBool("back"), tag.GetBool("left"));
}

/// <summary>Brings goods to another place. Whoever goes along gets something for it; whoever knocks the trader out can take them.</summary>
public class Caravan : Journey
{
	private const int Beside = 40 * 16;

	private readonly Dictionary<string, int> company = new(); // Seconds that players were near.
	private int seconds;

	public int Item { get; set; }
	public int Count { get; set; }

	protected override void Travel(Persona who, Vector2 where)
	{
		if (IsBack)
			return;
		seconds++;
		foreach (Player player in Main.ActivePlayers)
		{
			if (!player.dead && player.Distance(where) < Beside)
				company[player.name] = company.GetValueOrDefault(player.name) + 1;
		}
	}

	protected override bool Arrive(Persona who, Resident body)
	{
		Place there = Goal;
		var store = there.Get<Storehouse>();
		if (store.Nearest(there.Center) != null)
			store.Put(Item, Count);
		Place.Get<Storehouse>().Put(ItemID.SilverCoin, Math.Max(1, ContentSamples.ItemsByType[Item].value * Count / 500));
		Bonds.Change(Place, there, 6);
		Packets.Tell(there, "Mods.PlaceKit.Trade.Arrives", Place.Name);
		foreach (Player player in Main.ActivePlayers)
		{
			if (seconds == 0 || company.GetValueOrDefault(player.name) < seconds / 2)
				continue;
			Terraria.Item.NewItem(null, player.Hitbox, ItemID.GoldCoin, 1 + Math.Min(4, seconds / 90));
			Place.Get<Favour>().Change(player, 8);
			there.Get<Favour>().Change(player, 5);
			Packets.Tell(player, "Mods.PlaceKit.Trade.Thanks", Place.Name);
		}
		Count = 0;
		return true;
	}

	/// <summary>The trader was knocked out on the way: the goods lie on the ground.</summary>
	internal void Drop(Vector2 where)
	{
		if (Count > 0)
			Terraria.Item.NewItem(null, new Rectangle((int)where.X - 8, (int)where.Y - 8, 16, 16), Item, Count);
		if (Count > 0 && Atlas.Find(To) is Place other)
			Bonds.Change(Place, other, -2);
		Count = 0;
	}

	public override void OnEnd(bool isDone)
	{
		if (Count > 0) // Back into the storehouse, for example when the other place is gone.
			Place.Get<Storehouse>().Put(Item, Count);
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		(tag["item"], tag["count"]) = (Item > 0 ? ItemIO.Save(new Item(Item)) : new TagCompound(), Count);
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		(Item, Count) = (ItemIO.Load(tag.GetCompound("item")).type, tag.GetInt("count"));
	}
}

/// <summary>A guard runs to a friendly place in danger, and comes back when it is over.</summary>
public class Aid : Journey
{
	private const int Longest = 8 * 60;

	protected override float Speed => 2.6f * 60 / 16;
	public override bool Hurries => true;
	public override string Helps => To;

	protected override bool Arrive(Persona who, Resident body) => Age > Longest || Atlas.Find(To)?.State.IsDangerous != true;
}
