using System.Collections.Generic;
using System.Linq;
using PlaceKit.Core;
using PlaceKit.Places;
using PlaceKit.Realms;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Sides;

/// <summary>
/// Names of everybody who can be a friend or an enemy: a player, a group such as the attackers of an event, or another place.
/// </summary>
public static class Side
{
	/// <summary>Monsters that belong to nobody.</summary>
	public const string Wild = "group/wild";

	public static string Of(Player player) => "player/" + player.name;
	public static string Of(Place place) => "place/" + place.Key;

	/// <param name="name">Any word, for example "goblins".</param>
	public static string Group(string name) => "group/" + name;

	/// <summary>Null for critters and everybody else who takes no side.</summary>
	public static string Of(NPC npc) => npc.GetGlobalNPC<Member>().Side ?? (npc.friendly || npc.townNPC || npc.CountsAsACritter ? null : Wild);

	public static Player Player(string side) => Main.player.FirstOrDefault(player => player.active && Of(player) == side);

	/// <summary>True when one of the two is a place, or belongs to one, that fights the other.</summary>
	public static bool AreEnemies(string one, string other)
		=> one != null && other != null && one != other && (Fights(one, other) || Fights(other, one)) && !RealmAtlas.AreTogether(PlaceOf(one), PlaceOf(other));

	private static bool Fights(string place, string other)
		=> PlaceOf(place) is Place found && found.Get<Relations>().IsEnemy(other);

	/// <summary>Null when the side is no place of this map.</summary>
	public static Place PlaceOf(string side) => side.StartsWith("place/", System.StringComparison.Ordinal) ? Atlas.Find(side["place/".Length..]) : null;
}

/// <summary>Whom a place fights. Everybody else is left in peace.</summary>
public class Relations : PlaceData
{
	private readonly Ledger ledger = new();

	/// <summary>Whether monsters that belong to nobody attack the people here. True unless somebody changes it.</summary>
	public bool FearsWild { get; private set; } = true;

	public IReadOnlyCollection<string> Enemies => ledger.Enemies;

	public bool IsEnemy(string side) => side == Side.Wild ? FearsWild : ledger.IsEnemy(side);

	/// <summary>Not at war anymore, but not forgiven yet.</summary>
	public bool HoldsGrudge(string side) => ledger.HoldsGrudge(side);

	// Only where the world is calculated.

	/// <param name="lasting">Does not end when the enemy goes away, only with <see cref="MakePeace"/>.</param>
	public void Declare(string side, bool lasting = false)
	{
		if (Atlas.IsAuthority && ledger.Declare(side, lasting))
			Sync();
	}

	/// <param name="forgive">Without a grudge.</param>
	public void MakePeace(string side, bool forgive)
	{
		if (Atlas.IsAuthority && ledger.MakePeace(side, forgive ? 0 : PlaceKitConfig.Rules.GrudgeSeconds) | (forgive && ledger.Forgive(side)))
			Sync();
	}

	public void SetFearsWild(bool value)
	{
		if (FearsWild == value || !Atlas.IsAuthority)
			return;
		FearsWild = value;
		Sync();
	}

	public override void UpdateSecond()
	{
		if (ledger.Tick(IsNear, PlaceKitConfig.Rules.PeaceAfter, PlaceKitConfig.Rules.GrudgeSeconds))
			Sync();
	}

	private bool IsNear(string side) => Side.Player(side) is Player player && !player.dead && War.IsNear(player, Place);

	public override void Save(TagCompound tag)
	{
		(List<string> sides, List<int> times) = ledger.SaveEnemies();
		(List<string> grudges, List<int> left) = ledger.SaveGrudges();
		if (sides.Count > 0)
			(tag["enemies"], tag["away"]) = (sides, times);
		if (grudges.Count > 0)
			(tag["grudges"], tag["left"]) = (grudges, left);
		if (!FearsWild)
			tag["friendOfWild"] = true;
	}

	public override void Load(TagCompound tag)
	{
		ledger.Load(tag.GetList<string>("enemies").Zip(tag.GetList<int>("away")), tag.GetList<string>("grudges").Zip(tag.GetList<int>("left")));
		FearsWild = !tag.GetBool("friendOfWild");
	}
}
