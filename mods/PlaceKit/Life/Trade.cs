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
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>How much places like each other: from -100 to 100, why, and who owes money to whom. Friends pay less and send guards when one of them is attacked. See <see cref="Reason"/>.</summary>
public class Bonds : PlaceData
{
	public const int Friends = 20;
	private const int Remembered = 3; // Reasons.

	private sealed class Bond
	{
		public int Much, Owes; // Copper.
		public readonly List<string> Why = new(); // The newest one first.
	}

	private readonly Dictionary<string, Bond> all = new();

	public override int Version => 2; // 2: reasons and debts.

	public int With(Place other) => all.GetValueOrDefault(other.Key)?.Much ?? 0;

	/// <summary>In copper: what this place still has to pay to the other one.</summary>
	public int Owes(Place other) => all.GetValueOrDefault(other.Key)?.Owes ?? 0;

	/// <summary>The last things that changed it, the newest one first. The same from both sides.</summary>
	public IEnumerable<Reason> Why(Place other) => all.GetValueOrDefault(other.Key)?.Why.Select(PlaceContent.Find<Reason>).Where(reason => reason != null) ?? Enumerable.Empty<Reason>();

	/// <summary>Always the same from both sides.</summary>
	public static void Change(Place one, Place other, int more) => Set(one, other, one.Get<Bonds>().With(other) + more);

	/// <summary>For a reason, which both of them remember.</summary>
	public static void Change<T>(Place one, Place other) where T : Reason
	{
		Reason reason = ModContent.GetInstance<T>();
		foreach ((Place place, Place with) in new[] { (one, other), (other, one) })
		{
			List<string> why = place.Get<Bonds>().To(with).Why;
			why.Remove(reason.FullName);
			why.Insert(0, reason.FullName);
			if (why.Count > Remembered)
				why.RemoveAt(Remembered);
		}
		Change(one, other, reason.Change);
	}

	internal static void Set(Place one, Place other, int much)
	{
		foreach ((Place place, Place with) in new[] { (one, other), (other, one) })
		{
			var bonds = place.Get<Bonds>();
			bonds.To(with).Much = Math.Clamp(much, -100, 100);
			bonds.Sync();
		}
	}

	internal void Owe(Place other, int more)
	{
		Bond bond = To(other);
		bond.Owes = Math.Max(0, bond.Owes + more);
	}

	private Bond To(Place other)
	{
		if (!all.TryGetValue(other.Key, out Bond bond))
			all[other.Key] = bond = new Bond();
		return bond;
	}

	public IEnumerable<Place> All => Known.Where(place => With(place) >= Friends);

	/// <summary>Everybody they have had to do with.</summary>
	public IEnumerable<Place> Known => all.Keys.Select(Atlas.Find).Where(place => place != null);

	internal static NetworkText NameOf(Place place) => Language.Exists(place.Name) ? NetworkText.FromKey(place.Name) : NetworkText.FromLiteral(place.Name);

	/// <summary>One line for each place they know, for the language of the one who reads it.</summary>
	internal IEnumerable<NetworkText> Tell(int most)
	{
		foreach (Place other in Known.OrderByDescending(other => Math.Abs(With(other))).Take(most))
		{
			string kind = Place.Get<Wars>().IsWith(other) ? "War" : With(other) >= Friends ? "Friend" : With(other) <= Wars.RefuseAt ? "Foe" : "Neutral";
			Reason why = Why(other).FirstOrDefault();
			yield return NetworkText.FromKey("Mods.PlaceKit.Bonds." + kind, NameOf(other), With(other), why == null ? NetworkText.FromLiteral("-") : NetworkText.FromKey(why.DisplayName.Key));
		}
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["with"], tag["much"], tag["owes"], tag["why"]) = (all.Keys.ToList(), all.Values.Select(bond => bond.Much).ToList(), all.Values.Select(bond => bond.Owes).ToList(), all.Values.Select(bond => string.Join(',', bond.Why)).ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		(IList<string> with, IList<int> much, IList<int> owes, IList<string> why) = (tag.GetList<string>("with"), tag.GetList<int>("much"), tag.GetList<int>("owes"), tag.GetList<string>("why"));
		for (int i = 0; i < with.Count; i++)
		{
			var bond = new Bond { Much = much[i], Owes = i < owes.Count ? owes[i] : 0 };
			if (i < why.Count)
				bond.Why.AddRange(why[i].Split(',', StringSplitOptions.RemoveEmptyEntries));
			all[with[i]] = bond;
		}
	}
}

