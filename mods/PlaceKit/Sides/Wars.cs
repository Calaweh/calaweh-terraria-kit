using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Hearts;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Sides;

/// <summary>
/// Wars between places. They begin only when two dislike each other very much, a day after a warning, and end with peace after some battles or some days.
/// Whole realms fight together. Buildings stay as they are and nobody dies of it, unless the rules say so. A place whose <see cref="Heart"/> is destroyed is lost. Only where the world is calculated.
/// </summary>
public class Wars : PlaceData
{
	public override bool NeedsGround => true;

	public const int WarAt = -60, RefuseAt = -30; // Bond: from here on they fight, or do not sell anything.
	private const int Day = 1440, Truce = 5 * Day, LongestWar = 6, Decided = 2; // Seconds; days; battles more than the other.
	private const int AfterPeace = -25; // Bond.
	private const int MostSoldiers = 4, Longest = 900; // Seconds on the way.

	private sealed class Conflict
	{
		public int Days, Score;
		public bool Leads; // Sends the soldiers and counts the days.
	}

	private readonly Dictionary<string, Conflict> all = new(); // By the key of the enemy.
	private readonly Dictionary<string, int> truces = new(); // Seconds left.
	private readonly HashSet<string> warned = new(); // Places.
	private readonly HashSet<string> allies = new(); // Players who fight for this place.
	private readonly HashSet<string> envoys = new(); // Players who bring peace: "enemy|player".
	private int sinceBattle = 100 * Day;
	private int time = Main.rand?.Next(Day) ?? 0;

	/// <summary>The fight that goes on here now, or null.</summary>
	public Battle Battle { get; private set; }

	public IEnumerable<Place> Enemies => all.Keys.Select(Atlas.Find).Where(place => place != null);
	public bool IsAtWar => all.Count > 0;
	public bool IsWith(Place other) => all.ContainsKey(other.Key);

	/// <summary>Battles won minus battles lost.</summary>
	public int ScoreAgainst(Place other) => all.TryGetValue(other.Key, out Conflict conflict) ? conflict.Score : 0;

	public bool HasAlly(Player player) => allies.Contains(player.name);

	/// <summary>Players who are on nobody's side are left in peace by both.</summary>
	private static void Enlist(string player, Place enemy, bool fights)
	{
		if (fights)
			enemy.Get<Relations>().Declare("player/" + player, lasting: true);
		else
			enemy.Get<Relations>().MakePeace("player/" + player, forgive: true);
	}

	/// <summary>The place with which this player wants to make peace, or null.</summary>
	public Place EnvoyFor(Player player) => all.Keys.Where(enemy => envoys.Contains(enemy + "|" + player.name)).Select(Atlas.Find).FirstOrDefault(place => place != null);

	public void AddAlly(Player player)
	{
		if (!allies.Add(player.name))
			return;
		foreach (Place enemy in Enemies)
			Enlist(player.name, enemy, true);
		Sync();
	}

	/// <summary>A player carries the wish for peace from here to an enemy.</summary>
	/// <returns>To whom, or null without a war.</returns>
	public Place SendEnvoy(Player player)
	{
		if (Enemies.FirstOrDefault() is not Place enemy)
			return null;
		var theirs = enemy.Get<Wars>();
		theirs.envoys.Add(Place.Key + "|" + player.name);
		theirs.Sync();
		return enemy;
	}

	// The days.

	public override void UpdateSecond()
	{
		sinceBattle++;
		if (Battle != null && Battle.Update())
			(Battle, sinceBattle) = (null, 0);
		if (truces.Count > 0)
		{
			foreach (string key in truces.Keys.ToList())
			{
				if (--truces[key] <= 0)
					truces.Remove(key);
			}
		}
		if (++time < Day)
			return;
		time = 0;
		if (Place.Get<Population>().All.Count == 0 && !IsAtWar)
			return;
		NextDay();
	}

