using System;
using System.Collections.Generic;
using PlaceKit.Law;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria.ID;
using Terraria.Localization;

namespace PlaceKit.People;

/// <summary>What somebody does during the day, and what they wear for it.</summary>
public abstract class Job : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>What they say about it.</summary>
	public virtual LocalizedText About => Text(nameof(About), () => "...");

	/// <summary>The kind of spot where they work. They spread over all of them.</summary>
	public virtual string Spot => "work";

	public virtual float Begins => 8;
	public virtual float Ends => 17;

	/// <summary>Goes to meet the enemy. All others hide, and only fight back when somebody comes close.</summary>
	public virtual bool Fights => false;

	/// <summary>Items to fight with, one for each person: anything that is swung, or a bow. They hit as hard and as often as for a player, with a short rest. Empty for people who never fight.</summary>
	public virtual int[] Weapons => new int[] { ItemID.CopperBroadsword };

	/// <summary>Items that they may wear on the head, one for each person. Empty for only their hair.</summary>
	public virtual int[] Hats => Array.Empty<int>();

	/// <summary>Items to wear instead of their own clothes, or 0.</summary>
	public virtual int Top => 0;
	public virtual int Bottom => 0;

	/// <summary>The item in their hand while they work, or 0.</summary>
	public virtual int Tool => 0;

	/// <summary>Uses the tool at work again and again, like a player. Turn it off for what is only held, such as a book.</summary>
	public virtual bool Swings => true;

	/// <summary>More items they have from the beginning. Everybody has a weapon and a pickaxe. Armour is put on.</summary>
	public virtual int[] Gear => Array.Empty<int>();

	public virtual int Pickaxe => ItemID.CopperPickaxe;

	/// <summary>The first who build and repair.</summary>
	public virtual bool Builds => false;

	/// <summary>The first who plant trees and tend the herbs.</summary>
	public virtual bool Gardens => false;

	/// <summary>Fells the trees of the place, and plants more when there are few.</summary>
	public virtual bool Fells => false;

	/// <summary>Ores that they grow in the rock near their spot, see <see cref="Lodes"/>. Empty for all who are no miners.</summary>
	public virtual int[] Ores => Array.Empty<int>();

	/// <summary>Leads the place from its hall. With somebody like that the place has money: wages, prices and taxes, see <see cref="Economy"/>.</summary>
	public virtual bool Governs => false;

	/// <summary>Goes to everybody for the taxes.</summary>
	public virtual bool Collects => false;

	/// <summary>Keeps order. There are only as many as the <see cref="Rank"/> of the place says, and nobody can hire them. See <see cref="Officials"/>.</summary>
	public virtual bool IsOfficial => false;

	public virtual bool CanBeHired => !IsOfficial;

	/// <summary>An ordinary guard: goes along with the officials, and fights any monster that comes near.</summary>
	public virtual bool IsGuard => false;

	/// <summary>For officials: the higher one goes first when somebody has to be punished, and is appointed later.</summary>
	public virtual int Seniority => 0;

	/// <summary>For officials: whether such a place has them.</summary>
	public virtual bool ServesAt(Place place) => true;

	/// <summary>For officials: what they may do to players who have misbehaved.</summary>
	public virtual IEnumerable<Punishment> Punishments => Array.Empty<Punishment>();

	/// <summary>What they have lived through before they came, see <see cref="Persona.Experience"/>. 5 are one more life.</summary>
	public virtual int Experience => 0;

	/// <summary>What they make while they work, one after the other.</summary>
	public virtual Product[] Products => Array.Empty<Product>();

	public override void SetStaticDefaults() => (_, _) = (DisplayName, About); // Puts the texts into the language files.
}

/// <summary>Has no work.</summary>
public class Resting : Job
{
	public override float Begins => 24;
	public override float Ends => 24;
}

/// <summary>How somebody is. Remarks can ask for it.</summary>
public abstract class Temper : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Defends the place, whatever their job.</summary>
	public virtual bool IsBrave => false;

	/// <summary>Hides even when an enemy is close, unless it is their job to fight.</summary>
	public virtual bool IsTimid => false;

	/// <summary>How often they talk to others. 1 is normal.</summary>
	public virtual float Talks => 1;

	public override void SetStaticDefaults() => _ = DisplayName;
}

public class Friendly : Temper
{
	public override float Talks => 1.5f;
}

public class Shy : Temper
{
	public override float Talks => 0.4f;
	public override bool IsTimid => true;
}

public class Brave : Temper
{
	public override bool IsBrave => true;
}
