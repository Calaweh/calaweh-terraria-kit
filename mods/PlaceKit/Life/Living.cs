using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Orders;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>Something that people make while they work.</summary>
/// <param name="Seconds">How long one piece takes.</param>
/// <param name="From">What it needs, out of the storehouse.</param>
public sealed record Product(int Item, int Seconds, int Count = 1, params (int Item, int Count)[] From)
{
	/// <summary>Nobody makes more when so many are in the storehouse.</summary>
	public int Most { get; init; } = 99;

	/// <summary>The <see cref="Life.Source"/> it comes from. Needed for everything that is made without material.</summary>
	public System.Type Source { get; init; }
}

/// <summary>
/// What people need and what they make: they get hungry and tired, eat from the storehouse, and fill it with the products of their work.
/// While nobody is near, or the world was closed, only the results are counted. Only where the world is calculated.
/// </summary>
public class Living : PlaceData
{
	private const float Hunger = 100f / 2200, Tiredness = 100f / 1300, Sleep = 100f / 420; // Per second. A day has 1440.
	private const int MostAway = 1440; // Seconds that are caught up.
	private const int CarryAtOnce = 12;

	private long lastSeen; // Real seconds. A world does not notice how long it was closed.

	public static bool IsFood(Item item) => item.buffType is BuffID.WellFed or BuffID.WellFed2 or BuffID.WellFed3;

	/// <summary>From 0 to 100: how somebody feels. Prices, talks and the pace of the work depend on it.</summary>
	public static int MoodOf(Persona who)
	{
		float mood = 25 + who.Food * 0.35f + who.Energy * 0.25f + (who.Home?.State.IsNormal == false ? -25 : 15);
		return (int)Math.Clamp(mood, 0, 100);
	}

	public override void UpdateSecond()
	{
		var people = Place.Get<Population>();
		if (people.All.Count == 0)
			return;
		long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		int missed = lastSeen == 0 ? 0 : (int)Math.Clamp(now - lastSeen - 5, 0, MostAway);
		lastSeen = now;
		if (missed > 30)
			CatchUp(people, missed);
		bool isShort = Place.Get<Board>().All.Any(order => order is Build && order.Missing > 0), isNew = false;
		foreach (Persona who in people.All)
		{
			Live(who, people);
			// A little later back to normal, so that it does not change all the time.
			Trouble trouble = (who.Food < (who.Trouble.HasFlag(Trouble.Hungry) ? 35 : 25) ? Trouble.Hungry : 0) | (who.Energy < (who.Trouble.HasFlag(Trouble.Tired) ? 30 : 20) ? Trouble.Tired : 0) | (isShort ? Trouble.NoMaterial : 0);
			isNew |= trouble != who.Trouble;
			who.Trouble = trouble;
		}
		if (isNew)
			people.Sync();
	}

	/// <summary>The world was closed. Everybody did what they always do, in larger steps.</summary>
	private void CatchUp(Population people, int seconds)
	{
		var money = Place.Get<Economy>();
		foreach (Persona who in people.All)
		{
			float part = Math.Clamp((who.Job.Ends - who.Job.Begins) / 24, 0, 1);
			for (int left = (int)(seconds * part); left > 0; left -= 10)
				Make(who, null, 10);
			money.Work(who, (int)(seconds * part), false);
			for (who.Food -= seconds * Hunger; who.Food < 40 && Eat(who, Place.Get<Storehouse>()); ) { }
			(who.Food, who.Energy) = (Math.Max(0, who.Food), 80);
			who.Age += seconds;
		}
		money.CatchUp(seconds);
	}

	private void Live(Persona who, Population people)
	{
		var body = people.IsShown || who.IsAway ? people.BodyOf(who)?.ModNPC as Resident : null; // Looking for a body that is not there takes long.
		bool sleeps = body == null ? Habit.Hour is > 21.5f or < 5.5f : body.Habit is Sleep && body.HasArrived;
		who.Age++;
		who.Food = Math.Clamp(who.Food - Hunger, 0, 100);
		who.Energy = Math.Clamp(who.Energy + (sleeps ? Sleep : body is { Habit: Rest, HasArrived: true } ? Sleep / 2 : -Tiredness), 0, 100);
		if (who.Down > 0 || who.IsAway)
			return;
		bool works = body == null ? Habit.Hour > who.Job.Begins && Habit.Hour < who.Job.Ends && who.Order == null : body.Habit is Work && body.HasArrived;
		if (works)
			Make(who, body, 1);
		if (works || who.Order is not (null or Commission) || body is { Habit: Watch, HasArrived: true })
			Place.Get<Economy>().Work(who, 1, works);
		if (body == null && who.Food < 40 && who.HungryUntil <= Main.GameUpdateCount && !Eat(who, Place.Get<Storehouse>()))
			who.HungryUntil = Main.GameUpdateCount + 60 * 30; // Nothing there. They look again later.
		int goods = body == null ? 0 : who.Bag.Count(item => !Bag.IsGear(item));
		if (goods >= CarryAtOnce || goods > 0 && !works && Habit.Hour > who.Job.Ends)
		{
			var board = Place.Get<Board>();
			if (who.Order == null && !board.All.Any(order => order is Stow && order.For == who.Id))
				board.Post(new Stow { For = who.Id });
		}
	}

