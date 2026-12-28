using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit.Core;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ClassKit.Game;

public enum ChoiceResult
{
	Done,
	/// <summary>Chosen before, or not chosen when it should be removed.</summary>
	NothingToDo,
	Locked,
	NoRoom,
	InCombat,
}

public static class BuildExtensions
{
	/// <summary>The classes, talents, meters and bonds of this player.</summary>
	public static BuildPlayer Build(this Player player) => player.GetModPlayer<BuildPlayer>();
}

/// <summary>
/// What one player has chosen and what works at the moment. The computer of the player decides; the others only hear about
/// changes and work out the rest themselves. Experience, unlocked perks and how full a meter is stay on the player's own computer.
/// </summary>
public class BuildPlayer : ModPlayer
{
	private const int BondInterval = 10; // Updates between two searches for players nearby.

	// Saved. Names, so that it survives other mods being added or missing.
	private Choices classChoices, talentChoices, meterChoices;
	private Dictionary<string, int> experience;
	private HashSet<string> unlocked;

	// In effect, on all computers.
	private List<CharacterClass> classes;
	private List<Talent> talents;
	private List<Meter> meters;
	private List<(int Bond, float Strength)> bonds;
	private Gauge[] gauges; // By perk type; null for everything that is not a meter.
	private int[] bondTimes; // By bond number: how long this player still gives it.
	private float[] strengths; // By perk type.
	private List<(Perk Perk, float Strength)> active;
	private BondCollector collector;
	private int calmTime;
	private uint age;

	public IReadOnlyList<CharacterClass> Classes => classes;
	public IReadOnlyList<Talent> Talents => talents;
	public IReadOnlyList<Meter> Meters => meters;

	/// <summary>Everything that works at the moment, bonds included.</summary>
	public IReadOnlyList<(Perk Perk, float Strength)> Active => active;

	private bool IsOwner => Player.whoAmI == Main.myPlayer;
	private static ClassKitConfig Rules => ClassKitConfig.Rules;

	public override void Initialize()
	{
		(classChoices, talentChoices, meterChoices) = (new(), new(), new());
		(experience, unlocked) = (new(), new());
		(classes, talents, meters, bonds, active) = (new(), new(), new(), new(), new());
		gauges = Perks.All.Select(perk => perk is Meter ? new Gauge() : null).ToArray();
		strengths = new float[Perks.All.Count];
		bondTimes = new int[Perks.Bonds.Count];
		collector = new BondCollector(Perks.Bonds.Count);
		(calmTime, age) = (0, 0);
	}

	/// <summary>A perk is new or has a new version while the game runs.</summary>
	internal void Join(Perk perk, Perk former)
	{
		int first = gauges.Length;
		Array.Resize(ref gauges, Perks.All.Count);
		for (int i = first; i < gauges.Length; i++)
			gauges[i] = Perks.All[i] is Meter ? new Gauge() : null;
		Array.Resize(ref strengths, Perks.All.Count);
		Array.Resize(ref bondTimes, Perks.Bonds.Count);
		collector = new BondCollector(Perks.Bonds.Count);
		active.Clear(); // Collected again in every update.
		Exchange(classes);
		Exchange(talents);
		Exchange(meters);

		void Exchange<T>(List<T> list) where T : Perk
		{
			int place = former is T old ? list.IndexOf(old) : -1;
			if (place >= 0)
				list[place] = perk as T;
		}
	}

	// Asking.

	/// <summary>0 when it does not work for this player at the moment.</summary>
	public float Strength(Perk perk) => strengths[perk.Type];
	public float Strength<T>() where T : Perk => Strength(ModContent.GetInstance<T>());
	public bool Has<T>() where T : Perk => Strength<T>() > 0;
	public Gauge Gauge(Meter meter) => gauges[meter.Type];
	public bool IsUnlocked(Perk perk) => perk.StartsUnlocked || unlocked.Contains(perk.FullName);
	public int Experience(CharacterClass of) => experience.GetValueOrDefault(of.FullName);
	public int Level(CharacterClass of) => Levels.At(Experience(of), of.HighestLevel, of.ExperienceFor);

