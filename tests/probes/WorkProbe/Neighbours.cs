using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

/// <summary>A reason of another mod.</summary>
public class SangTogether : Reason
{
	public override int Change => 9;
}

/// <summary>A mayor for certain tests.</summary>
public class Stubborn : Trait
{
	public static bool IsOn;
	public override float ChangePrice(float price, int value) => IsOn ? price * 2 : price;
	public override float Quarrels(int value) => IsOn ? 1 : 0;
}

/// <summary>Trade for money, what places think of each other, and war (docs/requirements/REALMS.md).</summary>
public partial class Checks
{
	private static readonly Vector2 nowhere = new(3000, 3000);

	private static Place Empty(string key, int left)
	{
		Place place = Build(key, left, 60);
		Supplies.IsOn = false;
		place.Get<Storehouse>().Nearest(place.Center);
		Supplies.IsOn = true;
		return place;
	}

	private static void SetDown(Place place, Persona who, int seconds)
	{
		place.Get<Board>().Leave(who);
		typeof(Persona).GetProperty("Down").SetValue(who, seconds);
	}

	private static void Give(Place place, int copper) => place.Get<Market>().Earn(copper);

	private static void Bridge(int from, int to)
	{
		for (int x = from; x < to; x++)
		{
			for (int y = Floor; y < Floor + 5; y++)
				WorldGen.PlaceTile(x, y, TileID.Dirt, true, true);
		}
	}

	/// <summary>Only what happens far from players, a day in a moment.</summary>
	private static void Days(float days, System.Func<bool> until = null)
	{
		Main.player[0].Center = nowhere;
		for (int i = 0; i < days * 1440 && until?.Invoke() != true; i++)
		{
			foreach (Place place in Atlas.All.ToList())
				Atlas.UpdateSecond(place);
		}
	}

	private void CheckPaidTrade()
	{
		Place seller = Empty("seller", Left), buyer = Empty("buyer", Left + 70);
		Bridge(Left + 55, Left + 75);
		Persona trader = Add<Cook>(seller), chief = Add<Cook>(buyer);
		Main.player[0].Center = nowhere;
		var (goods, needs) = (seller.Get<Storehouse>(), buyer.Get<Storehouse>());
		goods.Put(ItemID.Silk, 100);
		Say("I10", "something is sold to a place without money", seller.Get<Trade>().Send() == null);
		Give(buyer, 200_000);
		long all = seller.Get<Market>().Money + buyer.Get<Market>().Money;
		Caravan caravan = seller.Get<Trade>().Send();
		Say("I10", "nobody goes to a place that lacks something and has money", caravan is { Item: ItemID.Silk, Count: 30, Price: > 0 });
		if (caravan == null)
			return;
		int price = caravan.Price;
		Days(1, () => caravan.IsBack);
		Say("I10", $"the buyer does not pay {price}", needs.Count(ItemID.Silk) == 30 && buyer.Get<Market>().Money == 200_000 - price && caravan.Money == price && seller.Get<Market>().Money == 0);
		var saved = new TagCompound();
		caravan.Save(saved);
		var again = new Caravan();
		again.Load(saved);
		Say("I10", "money on the way is lost by saving", again.Money == price && again.Price == price && again.IsBack);
		Days(1, () => !caravan.IsRunning);
		Say("I10", "the money does not come home", seller.Get<Market>().Money == price && seller.Get<Market>().Money + buyer.Get<Market>().Money == all);
		Say("I12", "trade does not make friends", seller.Get<Bonds>().With(buyer) > 0 && buyer.Get<Bonds>().Why(seller).First() is Traded);

		// Robbed on the way.
		needs.Take(ItemID.Silk, 999);
		goods.Put(ItemID.Silk, 100);
		(int bond, int silk) = (seller.Get<Bonds>().With(buyer), goods.Count(ItemID.Silk));
		caravan = seller.Get<Trade>().Send();
		Main.player[0].Center = seller.SpotsOf("square").First().World;
		Live(60, () => Body(trader, seller) != null && caravan?.X > 0);
		Body(trader, seller)?.NPC.SimpleStrikeNPC(9999, 1);
		Say("I10", "a robbed caravan costs nothing", caravan is { Count: 0 } && goods.Count(ItemID.Silk) == silk - 30 && Main.item.Any(item => item.active && item.type == ItemID.Silk));
		Say("I12", "a lost caravan does not matter", seller.Get<Bonds>().With(buyer) < bond && seller.Get<Bonds>().Why(buyer).First() is LostCaravan);
		Live(6);
		Say("I10", "a robbed trader goes on with empty hands", !caravan.IsRunning && trader.Down > 0);
		foreach (Item item in Main.item)
			item.TurnToAir();
		SetDown(seller, trader, 0);
		Main.player[0].Center = nowhere;
		(silk, int coins) = (goods.Count(ItemID.Silk), buyer.Get<Market>().Money);
		caravan = seller.Get<Trade>().Send();
		foreach (Chest chest in needs.Chests)
		{
			foreach (Item item in chest.item.Where(item => item.IsAir))
				item.SetDefaults(ItemID.IronPickaxe);
		}
		Days(1, () => caravan?.IsRunning != true);
		Say("I10", "goods that find no room are paid or lost", buyer.Get<Market>().Money == coins && goods.Count(ItemID.Silk) == silk);
		needs.Take(ItemID.IronPickaxe, 999);

		// Prices.
		int usual = seller.Get<Trade>().PriceFor(buyer, ItemID.BowlofSoup, 30);
		Bonds.Change(seller, buyer, 100);
		int friendly = seller.Get<Trade>().PriceFor(buyer, ItemID.BowlofSoup, 30);
		Say("I13", $"friends do not pay less: {friendly} instead of {usual}", friendly < usual);
		needs.Take(ItemID.BowlofSoup, 999);
		buyer.Get<Trade>().LookForNeed();
		buyer.Get<Trade>().LookForNeed();
		Say("EC12", "whoever needs food does not pay more", seller.Get<Trade>().PriceFor(buyer, ItemID.BowlofSoup, 30) > friendly);
		Add<Chief>(seller);
		int before = seller.Get<Trade>().PriceFor(buyer, ItemID.Silk, 30);
		Stubborn.IsOn = true;
		Say("EC21", "the mayor has no say in prices", seller.Get<Trade>().PriceFor(buyer, ItemID.Silk, 30) == before * 2);
		Stubborn.IsOn = false;
	}