	/// <summary>Runs by itself once a day.</summary>
	public void NextDay()
	{
		foreach ((string key, Conflict conflict) in all.ToList())
		{
			conflict.Days++;
			if (Atlas.Find(key) is not Place enemy || conflict.Days >= (conflict.Leads ? LongestWar : LongestWar + 1) || conflict.Leads && IsDecided(enemy, conflict.Score))
				MakePeace(Atlas.Find(key), key); // Those who only help end it themselves when their leader is gone.
			else if (conflict.Leads)
				March(enemy);
		}
		Place[] near = Trade.Neighbours(Place).ToArray();
		if (Place.Get<Population>().All.FirstOrDefault(who => who.Job.Governs) is Persona governor)
			Quarrel(governor, near);
		foreach (Place other in near)
		{
			if (all.Count > 0 && other.Get<Wars>().all.Keys.Any(all.ContainsKey))
				Bonds.Change<CommonEnemy>(Place, other);
			Threaten(other);
		}
	}

	/// <summary>Whoever can still take the heart of the enemy goes on.</summary>
	private static bool IsDecided(Place enemy, int score) => score <= -Decided || score >= Decided && !(PlaceKitConfig.Rules.PlacesCanFall && enemy.Get<Heart>().IsStanding);

	private void Quarrel(Persona governor, Place[] near)
	{
		float chance = PlaceContent.All<Stat>().OfType<Trait>().Sum(trait => trait.Quarrels(governor.Get(trait)));
		if (chance > 0 && Main.rand.NextFloat() < chance && near.Where(other => !RealmAtlas.AreTogether(Place, other)).MinBy(other => Place.Get<Bonds>().With(other)) is Place other)
			Bonds.Change<BorderQuarrel>(Place, other);
	}

	/// <summary>First a warning, and a day later war, when nothing has become better.</summary>
	private void Threaten(Place other)
	{
		if (Place.Get<Bonds>().With(other) > WarAt)
		{
			warned.Remove(other.Key);
			return;
		}
		if (!CanFight(other))
			return;
		if (warned.Add(other.Key))
		{
			Packets.Tell(Place, "Mods.PlaceKit.Wars.Warns", other.Name);
			Packets.Tell(other, "Mods.PlaceKit.Wars.Warned", Place.Name);
		}
		else if (Declare(other))
			March(other);
	}

	private bool CanFight(Place other) => PlaceKitConfig.Rules.PlacesMayFight && other != Place && !IsWith(other) && !truces.ContainsKey(other.Key) && !RealmAtlas.AreTogether(Place, other) && SoldiersOf(Place).Any();

	/// <summary>Begins a war at once, together with everybody under the same flags.</summary>
	/// <returns>False when they cannot fight each other now.</returns>
	public bool Declare(Place other)
	{
		if (!Atlas.IsAuthority || !CanFight(other))
			return false;
		warned.Remove(other.Key);
		foreach (Place one in Together(Place))
		{
			foreach (Place enemy in Together(other))
			{
				(one.Get<Wars>().all[enemy.Key], enemy.Get<Wars>().all[one.Key]) = (new Conflict { Leads = one == Place && enemy == other }, new Conflict());
				one.Get<Relations>().Declare(Side.Of(enemy), lasting: true);
				enemy.Get<Relations>().Declare(Side.Of(one), lasting: true);
			}
		}
		foreach (Place one in Together(Place).Concat(Together(other)))
			one.Get<Wars>().Sync();
		Packets.Tell(Place, "Mods.PlaceKit.Wars.Begins", other.Name);
		Packets.Tell(other, "Mods.PlaceKit.Wars.Begins", Place.Name);
		return true;
	}

	/// <summary>The place, and the others of its realm on this map.</summary>
	private static Place[] Together(Place place) => RealmAtlas.Of(place)?.Places.ToArray() ?? new[] { place };

	public void MakePeace(Place other) => MakePeace(other, other.Key);

