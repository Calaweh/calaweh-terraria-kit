using System.Collections.Generic;
using System.Linq;
using PlaceKit.Life;
using PlaceKit.Places;
using PlaceKit.Orders;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

[System.Flags]
public enum Trouble : byte { None, Hungry = 1, Tired = 2, NoMaterial = 4 }

/// <summary>Who somebody is. Stays with the place, also while nobody is near and there is no NPC.</summary>
public sealed class Persona
{
	public int Id { get; init; }

	/// <summary>A text, or a key in the language files.</summary>
	public string Name { get; init; } = "";

	/// <summary>Everything about the looks comes from this number and the job.</summary>
	public int Seed { get; init; }

	/// <summary>Which of the spots with the name "bed" is theirs, or -1.</summary>
	public int Bed { get; init; } = -1;

	/// <summary>Seconds until somebody who was knocked out comes back.</summary>
	public int Down { get; internal set; }

	/// <summary>Was knocked out and has not been seen since.</summary>
	internal bool Returns { get; set; }

	/// <summary>The item they fight with, or 0: the strongest in the bag that is made for it. Tools count only for whose job they are the weapon.</summary>
	public int Weapon => Atlas.IsAuthority ? Bag.Best(ForceOf)?.type ?? 0 : shownWeapon;

	/// <summary>What they carry. Only where the world is calculated.</summary>
	public Bag Bag { get; } = new();

	/// <summary>What they do now for their place or for a player, or null. Only where the world is calculated.</summary>
	public Order Order { get; internal set; }

	/// <summary>Works for a player. All computers know it.</summary>
	public bool IsHired => Atlas.IsAuthority ? Order is Commission : shownHired;

	/// <summary>Not at home because of what they do.</summary>
	public bool IsAway => Order is { IsFar: true };

	/// <summary>From 0 to 100. Only where the world is calculated.</summary>
	public float Food { get; set; } = 80;

	/// <inheritdoc cref="Food"/>
	public float Energy { get; set; } = 80;

	/// <summary>What troubles them now. All computers know it.</summary>
	public Trouble Trouble { get; internal set; }

	/// <summary>Seconds of work in their life. It makes them faster.</summary>
	public int Practice { get; internal set; }

	/// <summary>Seconds that they have lived here, also while nobody was near.</summary>
	public int Age { get; internal set; }

	/// <summary>What they have lived through: work for players, and dangers. It makes them stronger than time alone can.</summary>
	public int Experience { get; private set; }

	public void Learn(int points) => Experience += points;

	/// <summary>What they wear. Only where the world is calculated.</summary>
	public Outfit Outfit { get; } = new();

	private readonly Dictionary<string, int> added = new(); // To their stats, by name. Those of missing mods stay here.

	/// <summary>One of their numbers, such as <c>Get&lt;MaxLife&gt;()</c>. Only where the world is calculated.</summary>
	public int Get<T>() where T : Stat => Get(ModContent.GetInstance<T>());

	public int Get(Stat stat) => System.Math.Clamp(stat.Natural(this) + added.GetValueOrDefault(stat.FullName), stat.Least, stat.Most);

	/// <summary>Changes one of their numbers for good.</summary>
	public void Add<T>(int more) where T : Stat => added[ModContent.GetInstance<T>().FullName] = added.GetValueOrDefault(ModContent.GetInstance<T>().FullName) + more;

	/// <summary>Their own money in copper. Only where the world is calculated.</summary>
	public int Coins { get; internal set; }

	/// <summary>Taxes of today that nobody has collected yet.</summary>
	public int Owes { get; internal set; }

	internal int Worked; // Seconds that are not paid yet.
	internal float Made;
	internal int Product;
	internal uint HungryUntil;
	internal Place Home { get; set; }

	/// <summary>Items that everybody sees on them instead of the clothes of their job: head, body and legs, or 0. All computers know it.</summary>
	public int[] Armour => Atlas.IsAuthority ? new[] { Outfit[Outfit.Head]?.type ?? 0, Outfit[Outfit.Body]?.type ?? 0, Outfit[Outfit.Legs]?.type ?? 0 } : shownArmour;

	private readonly int[] shownArmour = new int[3];
	private readonly int shownWeapon;
	private readonly bool shownHired;

	private int OwnWeapon => Job.Weapons is { Length: > 0 } weapons ? weapons[(uint)Seed % weapons.Length] : 0;