	private void CheckNeed()
	{
		Place rich = Empty("rich", Left), poor = Empty("poor", Left + 70);
		Bridge(Left + 55, Left + 75);
		Add<Cook>(rich);
		for (int i = 0; i < 3; i++)
			Add<Cook>(poor);
		var (goods, needs) = (rich.Get<Storehouse>(), poor.Get<Storehouse>());
		goods.Put(ItemID.BowlofSoup, 300);
		Main.player[0].Center = nowhere;
		Caravan caravan = rich.Get<Trade>().Send();
		Days(0.5f, () => caravan?.IsRunning != true);
		int owed = poor.Get<Bonds>().Owes(rich);
		Say("I12", "food is not given to be paid later", caravan != null && needs.Count(ItemID.BowlofSoup) > 0 && owed > 0 && owed == caravan.Price);
		needs.Take(ItemID.BowlofSoup, 999);
		Say("I12", "more food although the last one is not paid", rich.Get<Trade>().Send() == null);
		int bond = poor.Get<Bonds>().With(rich);
		poor.Get<Trade>().PayDebts();
		Say("I12", "a debt does not matter", poor.Get<Bonds>().With(rich) < bond && poor.Get<Bonds>().Why(rich).First() is InDebt);
		var saved = new TagCompound();
		poor.Get<Bonds>().Save(saved);
		var again = new Bonds();
		again.Load(saved);
		Say("I12", "reasons and debts are lost by saving", again.Owes(rich) == owed && again.With(rich) == poor.Get<Bonds>().With(rich) && again.Why(rich).First() is InDebt);
		int soups = goods.Take(ItemID.BowlofSoup, 999); // Otherwise some of it is sold to merchants in the meantime.
		int had = rich.Get<Market>().Money;
		Give(poor, owed);
		poor.Get<Trade>().PayDebts();
		Days(0.5f, () => poor.Get<Bonds>().Owes(rich) == 0);
		Say("I12", "a debt is never paid", poor.Get<Bonds>().Owes(rich) == 0 && rich.Get<Market>().Money == had + owed && poor.Get<Bonds>().Why(rich).First() is PaidBack);
		Days(0.5f);
		goods.Put(ItemID.BowlofSoup, soups);

		// First they pay more, then they ask, then they are angry, and at last there is a warning and war.
		Bonds.Change(poor, rich, -poor.Get<Bonds>().With(rich));
		needs.Take(ItemID.BowlofSoup, 999);
		poor.Get<Trade>().LookForNeed();
		poor.Get<Trade>().LookForNeed();
		Say("EC12", "angry at once", poor.Get<Bonds>().With(rich) == 0);
		poor.Get<Trade>().LookForNeed();
		Say("EC12", "nobody minds that food is short", poor.Get<Bonds>().With(rich) < 0 && poor.Get<Bonds>().Why(rich).First() is LeftInNeed);
		int days = 0;
		for (; days < 30 && poor.Get<Bonds>().With(rich) > Wars.WarAt; days++)
			poor.Get<Trade>().LookForNeed();
		Say("EC12", "a shortage never leads to war", days is > 5 and < 30);
		Say("I13", "whoever is hated can still buy", rich.Get<Trade>().Send() == null);

		Bonds.Change(poor, rich, 100);
		Bonds.Change<SangTogether>(poor, rich);
		Say("I16", "a new reason does not count", poor.Get<Bonds>().Why(rich).First() is SangTogether && rich.Get<Bonds>().Why(poor).First() is SangTogether);
		Say("I17", "nobody can tell about other places", poor.Get<Bonds>().Known.Single() == rich);
	}

