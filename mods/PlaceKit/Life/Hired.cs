using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Law;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Orders;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>Work for a player, who pays for it. One at a time for each person. It ends when the player leaves the world.</summary>
public abstract class Commission : Order
{
	/// <summary>Name of the player.</summary>
	public string Owner { get; set; } = "";
	public int Price { get; set; }

	public Player Player => Main.player.FirstOrDefault(player => player.active && player.name == Owner);

	public override float Wish => 95;

	/// <summary>They leave their place for it, so they are not hidden when nobody is there.</summary>
	public override bool IsFar => true;

	/// <summary>Fights everything that is wild and comes near.</summary>
	public virtual bool Fights => false;

	/// <summary>The part of the money that is given back when it ends too early.</summary>
	protected virtual float Refund => 0.5f;

	private const int Lesson = 10; // Experience.

	public override void OnEnd(bool isDone)
	{
		Place.Get<Population>().Sync(); // They are free again.
		if (isDone)
			Place.Get<Population>().ById(For)?.Learn(Lesson);
		if (Player is not Player owner)
			return;
		if (!isDone && Price > 0)
			Give(owner, Price * Refund);
		if (isDone)
			Place.Get<Favour>().Do<GaveWork>(owner);
		Packets.Tell(owner, isDone ? "Mods.PlaceKit.Hired.Done" : "Mods.PlaceKit.Hired.Failed", Place.Get<Population>().ById(For)?.Name ?? "", ((Order)Kind).DisplayName.Key);
	}

	private static void Give(Player player, float copper)
	{
		int[] coins = Utils.CoinsSplit((long)copper);
		for (int i = 0; i < coins.Length; i++)
		{
			if (coins[i] > 0)
				Item.NewItem(null, player.Hitbox, ItemID.CopperCoin + i, coins[i]);
		}
	}

	public override void Save(TagCompound tag) => (tag["owner"], tag["price"]) = (Owner, Price);
	public override void Load(TagCompound tag) => (Owner, Price) = (tag.GetString("owner"), tag.GetInt("price"));
}

/// <summary>Digs ore or fells trees around a point, and brings it to the player.</summary>
public abstract class Gather : Commission
{
	private const int Give = 5 * 16, Look = 20;

	private readonly HashSet<Point> bad = new();
	private Point? target;
	private int found, wait;
	private bool isOver;

	public int Count { get; set; } = 30;

	/// <summary>In tiles. They dig only here.</summary>
	public Rectangle Area { get; set; }

	/// <summary>Only what gives this item. 0 for anything of the kind.</summary>
	public int Item { get; set; }

	public override float DonePart => (float)found / Count;

	/// <summary>Whether this tile is what they look for.</summary>
	protected abstract bool IsWanted(int x, int y);
	protected abstract Progress Strike(Worker worker, Point tile);

	/// <summary>Whether this item counts.</summary>
	protected abstract bool IsLoot(Item item);

	public override Progress Work(Worker worker)
	{
		if (Player is not Player owner)
			return Progress.Impossible;
		found = worker.Bag.Count(IsLoot);
		isOver |= found >= Count || worker.Bag.Free == 0;
		if (isOver)
			return Bring(worker, owner);
		Ground.Give(this, Area);
		if (target is not Point tile)
		{
			if (++wait % Look != 0)
				return Progress.GoesOn;
			target = Find(worker.NPC.Center.ToTileCoordinates());
			isOver = target == null;
			return Progress.GoesOn;
		}
		if (!IsWanted(tile.X, tile.Y))
			target = null;
		else if (worker.Reach(tile))
		{
			switch (Strike(worker, tile))
			{
				case Progress.Done:
					target = null;
					break;
				case Progress.Impossible: // The tool is too weak for this one.
					bad.Add(tile);
					target = null;
					break;
			}
		}
		return Progress.GoesOn;
	}

	private Progress Bring(Worker worker, Player owner)
	{
		if (found == 0)
			return Progress.Impossible;
		if (owner.dead || owner.Distance(worker.NPC.Center) > Give && !worker.GoTo(Resident.GroundAt(owner.Bottom.ToTileCoordinates()) ?? owner.Bottom.ToTileCoordinates(), Give))
			return Progress.GoesOn;
		for (int i = worker.Bag.Items.Count - 1; i >= 0; i--)
		{
			if (!IsLoot(worker.Bag.Items[i]))
				continue;
			Item item = worker.Bag.TakeAt(i);
			Terraria.Item.NewItem(null, owner.Hitbox, item.type, item.stack);
		}
		return Progress.Done;
	}

