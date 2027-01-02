using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.Hearts;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.Localization;

namespace PlaceKit.Roles;

/// <summary>
/// Something that somebody is responsible for besides their <see cref="Job"/>, such as the bell or the gate. One person can have several, so a small place shares them out.
/// Places find people for it by themselves, see <see cref="Offices"/>. There is none until a mod writes a class for it.
/// </summary>
public abstract class Office : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Smaller places do not have it.</summary>
	public virtual int LeastPeople => 1;

	/// <summary>Also people without a village have it among themselves, such as a leader.</summary>
	public virtual bool InBands => false;

	/// <summary>What else must be true, or null.</summary>
	public virtual Need When => null;

	/// <summary>How many people have it at the same time.</summary>
	public virtual int MostHolders(Place place) => 1;

	/// <summary>Small numbers are filled first.</summary>
	public virtual float Order => 10;

	/// <summary>How well somebody suits. 0 for not at all; the highest gets it.</summary>
	public virtual float Suits(Place place, Persona who) => who.Job.IsOfficial || who.Job.Governs ? 0 : 1;

	/// <summary>Whoever has it has no other one.</summary>
	public virtual bool IsFullTime => false;

	/// <summary>Seconds until somebody new is found after one is gone. 1440 are a day.</summary>
	public virtual int VacantFor => 1440;

	/// <summary>How much of it gets done by others while nobody who has it can, from 0 to 1.</summary>
	public virtual float DeputyStrength => 0;

	/// <summary>Speaks for the place to people outside, see <see cref="Voices.VoicePoints"/>.</summary>
	public virtual bool Answers => false;

	/// <summary>The kind of spot where they stand for it, or null when they do it beside everything else.</summary>
	public virtual string Spot => null;
	public virtual float Begins => 0;
	public virtual float Ends => 24;

	/// <summary>Stays there also in danger, when others hide.</summary>
	public virtual bool StaysInDanger => false;

	/// <summary>Only where the world is calculated.</summary>
	public virtual void OnAppointed(Place place, Persona who) { }

	public override void SetStaticDefaults() => _ = DisplayName;

	internal bool Fits(Place place) => (InBands || !place.IsBand) && place.Get<Population>().All.Count >= LeastPeople && When?.IsTrue(place) != false;
}

/// <summary>
/// Something that a place can do as long as the right people are there, for example to call somebody from far away. Ask <see cref="StrengthAt{T}"/> before doing it.
/// </summary>
public abstract class Faculty : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>All of them are needed. The weakest decides how well it works.</summary>
	public virtual IEnumerable<Office> Needs => Array.Empty<Office>();

	/// <summary>It comes from the heart of the place, and ends with it.</summary>
	public virtual bool NeedsHeart => false;

	/// <summary>What else must be true, or null.</summary>
	public virtual Need When => null;

	/// <summary>From 0, not at all, to 1.</summary>
	public virtual float StrengthAt(Place place)
	{
		if (NeedsHeart && !place.Get<Heart>().IsStanding || When?.IsTrue(place) == false)
			return 0;
		float weakest = 1;
		foreach (Office office in Needs)
			weakest = Math.Min(weakest, place.Get<Offices>().Strength(office));
		return weakest;
	}

	public static float StrengthAt<T>(Place place) where T : Faculty => Terraria.ModLoader.ModContent.GetInstance<T>().StrengthAt(place);

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>Stands where an <see cref="Office"/> wants somebody to be.</summary>
public class Serve : Habit
{
	private static Office OfficeOf(Resident who)
	{
		if (All<Office>().Count == 0)
			return null;
		foreach (Office office in who.Home.Get<Offices>().Of(who.Persona))
		{
			if (office.Spot != null && Hour >= office.Begins && Hour < office.Ends && (office.StaysInDanger || !who.Home.State.IsDangerous) && who.Home.SpotsOf(office.Spot).Any())
				return office;
		}
		return null;
	}

	// More than spare time, work and sleep. Danger is stronger for all but those who stay.
	public override float Wish(Resident who) => who.Persona.IsAway || OfficeOf(who) is not Office office ? 0 : office.StaysInDanger ? 102 : 56;
	public override Point? Goal(Resident who) => OfficeOf(who) is Office office ? OwnSpot(who, office.Spot) : null;
}