	/// <summary>Works on a product. Whoever is content and has done it often is faster.</summary>
	private void Make(Persona who, Resident body, int seconds)
	{
		Product[] products = who.Job.Products;
		if (products.Length == 0)
			return;
		var store = Place.Get<Storehouse>();
		who.Practice += seconds;
		who.Made += seconds * (0.7f + MoodOf(who) / 200f + Math.Min(0.5f, who.Practice / 20_000f));
		Product product = products[who.Product % products.Length];
		if (who.Made < product.Seconds)
			return;
		(who.Made, who.Product) = (0, who.Product + 1);
		if (store.Nearest(Place.Center) == null || store.Count(product.Item) >= product.Most)
			return;
		Dictionary<int, int> stock = store.Stock();
		if (product.From.Any(need => Crafts.Plan(need.Item, need.Count, stock) == null))
			return;
		foreach ((int item, int count) in product.From)
			store.TakeOrMake(item, count);
		float yield = product.Count;
		Atlas.ForGlobals(global => yield *= global.Yield(Place, who, product));
		int made = (int)(yield + Main.rand.NextFloat());
		if (Source.Of(product) is Source source)
			made = source.Take(Place, who, made);
		int left = body == null ? made : who.Bag.Add(product.Item, made);
		if (left > 0)
			store.Put(product.Item, left);
	}

	internal static bool Eat(Persona who, Storehouse store)
	{
		Item food = who.Bag.Items.FirstOrDefault(IsFood);
		if (food != null)
		{
			who.Bag.Take(food.type, 1);
			if (who.Job.Products.Any(product => product.Item == food.type)) // Made for the place. What somebody gave them is theirs.
				who.Home.Get<Economy>().PayMeal(who);
		}
		else if (store.Items.Where(IsFood).MinBy(item => item.value) is Item found)
		{
			store.Take(found.type, 1);
			who.Home.Get<Economy>().PayMeal(who);
		}
		else
			return false;
		who.Food = Math.Min(100, who.Food + 60);
		return true;
	}

	public override void Save(TagCompound tag) => tag["seen"] = lastSeen;
	public override void Send(TagCompound tag) { }
	public override void Load(TagCompound tag) => lastSeen = tag.GetLong("seen");
}

/// <summary>Brings what they have made into the storehouse.</summary>
public class Stow : Order
{
	public override float Wish => 28;
	public override Progress Work(Worker worker) => worker.Stow();

	public override Progress WorkUnseen(Persona who)
	{
		var store = Place.Get<Storehouse>();
		for (int i = who.Bag.Items.Count - 1; i >= 0; i--)
		{
			if (!Bag.IsGear(who.Bag.Items[i]) && store.Nearest(Place.Center, needsRoom: true) != null)
				store.Put(who.Bag.TakeAt(i));
		}
		return Progress.Done;
	}
}

/// <summary>Goes to the storehouse for something to eat, or to a table where the place has spots of this kind.</summary>
public class EatMeal : Habit
{
	public const string Table = "table";
	private const float Hungry = 45;

	public override float Wish(Resident who)
	{
		if (who.Persona.Food > Hungry || who.Persona.HungryUntil > Main.GameUpdateCount)
			return 0;
		return who.Home.Get<Storehouse>().Chests.Any() ? 44 : 0;
	}

	public override Point? Goal(Resident who) => OwnSpot(who, Table) ?? who.Home.Get<Storehouse>().Chests.Select(chest => (Point?)Storehouse.FeetAt(chest)).FirstOrDefault();
	public override float Reach => 40;

	public override void Act(Resident who)
	{
		if (Atlas.IsAuthority && who.HabitTime % 60 == 59 && !Living.Eat(who.Persona, who.Home.Get<Storehouse>()))
			who.Persona.HungryUntil = Main.GameUpdateCount + 60 * 120; // Nothing there. They look again later.
	}
}

/// <summary>Sits down for a while when they are tired.</summary>
public class Rest : Habit
{
	public override float Wish(Resident who) => who.Persona.Energy < (who.Habit is Rest ? 40 : 12) ? 35 : 0;
	public override Point? Goal(Resident who) => Bed(who);
	public override Pose Pose => Pose.Sit;
}

/// <summary>How much a place likes each player: from -100 to 100. Help makes it more, stealing less. Better friends pay less.</summary>
public class Favour : PlaceData
{
	private readonly Dictionary<string, int> all = new();
	private readonly Dictionary<Chest, (string Player, long Value)> open = new();

	public int Of(Player player) => all.GetValueOrDefault(player.name);

	public void Change(Player player, int more)
	{
		if (!Atlas.IsAuthority || more == 0)
			return;
		all[player.name] = Math.Clamp(Of(player) + more, -100, 100);
		Sync();
	}

	/// <summary>Looks at who takes things out of the storehouse, and who brings some.</summary>
	public override void UpdateSecond()
	{
		foreach (Spot spot in Place.SpotsOf(Storehouse.Spot))
		{
			int index = Chest.FindChest(spot.Tile.X, spot.Tile.Y - 2);
			if (index < 0)
				continue;
			Chest chest = Main.chest[index];
			long value = chest.item.Where(item => item is { IsAir: false }).Sum(item => Math.Max(1, (long)item.value) * item.stack);
			int user = Chest.UsingChest(index);
			if (user >= 0)
			{
				if (!open.ContainsKey(chest))
					open[chest] = (Main.player[user].name, value);
				continue;
			}
			if (!open.Remove(chest, out var before) || Main.player.FirstOrDefault(player => player.active && player.name == before.Player) is not Player who)
				continue;
			long more = value - before.Value;
			if (more != 0)
				Change(who, Math.Clamp((int)(more / Item.buyPrice(silver: 20)), -20, 10) + (more < 0 ? -2 : 0));
		}
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["who"], tag["much"]) = (all.Keys.ToList(), all.Values.ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		foreach ((string who, int much) in tag.GetList<string>("who").Zip(tag.GetList<int>("much")))
			all[who] = much;
	}
}