	private Point? Find(Point here)
	{
		Point? best = null;
		int least = int.MaxValue;
		for (int x = Area.Left; x < Area.Right; x++)
		{
			for (int y = Area.Top; y < Area.Bottom; y++)
			{
				int far = Math.Abs(x - here.X) + Math.Abs(y - here.Y) * 2;
				if (far >= least || !WorldGen.InWorld(x, y, 12) || !IsWanted(x, y) || bad.Contains(new Point(x, y)))
					continue;
				(best, least) = (new Point(x, y), far);
			}
		}
		return best;
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		(tag["count"], tag["area"], tag["item"]) = (Count, Area, Item);
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		(Count, Area, Item) = (tag.GetInt("count"), tag.Get<Rectangle>("area"), tag.GetInt("item"));
	}
}

public class DigOre : Gather
{
	/// <summary>Ore or gems of the game or of any mod.</summary>
	public static bool IsOre(int x, int y) => Main.tile[x, y] is { HasTile: true } tile && (TileID.Sets.Ore[tile.TileType] || tile.TileType is TileID.Sapphire or TileID.Ruby or TileID.Emerald or TileID.Topaz or TileID.Amethyst or TileID.Diamond);

	protected override bool IsWanted(int x, int y)
	{
		return IsOre(x, y) && !(Atlas.At(x, y) is Place owner && Lodes.Has(owner, x, y)) && (Item == 0 || Crafts.ItemOfTile(Main.tile[x, y].TileType, 0) == Item) && Ground.MayDig(Atlas.At(x, y) ?? Place, x, y);
	}

	protected override bool IsLoot(Item item) => Item > 0 ? item.type == Item : item.createTile >= TileID.Dirt && TileID.Sets.Ore[item.createTile] || item.type is >= ItemID.Sapphire and <= ItemID.Diamond;
	protected override Progress Strike(Worker worker, Point tile) => worker.Dig(tile);
}

public class FellTrees : Gather
{
	protected override bool IsWanted(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		return tile.HasTile && TileID.Sets.IsATreeTrunk[tile.TileType] && WorldGen.SolidTile(x, y + 1) && Ground.MayDig(Atlas.At(x, y) ?? Place, x, y);
	}

	protected override bool IsLoot(Item item) => Crafts.AreAlike(item.type, ItemID.Wood) || item.type is ItemID.Acorn;
	protected override Progress Strike(Worker worker, Point tile) => worker.Fell(tile);
}

/// <summary>Goes along with the player and fights at their side.</summary>
public class Escort : Commission
{
	private const int Near = 7 * 16, TooFar = 90 * 16;

	public int Seconds { get; set; } = 10 * 60;

	public override bool Fights => true;
	protected override float Refund => Math.Max(0, 1 - (float)Age / Seconds);
	public override float DonePart => Math.Min(1, (float)Age / Seconds);

	public override Progress Work(Worker worker)
	{
		if (Player is not Player owner)
			return Progress.Impossible;
		if (Age > Seconds)
			return Progress.Done;
		if (owner.dead)
			return Progress.GoesOn;
		if (owner.Distance(worker.NPC.Center) > TooFar) // Such as after a teleport.
			worker.Body.MoveTo(Resident.GroundAt(owner.Bottom.ToTileCoordinates()) ?? owner.Bottom.ToTileCoordinates());
		else if (owner.Distance(worker.NPC.Center) > Near)
			worker.GoTo(Resident.GroundAt(owner.Bottom.ToTileCoordinates()) ?? owner.Bottom.ToTileCoordinates(), Near);
		else
			worker.Body.GoTo(null);
		return Progress.GoesOn;
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		tag["seconds"] = Seconds;
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		Seconds = tag.GetInt("seconds");
	}
}

/// <summary>Stays at one point and fights what comes near.</summary>
public class HoldPoint : Escort
{
	public Point Where { get; set; }

	public override Progress Work(Worker worker)
	{
		if (Player == null)
			return Progress.Impossible;
		if (Age > Seconds)
			return Progress.Done;
		worker.GoTo(Where, 24);
		return Progress.GoesOn;
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		tag["where"] = Where.ToVector2();
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		Where = tag.Get<Vector2>("where").ToPoint();
	}
}

// Asking for it in a conversation.

/// <summary>A question that only the server can answer, because only it knows the bags, orders and chests.</summary>
public abstract class ServerTopic : Topic
{
	protected static NetworkText Say(string key, params object[] values) => NetworkText.FromKey("Mods.PlaceKit.Hired." + key, values);

	/// <summary>In copper. It is paid before the question is sent, and given back when the answer is no.</summary>
	public override int PriceFor(Talk talk) => 0;

	/// <summary>Where the world is calculated.</summary>
	/// <param name="works">False: nothing happened, and the money goes back.</param>
	public abstract NetworkText Serve(Talk talk, int price, out bool works);