	private void CheckWar()
	{
		Place one = Empty("one", Left), two = Empty("two", Left + 70), three = Empty("three", Left + 140);
		Bridge(Left + 55, Left + 145);
		for (int i = 0; i < 4; i++)
			Add<Sentry>(one);
		Persona guard = Add<Sentry>(two);
		Add<Sentry>(three);
		foreach (Place place in Atlas.All)
			place.Get<Storehouse>().Put(ItemID.BowlofSoup, 30);
		Give(two, 100_000);
		var (ours, theirs) = (one.Get<Wars>(), two.Get<Wars>());
		Main.player[0].Center = nowhere;

		Bonds.Change(one, two, -100);
		ours.NextDay();
		Say("I13", "war without a warning", !ours.IsAtWar && !theirs.IsAtWar);
		ours.NextDay();
		Say("I11", "no war although they hate each other", ours.IsWith(two) && theirs.IsWith(one) && Side.AreEnemies(Side.Of(one), Side.Of(two)));
		Say("I11", "others are drawn in", !three.Get<Wars>().IsAtWar && !Side.AreEnemies(Side.Of(one), Side.Of(three)));
		Say("I15", "a player who did nothing is an enemy", !War.IsAtWar(Main.player[0], one) && !War.IsAtWar(Main.player[0], two));
		Say("I11", "nobody marches, or nobody stays at home", one.Get<Board>().All.Count(order => order is Invade) == 3);
		var saved = new TagCompound();
		ours.Save(saved);
		var again = new Wars();
		again.Load(saved);
		Say("I11", "a war is lost by saving", again.IsWith(two));
		Days(0.4f, () => theirs.Battle != null);
		Say("I11", "the soldiers do not arrive", theirs.Battle?.From == one && two.State is Attacked);
		Days(0.5f, () => theirs.Battle == null);
		Note($"unseen battle: score {ours.ScoreAgainst(two)}, prize {one.Get<Market>().Money}, {one.Get<Population>().All.Count(who => who.Down > 0)} and {two.Get<Population>().All.Count(who => who.Down > 0)} knocked out");
		Say("I11", "nobody wins", ours.ScoreAgainst(two) != 0 && ours.ScoreAgainst(two) == -theirs.ScoreAgainst(one));
		Say("I11", "somebody died of it", one.Get<Population>().All.Count == 4 && two.Get<Population>().All.Count == 1);
		Say("I11", "money is lost or made", one.Get<Market>().Money + two.Get<Market>().Money + one.Get<Board>().All.OfType<Journey>().Sum(order => order.Money) == 100_000);

		ours.MakePeace(two);
		Say("I11", "peace does not end it", !ours.IsAtWar && !theirs.IsAtWar && !Side.AreEnemies(Side.Of(one), Side.Of(two)) && one.Get<Bonds>().With(two) > Wars.RefuseAt);
		Bonds.Change(one, two, -100);
		ours.NextDay();
		ours.NextDay();
		Say("I11", "war again at once after peace", !ours.IsAtWar && !ours.Declare(two));
	}