/// <summary>What other places a place gets on with.</summary>
public class AskNeighbours : ServerTopic
{
	private const int Most = 5;

	public override float Order => 4.5f;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = true;
		object[] lines = talk.Place.Get<Bonds>().Tell(Most).ToArray();
		return lines.Length == 0 ? NetworkText.FromKey("Mods.PlaceKit.Bonds.Nobody") : NetworkText.FromFormattable(string.Join("\n", lines.Select((_, i) => $"{{{i}}}")), lines);
	}
}

/// <summary>
/// Sells what there is plenty of to places nearby that lack it, for real money, and sends guards to friends in danger.
/// Whoever needs food pays more for it, may pay later, then asks for help, and at last is angry with those who have plenty.
/// </summary>
public class Trade : PlaceData
{
	public override bool NeedsGround => true;

	private const int Day = 1440, Much = 40, Little = 10, AtOnce = 30; // Seconds; pieces.
	private const int MostHelpers = 2, HelpEvery = 600;
	private const int MostNeighbours = 8, FoodForDays = 1; // The nearest ones.
	private const int LeastPrice = 10, Far = 600; // Copper for one piece; tiles after which a buyer seems half as good.
	private const int AngryAfter = 3, DearestAfter = 4; // Days without enough food.
	private const float DearerEachDay = 0.25f, Tribute = 0.03f;
	private const int LeastTribute = 100, RichFrom = 20_000; // Copper.

	private int time = Main.rand?.Next(Day) ?? 0, helped = HelpEvery;

	public override int Version => 2; // 2: days in need.

	/// <summary>Days in which there was not enough food for everybody.</summary>
	public int DaysInNeed { get; private set; }

	/// <summary>The nearest places on this map where somebody lives. Trade, help and quarrels stay among them, however many places there are.</summary>
	public static IEnumerable<Place> Neighbours(Place place)
		=> Atlas.All.Where(other => other != place && !other.IsBand && other.Get<Population>().All.Count > 0).OrderBy(other => Vector2.DistanceSquared(other.Center, place.Center)).Take(MostNeighbours);

	public override void UpdateSecond()
	{
		if (Place.Get<Population>().All.Count == 0 || !PlaceKitConfig.Rules.PlacesTrade)
			return;
		helped++;
		if (Place.State.IsDangerous && helped > HelpEvery)
			AskForHelp();
		if (++time % Day != 0)
			return;
		LookForNeed();
		if (!Place.State.IsNormal)
			return;
		PayDebts();
		PayTribute();
		Send();
	}

	private static int FoodIn(Dictionary<int, int> stock) => stock.Where(pair => Living.IsFood(ContentSamples.ItemsByType[pair.Key])).Sum(pair => pair.Value);

	private static bool Lacks(Place place, Dictionary<int, int> stock) => FoodIn(stock) < place.Get<Population>().All.Count * FoodForDays;

	/// <summary>Runs by itself once a day.</summary>
	public void LookForNeed()
	{
		if (!Lacks(Place, Place.Get<Storehouse>().Stock()))
		{
			DaysInNeed = 0;
			return;
		}
		DaysInNeed++;
		if (DaysInNeed == AngryAfter - 1)
			Packets.Tell(Place, "Mods.PlaceKit.Trade.Needs");
		if (DaysInNeed < AngryAfter)
			return;
		foreach (Place other in Neighbours(Place).Where(other => !IsAwaited(other) && FoodIn(other.Get<Storehouse>().Stock()) >= Much + other.Get<Population>().All.Count))
			Bonds.Change<LeftInNeed>(Place, other);
	}