	public override string Answer(Talk talk)
	{
		int price = PriceFor(talk);
		if (price > 0 && !talk.Player.BuyItem(price))
			return Language.GetTextValue("Mods.PlaceKit.Hired.TooPoor");
		if (Main.netMode == NetmodeID.MultiplayerClient)
		{
			Packets.SendAsk(talk, this, price);
			return "...";
		}
		NetworkText said = Serve(talk, price, out bool works);
		if (!works)
			PayBack(price);
		return said.ToString();
	}

	internal static void PayBack(int price)
	{
		int[] coins = Utils.CoinsSplit(price);
		for (int i = 0; i < coins.Length; i++)
		{
			if (coins[i] > 0)
				Main.LocalPlayer.QuickSpawnItem(null, ItemID.CopperCoin + i, coins[i]);
		}
	}

	/// <summary>Friends pay less, and so does everybody when the other one is content.</summary>
	protected static int Fair(Talk talk, int copper)
	{
		float factor = 1;
		Atlas.ForGlobals(global => factor *= Math.Max(0, global.Price(talk.Place, talk.Player)));
		return (int)(factor * copper * (PlaceKitConfig.Rules.HirePrices / 100f) * (1.3f - talk.Place.Get<Favour>().Of(talk.Player) / 200f) * (talk.Temper is Friendly ? 0.9f : 1) * (talk.Place.Get<Haggle>().Percent(talk.Player, talk.Persona) / 100f));
	}
}

/// <summary>Base for asking somebody to work for a player.</summary>
public abstract class Hire : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Work;
	public override LocalizedText Question => Text(nameof(Question), () => "?");

	public override bool Fits(Talk talk) => base.Fits(talk) && PlaceKitConfig.Rules.PeopleCanBeHired && talk.Job.CanBeHired && talk.Persona.Order is not Law.Duty && !talk.Persona.IsHired && !talk.Place.State.IsDangerous;

	protected abstract Commission Make(Talk talk);

	/// <summary>Null when they can do it, otherwise the reason.</summary>
	protected virtual NetworkText Refuse(Talk talk) => null;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = false;
		if (talk.Place.Get<Favour>().Of(talk.Player) <= -30)
			return Say("Dislikes");
		if (talk.Persona.IsHired)
			return Say("Busy");
		if (Refuse(talk) is NetworkText reason)
			return reason;
		Commission order = Make(talk);
		(order.Owner, order.Price) = (talk.Player.name, price);
		var board = talk.Place.Get<Board>();
		board.Leave(talk.Persona);
		board.Post(order);
		talk.Persona.Order = order;
		order.Workers.Add(talk.Persona.Id);
		talk.Place.Get<Population>().Sync();
		works = true;
		return Say("Agrees");
	}

	/// <summary>In tiles, more below the player than above.</summary>
	protected static Rectangle Around(Talk talk, int width, int height)
	{
		Point middle = talk.Player.Center.ToTileCoordinates();
		return new Rectangle(middle.X - width, middle.Y - height / 3, width * 2, height);
	}
}

public class HireDigger : Hire
{
	public override float Order => 20;
	public override int PriceFor(Talk talk) => Fair(talk, Item.buyPrice(silver: 60));
	protected override NetworkText Refuse(Talk talk) => talk.Persona.Bag.Best(item => item.pick) == null ? Say("NoTool") : null;

	protected override Commission Make(Talk talk)
	{
		Item held = talk.Player.HeldItem;
		bool isOre = held.createTile >= TileID.Dirt && TileID.Sets.Ore[held.createTile];
		return new DigOre { For = talk.Persona.Id, Area = Around(talk, 70, 150), Item = isOre ? held.type : 0 };
	}
}

public class HireWoodcutter : Hire
{
	public override float Order => 21;
	public override int PriceFor(Talk talk) => Fair(talk, Item.buyPrice(silver: 30));
	protected override NetworkText Refuse(Talk talk) => talk.Persona.Bag.Best(item => item.axe) == null ? Say("NoTool") : null;
	protected override Commission Make(Talk talk) => new FellTrees { For = talk.Persona.Id, Area = Around(talk, 120, 120), Count = 80 };
}

public class HireFighter : Hire
{
	public override float Order => 22;
	public override int PriceFor(Talk talk) => Fair(talk, Item.buyPrice(gold: talk.Job.Fights ? 2 : 1));
	protected override NetworkText Refuse(Talk talk) => talk.Persona.Weapon == 0 ? Say("NoTool") : talk.Temper.IsTimid && !talk.Job.Fights ? Say("Afraid") : null;
	protected override Commission Make(Talk talk) => new Escort { For = talk.Persona.Id };
}

public class HireGuard : HireFighter
{
	public override float Order => 23;

	protected override Commission Make(Talk talk)
	{
		Point feet = talk.Player.Bottom.ToTileCoordinates();
		return new HoldPoint { For = talk.Persona.Id, Where = Resident.GroundAt(feet) ?? feet };
	}
}