	private void CheckSeenWar()
	{
		Place one = Empty("red", Left), two = Empty("blue", Left + 70);
		Bridge(Left + 55, Left + 75);
		for (int i = 0; i < 4; i++)
			Add<Sentry>(one);
		Persona guard = Add<Sentry>(two);
		foreach (Place place in Atlas.All)
			place.Get<Storehouse>().Put(ItemID.BowlofSoup, 30);
		var (ours, theirs) = (one.Get<Wars>(), two.Get<Wars>());
		Main.player[0].Center = two.SpotsOf("square").First().World - new Vector2(0, 24);
		int health = Main.player[0].statLife;
		Live(2);
		Say("I11", "no war can be declared", ours.Declare(two) && ours.March(two) == 3);
		bool wasSeen = false;
		int time = Live(200, () => (wasSeen |= Main.npc.Any(npc => npc.active && npc.ModNPC is Resident body && body.Home == one && two.Area.Contains(npc.Center.ToTileCoordinates()))) && ours.ScoreAgainst(two) != 0);
		Note($"seen battle over after {time} s, score {ours.ScoreAgainst(two)}");
		Say("I11", "three soldiers do not beat one guard: " + About(one) + " / " + About(two), wasSeen && ours.ScoreAgainst(two) == 1 && guard.Down > 0);
		Say("I15", "a player who only watches is hurt", Main.player[0].statLife == health);
		Live(150, () => !one.Get<Board>().All.Any(order => order is Invade));
		Say("I11", "the soldiers do not go home", !one.Get<Board>().All.Any(order => order is Invade));

		Player player = Main.player[0];
		theirs.AddAlly(player);
		Say("I15", "whoever helps is no enemy of the others", War.IsAtWar(player, one) && !War.IsAtWar(player, two) && theirs.HasAlly(player));
		Say("I15", "a player cannot carry a message of peace", theirs.SendEnvoy(player) == one && ours.EnvoyFor(player) == two && theirs.EnvoyFor(player) == null);
		ours.MakePeace(two);
		Say("I15", "the others stay enemies after peace", !War.IsAtWar(player, one) && !theirs.HasAlly(player) && ours.EnvoyFor(player) == null);
	}

	private void CheckRealms()
	{
		Place capital = Empty("capital", Left), member = Empty("member", Left + 70), enemy = Empty("enemy", Left + 140);
		Bridge(Left + 55, Left + 145);
		Add<Sentry>(capital);
		Add<Cook>(member);
		Add<Sentry>(enemy);
		foreach (Place place in Atlas.All)
			place.Get<Storehouse>().Put(ItemID.BowlofSoup, 30);
		Realm realm = RealmAtlas.Found("test/realm", "Realm", Color.Red, capital);
		RealmAtlas.Join(realm, member);
		Main.player[0].Center = nowhere;
		Bonds.Change(capital, member, -100);
		Say("I14", "members of one realm go to war", !capital.Get<Wars>().Declare(member));
		Give(member, 100_000);
		member.Get<Trade>().PayTribute();
		Days(0.4f, () => capital.Get<Market>().Money > 0);
		Say("I14", "no tribute", capital.Get<Market>().Money is > 0 and < 10_000 && capital.Get<Market>().Money + member.Get<Market>().Money == 100_000);
		Say("I14", "a war is not shared", enemy.Get<Wars>().Declare(capital) && member.Get<Wars>().IsWith(enemy) && enemy.Get<Wars>().IsWith(member));
		Atlas.SetState<Attacked>(member);
		Days(0.02f);
		Say("I14", "the capital does not protect a member", capital.Get<Board>().All.Any(order => order is Aid aid && aid.To == "member"));
		Atlas.SetState<Calm>(member);
		enemy.Get<Wars>().MakePeace(capital);
		Say("I14", "peace is not shared", Atlas.All.All(place => !place.Get<Wars>().IsAtWar));

		RealmAtlas.Leave(member);
		RealmAtlas.Leave(capital);
		Add<Chief>(enemy);
		Bonds.Change(enemy, member, -enemy.Get<Bonds>().With(member) - 40);
		Bonds.Change(enemy, capital, 60 - enemy.Get<Bonds>().With(capital));
		int bond = enemy.Get<Bonds>().With(member);
		Stubborn.IsOn = true;
		enemy.Get<Wars>().NextDay();
		Stubborn.IsOn = false;
		Say("EC21", "the mayor picks no quarrel", enemy.Get<Bonds>().With(member) < bond && enemy.Get<Bonds>().Why(member).First() is BorderQuarrel);
		foreach (Persona who in capital.Get<Population>().All.Concat(member.Get<Population>().All).ToList())
			SetDown(capital.Get<Population>().All.Contains(who) ? capital : member, who, 5000);
		Atlas.SetState<Attacked>(enemy);
		Days(0.5f);
		Say("I12", "nobody minds that no help comes", enemy.Get<Bonds>().Why(capital).First() is SentNoHelp);
		Persona sentry = capital.Get<Population>().All[0];
		SetDown(capital, sentry, 0);
		bond = enemy.Get<Bonds>().With(capital);
		Atlas.SetState<Attacked>(enemy);
		Days(0.45f, () => enemy.Get<Bonds>().Why(capital).First() is SentHelp);
		Say("I12", "help is not remembered", enemy.Get<Bonds>().With(capital) > bond);
	}
}