	private void MakePeace(Place other, string key)
	{
		if (!Atlas.IsAuthority || !all.ContainsKey(key))
			return;
		if (other == null) // It is gone.
		{
			all.Remove(key);
			envoys.RemoveWhere(envoy => envoy.StartsWith(key + "|", StringComparison.Ordinal));
			if (all.Count == 0)
				allies.Clear();
			if (Battle?.From.Key == key)
				Battle.Stop();
			Place.Get<Relations>().MakePeace("place/" + key, forgive: true);
			Sync();
			return;
		}
		foreach (Place one in Together(Place))
		{
			foreach (Place enemy in Together(other))
			{
				one.Get<Wars>().Forget(enemy);
				enemy.Get<Wars>().Forget(one);
			}
		}
		Bonds.Set(Place, other, Math.Max(AfterPeace, Place.Get<Bonds>().With(other)));
		Bonds.Change<MadePeace>(Place, other);
		foreach (Place one in Together(Place).Concat(Together(other)))
			one.Get<Wars>().Sync();
		Packets.Tell(Place, "Mods.PlaceKit.Wars.Ends", other.Name);
		Packets.Tell(other, "Mods.PlaceKit.Wars.Ends", Place.Name);
	}

	/// <summary>The enemy is no place anymore.</summary>
	internal void EndWithNobody(string key) => MakePeace(null, key);

	private void Forget(Place enemy)
	{
		all.Remove(enemy.Key);
		truces[enemy.Key] = Truce;
		envoys.RemoveWhere(envoy => envoy.StartsWith(enemy.Key + "|", StringComparison.Ordinal));
		foreach (string ally in allies)
			Enlist(ally, enemy, false);
		if (all.Count == 0)
			allies.Clear();
		Place.Get<Relations>().MakePeace(Side.Of(enemy), forgive: true);
		if (Battle?.From == enemy)
			Battle.Stop();
	}

	// Fighting.

	private static IEnumerable<Persona> SoldiersOf(Place place) => place.Get<Population>().All.Where(who => who.Job.Fights && who.Down == 0 && !who.IsAway);

	/// <summary>Sends soldiers to an enemy. One stays at home, when there are more.</summary>
	/// <returns>How many go.</returns>
	public int March(Place enemy)
	{
		Persona[] able = SoldiersOf(Place).ToArray();
		int count = Math.Min(MostSoldiers, Math.Max(1, able.Length - 1));
		if (able.Length == 0 || !Place.State.IsNormal)
			return 0;
		var board = Place.Get<Board>();
		foreach (Persona soldier in able.Take(count))
		{
			board.Leave(soldier);
			board.Post(new Invade { For = soldier.Id, To = enemy.Key });
		}
		Packets.Tell(Place, "Mods.PlaceKit.Wars.March", enemy.Name);
		return Math.Min(count, able.Length);
	}

	/// <summary>A soldier has come here.</summary>
	/// <returns>True when the fight is over for them.</returns>
	internal bool Meet(Place from, Persona soldier)
	{
		if (!IsWith(from) || Battle == null && soldier.Order.Age > sinceBattle) // Too late for the last one.
			return true;
		if (Battle == null)
		{
			if (Place.Get<Events.Happening>().Event != null || soldier.Order.Age > Longest) // They wait until a festival or an attack is over, but not for ever.
				return soldier.Order.Age > Longest;
			Battle = new Battle(Place, from);
			Packets.Tell(Place, "Mods.PlaceKit.Wars.Comes", from.Name);
		}
		if (Battle.From != from)
			return soldier.Order.Age > Longest; // Another enemy is here. They wait.
		return !Battle.Join(soldier);
	}

	internal void Count(Place enemy, int score)
	{
		if (all.TryGetValue(enemy.Key, out Conflict conflict))
			conflict.Score += score;
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["enemies"], tag["days"], tag["score"], tag["leads"]) = (all.Keys.ToList(), all.Values.Select(one => one.Days).ToList(), all.Values.Select(one => one.Score).ToList(), all.Values.Select(one => one.Leads).ToList());
		if (truces.Count > 0)
			(tag["truces"], tag["left"]) = (truces.Keys.ToList(), truces.Values.ToList());
		if (warned.Count > 0)
			tag["warned"] = warned.ToList();
		if (allies.Count > 0)
			tag["allies"] = allies.ToList();
		if (envoys.Count > 0)
			tag["envoys"] = envoys.ToList();
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		truces.Clear();
		(IList<string> enemies, IList<int> days, IList<int> score, IList<bool> leads) = (tag.GetList<string>("enemies"), tag.GetList<int>("days"), tag.GetList<int>("score"), tag.GetList<bool>("leads"));
		for (int i = 0; i < enemies.Count; i++)
			all[enemies[i]] = new Conflict { Days = days[i], Score = score[i], Leads = leads[i] };
		foreach ((string place, int left) in tag.GetList<string>("truces").Zip(tag.GetList<int>("left")))
			truces[place] = left;
		foreach ((HashSet<string> set, string key) in new[] { (warned, "warned"), (allies, "allies"), (envoys, "envoys") })
		{
			set.Clear();
			set.UnionWith(tag.GetList<string>(key));
		}
	}
}