/// <summary>Sends somebody home again.</summary>
public class Dismiss : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Work;
	public override float Order => 0;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Persona.IsHired;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = true;
		if (talk.Persona.Order is Commission order && order.Owner == talk.Player.name)
			talk.Place.Get<Board>().End(order, false);
		else if (talk.Persona.Order is Commission)
			return Say("OfAnother");
		return Say("Goodbye");
	}
}

/// <summary>What is going on: all orders with their workers and what is missing.</summary>
public class AskOrders : ServerTopic
{
	public override float Order => 4;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = true;
		var people = talk.Place.Get<Population>();
		Order[] orders = talk.Place.Get<Board>().All.Where(order => order is not Stow).Take(5).ToArray();
		if (orders.Length == 0)
			return Say("NoOrders");
		object[] lines = orders.Select(order =>
		{
			string who = string.Join(", ", order.Workers.Select(id => people.ById(id)?.DisplayName));
			NetworkText name = NetworkText.FromKey(order.Kind.DisplayName.Key), part = NetworkText.FromLiteral($"{order.DonePart:P0}");
			return order.Missing > 0 && order.Workers.Count == 0 ? Say("LineMissing", name, part, NetworkText.FromKey(Lang.GetItemName(order.Missing).Key)) : (object)Say("Line", name, part, who == "" ? "-" : who);
		}).ToArray();
		return NetworkText.FromFormattable(string.Join("\n", lines.Select((_, i) => $"{{{i}}}")), lines);
	}
}

/// <summary>What somebody has with them.</summary>
public class AskBag : ServerTopic
{
	public override float Order => 5;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = true;
		object[] items = talk.Persona.Bag.Items.Take(12).Select(item => item.stack > 1 ? NetworkText.FromFormattable($"{{0}} x{item.stack}", NetworkText.FromKey(Lang.GetItemName(item.type).Key)) : (object)NetworkText.FromKey(Lang.GetItemName(item.type).Key)).ToArray();
		return items.Length == 0 ? Say("EmptyBag") : Say("Bag", NetworkText.FromFormattable(string.Join(", ", items.Select((_, i) => $"{{{i}}}")), items));
	}
}

/// <summary>Gives the item in the hand to somebody, such as a better pickaxe.</summary>
public class GiveItem : ServerTopic
{
	public override float Order => 6;
	public override bool Fits(Talk talk) => base.Fits(talk) && !talk.Player.HeldItem.IsAir && (Bag.IsGear(talk.Player.HeldItem) || Outfit.CanWear(talk.Player.HeldItem) || Living.IsFood(talk.Player.HeldItem));
	public override LocalizedText Question => Text(nameof(Question), () => "?");

	public override string Answer(Talk talk)
	{
		if (Main.netMode != NetmodeID.MultiplayerClient)
			return base.Answer(talk);
		Item held = talk.Player.HeldItem;
		Packets.SendAsk(talk, this, 0);
		TakeFromHand(held); // After the server has heard of it.
		return "...";
	}

	private static void TakeFromHand(Item held)
	{
		if (--held.stack <= 0)
			held.TurnToAir();
	}

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		Item held = talk.Player.HeldItem;
		if (held.IsAir)
		{
			works = false;
			return Say("EmptyBag");
		}
		NetworkText said = Receive(talk, held);
		TakeFromHand(held);
		works = true;
		return said;
	}

	internal static NetworkText Receive(Talk talk, Item given)
	{
		Item one = given.Clone();
		one.stack = 1;
		if (Living.IsFood(one))
			talk.Persona.Food = 100;
		else if (talk.Persona.Outfit.TryWear(one, out Item before))
		{
			if (before != null && talk.Persona.Bag.Add(before) > 0)
				talk.Place.Get<Storehouse>().Put(before);
		}
		else if (talk.Persona.Bag.Add(one) > 0)
			talk.Place.Get<Storehouse>().Put(one);
		talk.Place.Get<Favour>().Do<GaveGift>(talk.Player, 1 + Math.Min(9, given.value / Item.buyPrice(gold: 1)));
		talk.Place.Get<Population>().Sync(); // They may have a new weapon now.
		return Say("Thanks");
	}
}

/// <summary>Asks the people to build one more house, with the plan that a player has marked last or one of their own.</summary>
public class AskHouse : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Work;
	public override float Order => 24;
	public override LocalizedText Question => Text(nameof(Question), () => "?");
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Job.Builds;
	public override int PriceFor(Talk talk) => Fair(talk, Item.buyPrice(gold: 3));

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = talk.Place.Get<Growth>().TryBuild(isWanted: true);
		return Say(works ? "Builds" : "NoSite");
	}
}