	private int ForceOf(Item item)
	{
		if (item.damage <= 0 || item.type != OwnWeapon && (item.pick > 0 || item.axe > 0 || item.hammer > 0 || OwnWeapon == 0))
			return 0;
		bool isBow = item.useStyle == ItemUseStyleID.Shoot && item.useAmmo == AmmoID.Arrow, isSwung = item.useStyle == ItemUseStyleID.Swing && !item.noMelee && !item.noUseGraphic;
		return isBow || isSwung || item.type == OwnWeapon ? item.damage : 0;
	}

	/// <summary>What everybody has from the beginning.</summary>
	internal void TakeGear()
	{
		foreach (int item in Job.Gear.Prepend(Job.Pickaxe).Prepend(OwnWeapon).Distinct())
		{
			if (!Outfit.TryWear(new Item(item), out _))
				Bag.Add(item);
		}
		Learn(Job.Experience);
	}

	private readonly string job = "", temper = ""; // Names, so that they survive a missing mod.

	/// <summary>A plain resident when its mod is missing.</summary>
	public Job Job
	{
		get => PlaceContent.Find<Job>(job) ?? ModContent.GetInstance<Resting>();
		init => job = value.FullName;
	}

	public Temper Temper
	{
		get => PlaceContent.Find<Temper>(temper) ?? ModContent.GetInstance<Friendly>();
		init => temper = value.FullName;
	}

	public string DisplayName => Language.Exists(Name) ? Language.GetTextValue(Name) : Name;

	public Persona() { }

	internal Persona(TagCompound tag)
	{
		(Id, Name, Seed, Bed, Down) = (tag.GetInt("id"), tag.GetString("name"), tag.GetInt("seed"), tag.GetInt("bed") - 1, tag.GetInt("down"));
		(job, temper) = (tag.GetString("job"), tag.GetString("temper"));
		(shownWeapon, shownHired, Trouble) = (tag.GetInt("weapon"), tag.GetBool("hired"), (Trouble)tag.GetByte("trouble"));
		if (tag.GetIntArray("armour") is { Length: 3 } armour)
			shownArmour = armour;
		if (!Atlas.IsAuthority)
			return;
		if (!tag.ContainsKey("bag")) // From a time when nobody had a bag.
		{
			TakeGear();
			return;
		}
		Bag.Load(tag.GetList<TagCompound>("bag"));
		(Food, Energy, Practice) = (tag.GetFloat("food"), tag.GetFloat("energy"), tag.GetInt("practice"));
		(Coins, Owes, Worked) = (tag.GetInt("coins"), tag.GetInt("owes"), tag.GetInt("worked"));
		(Age, Experience) = (tag.GetInt("age"), tag.GetInt("experience"));
		Outfit.Load(tag.GetList<TagCompound>("wears"));
		foreach ((string stat, object more) in tag.GetCompound("stats"))
			added[stat] = more as int? ?? 0;
	}

	internal TagCompound Save()
	{
		TagCompound tag = Basics();
		(tag["bag"], tag["food"], tag["energy"], tag["practice"]) = (Bag.Save(), Food, Energy, Practice);
		if (Coins > 0 || Owes > 0 || Worked > 0)
			(tag["coins"], tag["owes"], tag["worked"]) = (Coins, Owes, Worked);
		(tag["age"], tag["experience"]) = (Age, Experience);
		if (Outfit.Save() is { Count: > 0 } wears)
			tag["wears"] = wears;
		if (added.Count > 0)
		{
			var stats = new TagCompound();
			foreach ((string stat, int more) in added)
				stats[stat] = more;
			tag["stats"] = stats;
		}
		return tag;
	}

	/// <summary>What players need to know.</summary>
	internal TagCompound Send()
	{
		TagCompound tag = Basics();
		if (Outfit[Outfit.Head] != null || Outfit[Outfit.Body] != null || Outfit[Outfit.Legs] != null)
			tag["armour"] = Armour;
		return tag;
	}

	private TagCompound Basics() => new() { ["weapon"] = Weapon, ["hired"] = IsHired, ["trouble"] = (byte)Trouble, ["id"] = Id, ["name"] = Name, ["seed"] = Seed, ["bed"] = Bed + 1, ["down"] = Down, ["job"] = job, ["temper"] = temper };
}