	/// <summary>Somebody from there is bringing something.</summary>
	private bool IsAwaited(Place from) => from.Get<Board>().All.Any(order => order is Caravan { IsBack: false } caravan && caravan.To == Place.Key);

	/// <summary>In copper, what another place pays here for some pieces. It is dearer for those who need it, cheaper for friends, and the one who governs has a say.</summary>
	public int PriceFor(Place buyer, int item, int count)
	{
		bool isFood = Living.IsFood(ContentSamples.ItemsByType[item]);
		int usual = Market.Find(item)?.Price ?? Market.WorthOf(item) * 2;
		float price = Math.Max(LeastPrice, isFood ? Math.Min(usual, Economy.Meal) : usual) * (float)count; // Nobody can live on food that costs more than a meal brings.
		if (isFood)
			price *= 1 + Math.Min(DearestAfter, buyer.Get<Trade>().DaysInNeed) * DearerEachDay;
		price *= 1 - Place.Get<Bonds>().With(buyer) / 400f;
		if (Place.Get<Population>().All.FirstOrDefault(who => who.Job.Governs) is Persona governor)
		{
			foreach (Trait trait in PlaceContent.All<Stat>().OfType<Trait>())
				price = trait.ChangePrice(price, governor.Get(trait));
		}
		return (int)Math.Clamp(price, 1, int.MaxValue / 2);
	}

	/// <summary>Somebody walks to the place that pays the most, with goods that it lacks. A player can go along, or lie in wait.</summary>
	/// <returns>Null when nobody has time, or nobody nearby lacks something and can pay for it.</returns>
	public Caravan Send()
	{
		var store = Place.Get<Storehouse>();
		Dictionary<int, int> stock = store.Stock();
		int people = Place.Get<Population>().All.Count;
		bool needsFood = Lacks(Place, stock);
		KeyValuePair<int, int>[] goods = stock.Where(pair => !Coins.IsCoin(pair.Key) && ContentSamples.ItemsByType[pair.Key].tileWand < 0 && pair.Value >= Much && !(needsFood && Living.IsFood(ContentSamples.ItemsByType[pair.Key]))).ToArray();
		if (goods.Length == 0 || Free() is not Persona trader)
			return null;
		(Place To, int Item, int Price, float Worth) best = default;
		foreach (Place other in Neighbours(Place).Where(other => other.State.IsNormal && other.Get<Trade>().Accepts(Place) && !other.Get<Trade>().IsAwaited(Place)))
		{
			Dictionary<int, int> theirs = other.Get<Storehouse>().Stock();
			bool isHungry = Lacks(other, theirs);
			int money = other.Get<Market>().Money;
			foreach ((int item, int count) in goods)
			{
				bool isNeeded = isHungry && Living.IsFood(ContentSamples.ItemsByType[item]);
				if (!isNeeded && theirs.GetValueOrDefault(item) >= Little)
					continue;
				int price = PriceFor(other, item, Math.Min(AtOnce, count));
				if (price > money && !(isNeeded && other.Get<Bonds>().Owes(Place) == 0)) // Food can be paid later, once.
					continue;
				float worth = price * (isNeeded ? 3 : 1) / (1 + Vector2.Distance(other.Center, Place.Center) / 16 / Far);
				if (worth > best.Worth)
					best = (other, item, price, worth);
			}
		}
		if (best.To == null)
			return null;
		var order = new Caravan { For = trader.Id, Item = best.Item, Count = store.Take(best.Item, AtOnce), To = best.To.Key, Price = best.Price };
		Place.Get<Board>().Post(order);
		Packets.Tell(Place, "Mods.PlaceKit.Trade.Leaves", best.To.Name);
		return order;
	}

	private bool Accepts(Place seller) => Place.Get<Bonds>().With(seller) > Wars.RefuseAt && !Place.Get<Wars>().IsWith(seller);

	private Persona Free() => Place.Get<Population>().All.Where(who => who.Down == 0 && who.Order == null && !who.Job.Fights).MaxBy(who => who.Energy);