/// <summary>
/// Soldiers of one place in another one. While players are near, they really fight; otherwise it is worked out from their weapons and their life.
/// It is over when one side cannot stand anymore, or after some minutes.
/// </summary>
public sealed class Battle(Place place, Place from)
{
	private const int Longest = 240, Patience = 8, Siege = 40, Blows = 12; // Seconds; seconds without defenders; the same while they strike the heart; seconds between two who fall unseen.
	private const float Prize = 0.15f;
	private const int MostPrize = 50_000, MostFood = 30; // Copper; pieces.

	private readonly List<Persona> soldiers = new();
	private int time, without;
	private bool isOver;

	public Place From => from;

	private bool IsHere(Persona who) => who.Down == 0 && who.Order is Invade { IsBack: false } order && order.To == place.Key && from.Get<Population>().ById(who.Id) == who;

	private IEnumerable<Persona> Defenders => place.Get<Population>().All.Where(who => who.Down == 0 && !who.IsAway && (who.Job.Fights || who.Temper.IsBrave));

	/// <returns>False when it is over.</returns>
	internal bool Join(Persona soldier)
	{
		if (isOver)
			return false;
		if (!soldiers.Contains(soldier))
			soldiers.Add(soldier);
		return true;
	}

	internal void Stop() => End(null);

	/// <summary>The heart of the place is destroyed, by whomever.</summary>
	internal void WinByHeart() => End(true);

	/// <returns>True when everybody has gone home and it can be forgotten.</returns>
	internal bool Update()
	{
		foreach (Persona gone in soldiers.Where(who => !IsHere(who)).ToList())
		{
			soldiers.Remove(gone);
			if (from.Get<Board>().All.FirstOrDefault(order => order is Invade && order.For == gone.Id) is Order order && gone.Order != order)
				from.Get<Board>().End(order, false); // Whoever fell does not come back to this fight.
		}
		if (isOver)
			return soldiers.Count == 0;
		time++;
		if (soldiers.Count == 0)
		{
			End(false);
			return true;
		}
		if (!place.State.IsDangerous)
			Atlas.SetState<Attacked>(place);
		if (!place.Get<Population>().IsShown && time % Blows == 0)
			Strike();
		without = Defenders.Any() ? 0 : without + 1;
		var heart = place.Get<Heart>();
		bool isStruck = heart.Body != null; // Somebody is near and can see it.
		if (without >= (isStruck ? Siege : Patience))
		{
			if (!isStruck && heart.IsStanding && !heart.HurtUnseen())
				heart.Fall(); // Ends this too.
			else
				End(true);
		}
		else if (time >= Longest)
			End(null);
		return false;
	}

	/// <summary>Nobody looks: one of them falls, more likely on the weaker side.</summary>
	private void Strike()
	{
		static float Power(Persona who) => (1 + who.Job.Weapons.Select(weapon => Terraria.ID.ContentSamples.ItemsByType[weapon].damage).DefaultIfEmpty().Max()) * (who.Get<MaxLife>() / 100f) * (1 + who.Outfit.Defense / 20f);
		Persona[] defenders = Defenders.ToArray();
		if (defenders.Length == 0)
			return;
		(float ours, float theirs) = (defenders.Sum(Power), soldiers.Sum(Power));
		bool soldierFalls = Main.rand.NextFloat() < ours / (ours + theirs);
		Persona fallen = Main.rand.Next(soldierFalls ? soldiers.ToArray() : defenders);
		(soldierFalls ? from : place).Get<Population>().KnockOut(fallen);
	}

