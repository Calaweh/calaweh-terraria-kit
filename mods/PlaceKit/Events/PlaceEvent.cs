using System.Collections.Generic;
using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Events;

/// <summary>What a <see cref="Phase"/> says once per second.</summary>
public enum Outcome { GoesOn, Next, Won, Lost }

/// <summary>
/// Something that happens at a place for a while: an attack, a festival, a visit. There is one object for all places;
/// what is going on at one of them is known by its <see cref="Happening"/>.
/// </summary>
public abstract class PlaceEvent : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	// Told to the players who are near. {0} is the name of the place.
	public virtual LocalizedText Started => Text(nameof(Started), () => "{0}: " + PrettyPrintName());
	public virtual LocalizedText Won => Text(nameof(Won), () => "{0}: +");
	public virtual LocalizedText Lost => Text(nameof(Lost), () => "{0}: -");

	/// <summary>What has to be true before it begins, for example <c>Need.Tag("village") &amp; Need.Night</c>.</summary>
	public virtual Need Needs => null;

	/// <summary>Whether it can happen here. Either write this, or give it <see cref="Needs"/>.</summary>
	public virtual bool Fits(Place place) => (needs ??= Needs)?.IsTrue(place) == true;

	private Need needs;

	/// <summary>How often it begins by itself during a day, while a player is near and nothing else happens. 0 for only when code starts it. A change is noticed within ten seconds.</summary>
	public virtual float ChancePerDay(Place place) => 0;

	/// <summary>Seconds afterwards in which nothing begins by itself here. A day has 1440.</summary>
	public virtual int Rest => 1440;

	/// <summary>New objects, because they remember how far they are.</summary>
	public abstract IReadOnlyList<Phase> Phases(Place place);

	/// <summary>The state of the place in the meantime, unless the phase has its own. Null to leave it alone.</summary>
	public virtual PlaceState During => null;
	public virtual PlaceState AfterWin => ModContent.GetInstance<Calm>();
	public virtual PlaceState AfterLoss => ModContent.GetInstance<Rebuilding>();

	/// <summary>People come together at the square.</summary>
	public virtual bool Gathers => false;

	/// <summary>Makes this event worse than usual: whoever falls does not come back.</summary>
	public virtual bool PeopleCanDie => false;

	/// <summary>What it leaves behind when it was won or lost, for example a reward.</summary>
	public virtual IReadOnlyList<Ending> Endings => System.Array.Empty<Ending>();

	/// <summary>Only where the world is calculated.</summary>
	public virtual void OnBegin(Place place) { }

	/// <inheritdoc cref="OnBegin"/>
	/// <param name="won">Null when it was stopped or everybody left.</param>
	public virtual void OnEnd(Place place, bool? won) { }

	public override void SetStaticDefaults() => (_, _, _, _) = (DisplayName, Started, Won, Lost);
}

/// <summary>A part of an event. Runs only where the world is calculated. The players are told its number, its progress and its counter.</summary>
public abstract class Phase
{
	public Happening Happening { get; internal set; }
	public Place Place => Happening.Place;

	/// <summary>Seconds since it began.</summary>
	public int Time { get; internal set; }

	public virtual PlaceState State => null;

	/// <summary>From 0 to 1.</summary>
	public virtual float Progress => 0;

	/// <summary>Such as "wave 2 of 3". (0, 0) for nothing.</summary>
	public virtual (int Now, int All) Count => (0, 0);

	/// <summary>Where it comes from: -1 left, 1 right, 0 nowhere.</summary>
	public virtual int Direction => 0;

	public virtual void Begin() { }

	/// <summary>Once per second.</summary>
	public abstract Outcome Update();

	/// <summary>Always called, also when the event is stopped.</summary>
	public virtual void End() { }

	/// <summary>How far it is, for when the world is closed in the meantime. The time is kept anyway.</summary>
	public virtual void Save(TagCompound tag) { }

	/// <summary>Called before <see cref="Begin"/>, when it goes on after that.</summary>
	public virtual void Load(TagCompound tag) { }

	internal TagCompound Keep()
	{
		var tag = new TagCompound { ["time"] = Time };
		Save(tag);
		return tag;
	}

	internal void Restore(TagCompound tag)
	{
		Time = tag.GetInt("time");
		Load(tag);
	}
}

/// <summary>Only waits: a warning before an attack, or the time that a festival lasts.</summary>
public class Lasting(int seconds, PlaceState state = null) : Phase
{
	public override PlaceState State => state;
	public override float Progress => (float)Time / seconds;
	public override Outcome Update() => Time >= seconds ? Outcome.Next : Outcome.GoesOn;
}
