using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.People;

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

	/// <summary>The item they fight with, or 0.</summary>
	public int Weapon => Job.Weapons is { Length: > 0 } weapons ? weapons[(uint)Seed % weapons.Length] : 0;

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
	}

	internal TagCompound Save() => new() { ["id"] = Id, ["name"] = Name, ["seed"] = Seed, ["bed"] = Bed + 1, ["down"] = Down, ["job"] = job, ["temper"] = temper };
}