	/// <summary>Sends somebody with money to those who have waited for it. Whoever cannot pay is liked less every day.</summary>
	public void PayDebts()
	{
		foreach (Place other in Place.Get<Bonds>().Known.Where(other => Place.Get<Bonds>().Owes(other) > 0).ToList())
		{
			if (Place.Get<Board>().All.Any(order => order is Payment payment && payment.To == other.Key))
				continue; // On the way.
			int copper = Place.Get<Bonds>().Owes(other);
			if (Free() is Persona who && Place.Get<Market>().Pay(copper))
				Place.Get<Board>().Post(new Payment { For = who.Id, To = other.Key, Money = copper });
			else
				Bonds.Change<InDebt>(Place, other);
		}
	}

	/// <summary>Those who are rich enough give a little to their capital, which protects them.</summary>
	public void PayTribute()
	{
		if (Realms.RealmAtlas.Of(Place)?.Capital.Place is not Place capital || capital == Place || Place.Get<Wars>().IsAtWar)
			return;
		var market = Place.Get<Market>();
		int copper = (int)(market.Money * Tribute);
		if (market.Money >= RichFrom && copper >= LeastTribute && Free() is Persona who && market.Pay(copper))
			Place.Get<Board>().Post(new Payment { For = who.Id, To = capital.Key, Money = copper, IsTribute = true });
	}

	/// <summary>The capital comes first, then the others of the realm, then friends.</summary>
	private void AskForHelp()
	{
		helped = 0;
		Realms.Realm realm = Realms.RealmAtlas.Of(Place);
		Place[] friends = Place.Get<Bonds>().All.ToArray();
		foreach (Place friend in (realm?.Places.Where(place => place != Place).OrderByDescending(place => place.Address == realm.Capital) ?? Enumerable.Empty<Place>()).Concat(friends).Distinct().ToList())
		{
			if (!friend.State.IsNormal || friend.Get<Wars>().IsWith(Place))
				continue;
			List<Persona> guards = friend.Get<Population>().All.Where(who => who.Job.Fights && who.Down == 0 && !who.IsAway).Take(MostHelpers).ToList();
			foreach (Persona guard in guards)
			{
				friend.Get<Board>().Leave(guard);
				friend.Get<Board>().Post(new Aid { For = guard.Id, To = Place.Key });
			}
			if (guards.Count == 0)
				continue;
			Packets.Tell(Place, "Mods.PlaceKit.Trade.Help", friend.Name);
			return;
		}
		foreach (Place friend in friends.Where(friend => !Realms.RealmAtlas.AreTogether(Place, friend)))
			Bonds.Change<SentNoHelp>(Place, friend);
	}

	public override void Save(TagCompound tag) => (tag["time"], tag["need"]) = (time % Day, DaysInNeed);
	public override void Send(TagCompound tag) { }
	public override void Load(TagCompound tag) => (time, DaysInNeed) = (tag.GetInt("time"), tag.GetInt("need"));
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

	/// <summary>In copper: what they carry for their place.</summary>
	public int Money { get; set; }

	/// <summary>Goods that they carry.</summary>
	public int Item { get; set; }
	public int Count { get; set; }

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

	/// <summary>Whoever carries it was knocked out on the way: everything lies on the ground.</summary>
	/// <returns>False when there was nothing.</returns>
	internal virtual bool Drop(Vector2 where)
	{
		if (Count == 0 && Money == 0)
			return false;
		var here = new Rectangle((int)where.X - 8, (int)where.Y - 8, 16, 16);
		if (Count > 0)
			Terraria.Item.NewItem(null, here, Item, Count);
		foreach (Item coins in Coins.Of(Money))
			Terraria.Item.NewItem(null, here, coins.type, coins.stack);
		(Count, Money) = (0, 0);
		return true;
	}

	/// <summary>Everything they still have is for their place, also when the other one is gone.</summary>
	public override void OnEnd(bool isDone)
	{
		if (Count > 0)
			Money += Place.Get<Storehouse>().Put(Item, Count) * Market.WorthOf(Item); // What finds no room is sold.
		if (Money > 0)
			Place.Get<Market>().Earn(Money);
		(Count, Money) = (0, 0);
	}

	public override int Version => 2; // 2: money, and goods for every journey.

