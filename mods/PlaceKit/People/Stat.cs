using System;
using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PlaceKit.People;

/// <summary>
/// A number that everybody has, such as the largest life. One class for each; nothing has to be registered or saved.
/// What somebody has by nature is worked out from who they are, so residents of old worlds have new numbers at once. Only what was added later is saved.
/// </summary>
public abstract class Stat : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	public virtual int Least => 0;
	public virtual int Most => 100;

	/// <summary>Without what was added by <see cref="Persona.Add{T}"/>. Always the same for the same person, unless it grows with their age.</summary>
	public virtual int Natural(Persona who) => Least + (int)MathF.Round((Most - Least) * Chance(who));

	/// <summary>From 0 to 1, and always the same for this person and number. Most people are in the middle, few at the ends.</summary>
	protected float Chance(Persona who)
	{
		uint hash = 2166136261; // The game itself gives a text another number each time it starts.
		foreach (char letter in FullName)
			hash = (hash ^ letter) * 16777619;
		var random = new Random((int)(hash ^ (uint)who.Seed * 2654435761));
		return (random.NextSingle() + random.NextSingle()) / 2;
	}

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>A side of somebody's character, from 0 to 100. It changes what they like to do.</summary>
public abstract class Trait : Stat
{
	/// <summary>Called when somebody chooses what to do next. The habit with the highest wish wins: 24 is normal work, 50 sleep, 100 danger.</summary>
	/// <param name="value">Theirs, from 0 to 100.</param>
	public virtual float Change(Resident who, Habit habit, float wish, int value) => wish;

	/// <summary>The chance that somebody robs a rich player who stands near, for each minute. See <see cref="Life.Mischief"/>.</summary>
	public virtual float Robs(Persona who, int value) => 0;

	/// <summary>For the one who governs: the taxes in percent that they want, after looking at the treasury.</summary>
	public virtual int ChangeTax(int rate, int value) => rate;

	/// <summary>For the one who governs: what other places have to pay for goods.</summary>
	public virtual float ChangePrice(float price, int value) => price;

	/// <summary>For the one who governs: the chance to pick a quarrel with a neighbour, for each day. See <see cref="Sides.Wars"/>.</summary>
	public virtual float Quarrels(int value) => 0;
}

/// <summary>
/// The same numbers as those of players. Everybody grows with time up to a limit of their own; what they live through takes them further.
/// </summary>
public abstract class Strength : Stat
{
	private const float DaysToGrow = 60, Day = 1440;

	/// <summary>The highest that time alone can bring, for the luckiest.</summary>
	protected abstract int MostByTime { get; }

	/// <summary>How much <see cref="Persona.Experience"/> is needed for one more.</summary>
	protected abstract int ExperienceForOne { get; }

	/// <summary>The limit of this person for time alone.</summary>
	public int Limit(Persona who) => Least + (int)MathF.Round((MostByTime - Least) * Chance(who));

	public override int Natural(Persona who) => Least + (int)((Limit(who) - Least) * Math.Min(1, who.Age / (DaysToGrow * Day))) + who.Experience / ExperienceForOne;
}

/// <summary>Like that of players: from 100 to 500.</summary>
public class MaxLife : Strength
{
	public override int Least => 100;
	public override int Most => 500;
	protected override int MostByTime => 300;
	protected override int ExperienceForOne => 5;
}

/// <summary>Like that of players: from 20 to 200.</summary>
public class MaxMana : Strength
{
	public override int Least => 20;
	public override int Most => 200;
	protected override int MostByTime => 100;
	protected override int ExperienceForOne => 10;
}