	// Changing. Only on the computer of the player.

	/// <summary>Nothing may be exchanged in the middle of a fight.</summary>
	public bool InCombat => Rules.CalmSeconds > 0 && (calmTime > 0 || Main.CurrentFrameFlags.AnyActiveBossNPC);

	public ChoiceResult Choose(Perk perk)
	{
		if (ListOf(perk) is not (Choices list, int capacity, Func<string, int?> cost) || list.Names.Contains(perk.FullName))
			return ChoiceResult.NothingToDo;
		if (!IsUnlocked(perk))
			return ChoiceResult.Locked;
		return Change(() => list.Add(perk.FullName, capacity, cost), ChoiceResult.NoRoom);
	}

	public ChoiceResult Remove(Perk perk)
		=> ListOf(perk) is (Choices list, _, _) ? Change(() => list.Remove(perk.FullName), ChoiceResult.NothingToDo) : ChoiceResult.NothingToDo;

	/// <summary>Makes a chosen class the first, which is the strongest.</summary>
	public ChoiceResult MoveToFront(Perk perk)
		=> ListOf(perk) is (Choices list, _, _) ? Change(() => list.MoveToFront(perk.FullName), ChoiceResult.NothingToDo) : ChoiceResult.NothingToDo;

	public void Unlock(Perk perk) => unlocked.Add(perk.FullName);

	/// <summary>Takes it away, also during a fight.</summary>
	public void Lock(Perk perk)
	{
		unlocked.Remove(perk.FullName);
		if (ListOf(perk) is (Choices list, _, _) && list.Remove(perk.FullName))
			Refresh();
	}

	/// <summary>Each class keeps its own experience, also while it is not chosen.</summary>
	public void AddExperience(CharacterClass to, int amount) => experience[to.FullName] = (int)Math.Clamp((long)Experience(to) + amount, 0, int.MaxValue);

	/// <summary>Releases a full meter.</summary>
	public bool Release(Meter meter)
	{
		if (!IsOwner || Player.dead || !meters.Contains(meter) || !Gauge(meter).TryRelease(meter.Duration(Player)))
			return false;
		meter.OnRelease(Player);
		Packets.SendRelease(Player, meter, isNew: true);
		return true;
	}

	/// <summary>Lets a bond with a <see cref="Bond.Duration"/> work for the players around. May be called often: it is only sent when half of the time is over.</summary>
	public void Trigger(Bond bond)
	{
		if (!IsOwner || Player.dead || bondTimes[bond.Number] > bond.Duration / 2)
			return;
		StartBond(bond);
		Packets.SendTrigger(Player, bond);
	}

	private ChoiceResult Change(Func<bool> change, ChoiceResult otherwise)
	{
		if (InCombat)
			return ChoiceResult.InCombat;
		if (!change())
			return otherwise;
		Refresh();
		return ChoiceResult.Done;
	}

	private (Choices, int, Func<string, int?>)? ListOf(Perk perk) => perk switch
	{
		CharacterClass => (classChoices, Rules.ClassStrengths.Count, CostOf<CharacterClass>),
		Talent => (talentChoices, Rules.TalentPoints, CostOf<Talent>),
		Meter => (meterChoices, Rules.Meters, CostOf<Meter>),
		_ => null, // Nobody chooses bonds.
	};

	private static int? CostOf<T>(string name) where T : Perk => Perks.Find<T>(name) is T perk ? CostOf(perk) : null;
	private static int CostOf(Perk perk) => perk is Talent talent ? Math.Max(0, talent.Cost) : 1;