	public override void Save(TagCompound tag)
	{
		(tag["to"], tag["x"], tag["back"], tag["left"]) = (To, X, IsBack, hasLeft);
		(tag["item"], tag["count"], tag["money"]) = (Item > 0 ? ItemIO.Save(new Item(Item)) : new TagCompound(), Count, Money);
	}

	public override void Load(TagCompound tag)
	{
		(To, X, IsBack, hasLeft) = (tag.GetString("to"), tag.GetFloat("x"), tag.GetBool("back"), tag.GetBool("left"));
		(Item, Count, Money) = (tag.ContainsKey("item") ? ItemIO.Load(tag.GetCompound("item")).type : 0, tag.GetInt("count"), tag.GetInt("money"));
	}
}

/// <summary>Brings goods to another place. Whoever goes along gets something for it; whoever knocks the trader out can take them.</summary>
public class Caravan : Journey
{
	private const int Beside = 40 * 16;

	private readonly Dictionary<string, int> company = new(); // Seconds that players were near.
	private int seconds;

	/// <summary>In copper, for everything.</summary>
	public int Price { get; set; }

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
		int left = store.Nearest(there.Center) != null ? store.Put(Item, Count) : Count;
		if (left == Count)
			return true; // No room, or a player has the chest open: the goods go home again.
		(Price, Count) = ((int)((long)Price * (Count - left) / Count), left);
		if (there.Get<Market>().Pay(Price))
			Money = Price; // The way home is still long.
		else
			there.Get<Bonds>().Owe(Place, Price);
		Bonds.Change<Traded>(Place, there);
		Packets.Tell(there, "Mods.PlaceKit.Trade.Arrives", Place.Name);
		foreach (Player player in Main.ActivePlayers)
		{
			if (seconds == 0 || company.GetValueOrDefault(player.name) < seconds / 2)
				continue;
			Terraria.Item.NewItem(null, player.Hitbox, ItemID.GoldCoin, 1 + Math.Min(4, seconds / 90));
			Place.Get<Favour>().Do<Law.GuardedCaravan>(player, 1.6f);
			there.Get<Favour>().Do<Law.GuardedCaravan>(player);
			Packets.Tell(player, "Mods.PlaceKit.Trade.Thanks", Place.Name);
		}
		return true;
	}

	internal override bool Drop(Vector2 where)
	{
		if (!base.Drop(where))
			return false;
		if (Atlas.Find(To) is Place other)
			Bonds.Change<LostCaravan>(Place, other);
		return true;
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		tag["price"] = Price;
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		Price = tag.GetInt("price");
	}
}

/// <summary>Brings money to another place: a debt, or what a member of a realm gives to its capital. It can be robbed like a caravan, and then the debt stays.</summary>
public class Payment : Journey
{
	public bool IsTribute { get; set; }

	protected override bool Arrive(Persona who, Resident body)
	{
		Goal.Get<Market>().Earn(Money);
		if (!IsTribute)
		{
			Place.Get<Bonds>().Owe(Goal, -Money);
			Bonds.Change<PaidBack>(Place, Goal);
		}
		Money = 0;
		return true;
	}

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		tag["tribute"] = IsTribute;
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		IsTribute = tag.GetBool("tribute");
	}
}

/// <summary>A guard runs to a friendly place in danger, and comes back when it is over.</summary>
public class Aid : Journey
{
	private const int Longest = 8 * 60;

	protected override float Speed => 2.6f * 60 / 16;
	public override bool Hurries => true;
	public override string Helps => IsBack ? null : To;

	private bool isThere;

	public override void Save(TagCompound tag)
	{
		base.Save(tag);
		tag["there"] = isThere;
	}

	public override void Load(TagCompound tag)
	{
		base.Load(tag);
		isThere = tag.GetBool("there");
	}

	protected override bool Arrive(Persona who, Resident body)
	{
		bool isOver = Age > Longest || Atlas.Find(To)?.State.IsDangerous != true;
		if (!isThere && !isOver && Atlas.Find(To) is Place friend)
			Bonds.Change<SentHelp>(Place, friend);
		isThere = true;
		return isOver;
	}
}