	/// <param name="hasWon">Whether the soldiers have won, or null for nobody.</param>
	private void End(bool? hasWon)
	{
		if (isOver)
			return;
		isOver = true;
		if (hasWon is bool won)
		{
			from.Get<Wars>().Count(place, won ? 1 : -1);
			place.Get<Wars>().Count(from, won ? -1 : 1);
			if (won && soldiers.Count > 0)
				TakePrize((Invade)soldiers[0].Order);
			Packets.Tell(from, "Mods.PlaceKit.Wars." + (won ? "Won" : "Lost"), place.Name);
			Packets.Tell(place, "Mods.PlaceKit.Wars." + (won ? "Lost" : "Won"), from.Name);
			foreach (Persona who in place.Get<Population>().All)
				who.Learn(who.Down > 0 ? 5 : 10);
		}
		if (place.State is Attacked)
			Atlas.SetState(place, hasWon == true ? Terraria.ModLoader.ModContent.GetInstance<Rebuilding>() : Terraria.ModLoader.ModContent.GetInstance<Calm>());
	}

	private void TakePrize(Invade carrier)
	{
		var market = place.Get<Market>();
		int copper = Math.Min(MostPrize, (int)(market.Money * Prize));
		if (copper > 0 && market.Pay(copper))
			carrier.Money += copper;
		if (from.Get<Trade>().DaysInNeed == 0)
			return;
		int food = place.Get<Storehouse>().Stock().Where(pair => Living.IsFood(new Item(pair.Key))).OrderByDescending(pair => pair.Value).Select(pair => pair.Key).FirstOrDefault();
		if (food > 0)
			(carrier.Item, carrier.Count) = (food, place.Get<Storehouse>().Take(food, MostFood));
	}
}

/// <summary>A soldier walks to an enemy place and fights there against those who defend it.</summary>
public class Invade : Journey
{
	protected override float Speed => 2f * 60 / 16;
	public override string Attacks => IsBack ? null : To;

	protected override bool Arrive(Persona who, Resident body) => Goal.Get<Wars>().Meet(Place, who);
}

/// <summary>A player says that they fight for this place. Its enemies are theirs until there is peace.</summary>
public class JoinWar : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Peace;
	public override float Order => 91;
	public override LocalizedText Question => Text(nameof(Question), () => "?");
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Place.Get<Wars>() is { IsAtWar: true } wars && !wars.HasAlly(talk.Player);

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		talk.Place.Get<Wars>().AddAlly(talk.Player);
		works = true;
		return NetworkText.FromKey("Mods.PlaceKit.Wars.Joined");
	}
}

/// <summary>A player takes the wish for peace to the other side.</summary>
public class AskForPeace : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Peace;
	public override float Order => 92;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Place.Get<Wars>().IsAtWar;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		Place enemy = talk.Place.Get<Wars>().SendEnvoy(talk.Player);
		works = enemy != null;
		return works ? NetworkText.FromKey("Mods.PlaceKit.Wars.Envoy", Bonds.NameOf(enemy)) : NetworkText.FromLiteral("...");
	}
}

/// <summary>A player brings the wish for peace from an enemy, and the war is over.</summary>
public class BringPeace : ServerTopic
{
	public override TopicGroup Group => TopicGroup.Peace;
	public override float Order => 93;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Place.Get<Wars>().EnvoyFor(talk.Player) != null;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		Place enemy = talk.Place.Get<Wars>().EnvoyFor(talk.Player);
		works = enemy != null;
		if (!works)
			return NetworkText.FromLiteral("...");
		talk.Place.Get<Wars>().MakePeace(enemy);
		talk.Place.Get<Favour>().Do<Law.BroughtPeace>(talk.Player);
		enemy.Get<Favour>().Do<Law.BroughtPeace>(talk.Player);
		return NetworkText.FromKey("Mods.PlaceKit.Wars.Accepted", Bonds.NameOf(enemy));
	}
}

/// <summary>Said while the place is at war with another one.</summary>
public class PlaceAtWar : Remark
{
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Place.Get<Wars>().IsAtWar && !talk.IsAtWar && !talk.IsAngry ? 12 : 0;
}

/// <summary>Said about other places by those who have good friends there.</summary>
public class PlaceHasFriends : Remark
{
	public override string Topic => nameof(AskPlace);
	public override int Lines => 2;
	public override float Weight(Talk talk) => talk.Place.Get<Bonds>().All.Any() ? 1 : 0;
}