	/// <summary>Works out what is in effect after a change of the choices or the rules, and tells the others if that is different.</summary>
	public void Refresh()
	{
		if (Apply(InEffect<CharacterClass>(classChoices, Rules.ClassStrengths.Count), InEffect<Talent>(talentChoices, Rules.TalentPoints), InEffect<Meter>(meterChoices, Rules.Meters))
			&& Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendChoices(Player);
	}

	private static List<T> InEffect<T>(Choices choices, int capacity) where T : Perk => choices.InEffect(capacity, CostOf<T>).ConvertAll(Perks.Find<T>);

	private bool Apply(List<CharacterClass> newClasses, List<Talent> newTalents, List<Meter> newMeters)
	{
		if (classes.SequenceEqual(newClasses) && talents.SequenceEqual(newTalents) && meters.SequenceEqual(newMeters))
			return false;
		foreach (Meter meter in meters.Except(newMeters))
			Gauge(meter).Clear(); // Nobody can fill one, exchange it and keep it for later.
		(classes, talents, meters) = (newClasses, newTalents, newMeters);
		return true;
	}

	// From other computers.

	internal void Receive(List<CharacterClass> newClasses, List<Talent> newTalents, List<Meter> newMeters)
		=> Apply(Fitting(newClasses, Rules.ClassStrengths.Count), Fitting(newTalents, Rules.TalentPoints), Fitting(newMeters, Rules.Meters));

	/// <summary>The rules also hold for a player who sends more than is allowed.</summary>
	private static List<T> Fitting<T>(List<T> perks, int capacity) where T : Perk
	{
		var result = new List<T>();
		foreach (T perk in perks)
		{
			if (perk == null || result.Contains(perk) || CostOf(perk) > capacity)
				continue;
			capacity -= CostOf(perk);
			result.Add(perk);
		}
		return result;
	}

	internal void ReceiveRelease(Meter meter, int remaining, bool isNew)
	{
		if (!meters.Contains(meter))
			return;
		Gauge(meter).Start(remaining);
		if (isNew)
			meter.OnRelease(Player);
	}

	internal void StartBond(Bond bond) => bondTimes[bond.Number] = bond.Duration;

	// Every update.

	public override void PreUpdate()
	{
		if (calmTime > 0)
			calmTime--;
		for (int i = 0; i < bondTimes.Length; i++)
			bondTimes[i] = Player.dead ? 0 : Math.Max(0, bondTimes[i] - 1);
		foreach (Meter meter in meters)
		{
			if (Player.dead)
				Gauge(meter).Clear();
			else if (Gauge(meter).Released)
				Gauge(meter).Tick();
			else if (IsOwner)
				meter.Charge(Player, Gauge(meter));
		}

		if ((age++ + Player.whoAmI) % BondInterval == 0) // Not all players in the same update.
			FindBonds();
		CollectActive();
	}

	private void FindBonds()
	{
		collector.Clear();
		foreach (Player giver in Main.ActivePlayers)
		{
			if (classes.Count > 0 && !giver.dead && (giver == Player ? Rules.BondsWithOneself : IsFriendNearby(giver)))
				OfferBonds(giver.Build(), giver == Player);
		}
		collector.TakeStrongest(Rules.BondsPerPlayer, bonds);
	}

	private bool IsFriendNearby(Player other)
	{
		bool enemies = Player.hostile && other.hostile && (Player.team == 0 || Player.team != other.team);
		float range = Rules.BondRange * 16f;
		return !enemies && Player.DistanceSQ(other.Center) <= range * range;
	}

	private void OfferBonds(BuildPlayer giver, bool isSelf)
	{
		for (int from = 0; from < giver.classes.Count; from++)
		{
			for (int to = 0; to < classes.Count; to++)
			{
				if (isSelf && from == to)
					continue;
				foreach (int bond in Perks.Table.Between(giver.classes[from].Number, classes[to].Number))
				{
					if (Perks.Bonds[bond].Duration == 0 || giver.bondTimes[bond] > 0)
						collector.Offer(bond, ClassStrength(from) * ClassStrength(to));
				}
			}
		}
	}

	private static float ClassStrength(int place) => place < Rules.ClassStrengths.Count ? Rules.ClassStrengths[place] : 0;

	private void CollectActive()
	{
		active.Clear();
		Array.Clear(strengths);
		if (Player.dead)
			return;
		for (int i = 0; i < classes.Count; i++)
			Activate(classes[i], ClassStrength(i));
		foreach (Talent talent in talents)
			Activate(talent, 1);
		foreach (Meter meter in meters)
			Activate(meter, Gauge(meter).Released ? 1 : 0);
		foreach ((int bond, float strength) in bonds)
			Activate(Perks.Bonds[bond], strength);
	}

	private void Activate(Perk perk, float strength)
	{
		if (strength <= 0)
			return;
		active.Add((perk, strength));
		strengths[perk.Type] = strength;
	}

	public override void PostUpdateMiscEffects()
	{
		foreach ((Perk perk, float strength) in active)
			perk.Update(Player, strength);
	}

	public override void ProcessTriggers(TriggersSet triggersSet)
	{
		for (int i = 0; i < Math.Min(meters.Count, ClassKit.MeterKeys.Length); i++)
		{
			if (ClassKit.MeterKeys[i].JustPressed)
				Release(meters[i]);
		}
	}

	// Events. The game calls most of these only on the computer of the player.

	/// <summary>Everything that works, and the meters that are filling.</summary>
	private IEnumerable<(Perk Perk, float Strength)> Listeners()
	{
		foreach (var pair in active)
			yield return pair;
		foreach (Meter meter in meters)
		{
			if (strengths[meter.Type] == 0)
				yield return (meter, 0);
		}
	}

	public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers) => ModifyHit(target, null, ref modifiers);
	public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers) => ModifyHit(target, proj, ref modifiers);

	private void ModifyHit(NPC target, Projectile projectile, ref NPC.HitModifiers modifiers)
	{
		foreach ((Perk perk, float strength) in active)
			perk.ModifyHit(Player, target, projectile, ref modifiers, strength);
	}

	public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone) => OnHit(target, null, hit, damageDone);
	public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone) => OnHit(target, proj, hit, damageDone);

	private void OnHit(NPC target, Projectile projectile, NPC.HitInfo hit, int damage)
	{
		foreach ((Perk perk, float strength) in Listeners())
			perk.OnHit(Player, target, projectile, hit, damage, strength);
	}

	public override void ModifyHurt(ref Player.HurtModifiers modifiers)
	{
		foreach ((Perk perk, float strength) in active)
			perk.ModifyHurt(Player, ref modifiers, strength);
	}

	public override void OnHurt(Player.HurtInfo info)
	{
		calmTime = Rules.CalmSeconds * 60;
		foreach ((Perk perk, float strength) in Listeners())
			perk.OnHurt(Player, info, strength);
	}

	public override void OnConsumeMana(Item item, int manaConsumed)
	{
		if (!IsOwner)
			return;
		foreach ((Perk perk, float strength) in Listeners())
			perk.OnManaSpent(Player, manaConsumed, strength);
	}

	// Saving and joining.

	public override void SaveData(TagCompound tag)
	{
		tag["classes"] = classChoices.Names.ToList();
		tag["talents"] = talentChoices.Names.ToList();
		tag["meters"] = meterChoices.Names.ToList();
		tag["unlocked"] = unlocked.ToList();
		tag["experienceOf"] = experience.Keys.ToList();
		tag["experience"] = experience.Values.ToList();
	}

	public override void LoadData(TagCompound tag)
	{
		classChoices.Replace(tag.GetList<string>("classes"));
		talentChoices.Replace(tag.GetList<string>("talents"));
		meterChoices.Replace(tag.GetList<string>("meters"));
		unlocked = tag.GetList<string>("unlocked").ToHashSet();
		experience = tag.GetList<string>("experienceOf").Zip(tag.GetList<int>("experience")).ToDictionary(pair => pair.First, pair => pair.Second);
	}

	public override void OnEnterWorld() => Refresh();

	public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Refresh();
		Packets.SendChoices(Player, toWho, fromWho);
		foreach (Meter meter in meters)
		{
			if (Gauge(meter).Released)
				Packets.SendRelease(Player, meter, isNew: false, toWho, fromWho);
		}
	}
}
