using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Bands;

/// <summary>Somebody in a new band. What is null is chosen by chance.</summary>
public sealed record Companion(Job Job, string Name = null, Temper Temper = null, int? Seed = null);

/// <summary>
/// People who belong to no village: somebody alone, or a few who travel together. A band is a small <see cref="Place"/> that owns no ground and moves with its people,
/// so they have everything that others have: names, bags, moods, orders, remarks and a memory for players. Make one with <see cref="Make"/>, or let <see cref="Wanderers"/> do it.
/// </summary>
public static class Band
{
	/// <summary>The tag of these places.</summary>
	public const string Tag = "band";

	internal const int Width = 24, Height = 14;

	public static IEnumerable<Place> All => Atlas.All.Where(place => place.IsBand);

	/// <summary>Around these feet.</summary>
	internal static Point CornerFor(Point feet) => new(feet.X - Width / 2, feet.Y - Height + 4);

	/// <param name="name">Of the whole band: a text, or a key in the language files.</param>
	/// <param name="feet">Where they stand.</param>
	/// <param name="peopleCanDie">False: like the people of a village, they are back after half a day, unless the rules say otherwise.</param>
	/// <param name="from">Who made it, so that there are never too many of a kind.</param>
	/// <returns>Null when there are enough already.</returns>
	public static Place Make(string name, Point feet, Roam roam, IEnumerable<Companion> people, bool peopleCanDie = false, Wanderers from = null)
	{
		if (!Atlas.IsAuthority || !WorldGen.InWorld(feet.X, feet.Y, 50) || All.Count() >= PlaceKitConfig.Rules.MostBands)
			return null;
		var band = new Place($"{Tag}/{from?.FullName}#{Guid.NewGuid():N}") { Name = name, Area = new Rectangle(CornerFor(feet).X, CornerFor(feet).Y, Width, Height), Tags = { Tag } };
		band.Get<Roaming>().Begin(roam, feet, peopleCanDie);
		foreach (Companion one in people)
			band.Get<Population>().Add(one.Job, one.Name, one.Temper, one.Seed);
		return Atlas.Add(band) ? band : null;
	}
}

/// <summary>A kind of people who turn up by themselves, such as merchants on their way or somebody who lives alone. Write a class for each.</summary>
public abstract class Wanderers : PlaceContent
{
	/// <summary>In the world at the same time.</summary>
	public virtual int Most => 1;

	/// <summary>That one comes in the next minute while there are fewer.</summary>
	public virtual float Chance => 0.1f;

	/// <summary>Use <see cref="Band.Make"/> with this object for the last parameter.</summary>
	/// <returns>Null when there is no good place for them now.</returns>
	public abstract Place Create();
}

/// <summary>Lets <see cref="Wanderers"/> come.</summary>
public class BandKeeper : ModSystem
{
	private const int Every = 60 * 60; // Updates.

	public override void PostUpdateWorld()
	{
		if (Atlas.IsAuthority && Main.GameUpdateCount % Every == 0)
			LetCome();
	}

	/// <summary>Runs by itself once a minute.</summary>
	public static void LetCome()
	{
		if (PlaceContent.All<Wanderers>().Count == 0)
			return;
		string[] there = Band.All.Select(band => band.Key).ToArray();
		foreach (PlaceContent content in PlaceContent.All<Wanderers>())
		{
			var kind = (Wanderers)content;
			if (Main.rand.NextFloat() < kind.Chance && there.Count(key => key.StartsWith($"{Band.Tag}/{kind.FullName}#")) < kind.Most)
				kind.Create();
		}
	}
}

/// <summary>Where a band goes. The people follow it on their own feet while somebody sees them; otherwise only this moves.</summary>
public class Roaming : PlaceData
{
	private const int Stage = 20, StageTime = 10, Together = 30; // Tiles and seconds of one step; tiles within which everybody must be before it goes on.
	private const int FarthestJump = 400, Least = 60; // Tiles over water or a gorge while nobody looks; food and energy, which the land gives them.

	private string roam = "";
	private Point? goal;
	private int wait;

	/// <summary>Where they began.</summary>
	public Point Origin { get; private set; }

	/// <summary>Whoever falls is dead, whatever the rules for villages say. All computers know it.</summary>
	public bool PeopleCanDie { get; set; }

	/// <summary>They stay when its mod is missing.</summary>
	public Roam Roam => Find<Roam>(roam) ?? ModContent.GetInstance<Settled>();

	/// <summary>On the ground, or null while they stay.</summary>
	public Point? Goal => goal;

	internal Point Feet => new(Place.Area.Center.X, Place.Area.Y + Band.Height - 4);

	internal void Begin(Roam how, Point feet, bool canDie) => (roam, Origin, PeopleCanDie) = (how.FullName, feet, canDie);

	/// <summary>Another way from now on, for example because somebody has asked them to.</summary>
	public void Change(Roam how, Point? where = null) => (roam, goal, wait) = (how.FullName, where, 0);

	public override void UpdateSecond()
	{
		if (!Place.IsBand)
			return;
		var people = Place.Get<Population>();
		if (people.All.Count == 0)
		{
			Atlas.Remove(Place);
			return;
		}
		foreach (Persona who in people.All)
			(who.Food, who.Energy) = (Math.Max(who.Food, Least), Math.Max(who.Energy, Least));
		if (--wait > 0 || !Place.State.IsNormal || !Roam.TravelsAt(Habit.Hour))
			return;
		wait = StageTime;
		if (goal == null && (goal = Roam.Next(Place)) == null)
		{
			wait = Roam.Stays;
			return;
		}
		if (people.IsShown && !IsTogether(people))
			return;
		Step(goal.Value, people.IsShown);
	}

	private bool IsTogether(Population people)
	{
		foreach (Persona who in people.All)
		{
			if (people.BodyOf(who)?.ModNPC is Resident body && (who.Order != null || body.Partner() != null || body.NPC.Distance(Feet.ToWorldCoordinates()) > Together * 16))
				return false;
		}
		return true;
	}

	private void Step(Point to, bool isSeen)
	{
		Point from = Feet;
		int direction = Math.Sign(to.X - from.X), left = Math.Abs(to.X - from.X);
		for (int step = Math.Min(Stage, left); ; step += Stage)
		{
			bool isLast = step >= left;
			// Somebody can only walk where the ground goes on. Unseen, they have found some other way.
			if ((isLast ? to : Resident.GroundAt(new Point(from.X + direction * step, from.Y))) is Point next && IsDry(next) && (!isSeen || Math.Abs(next.Y - from.Y) <= Stage))
			{
				Atlas.Move(Place, next);
				if (isLast)
				{
					(goal, wait) = (null, Roam.Stays);
					Roam.OnArrived(Place);
				}
				return;
			}
			if (isLast || isSeen || step > FarthestJump)
				break;
		}
		goal = null; // No way. Another goal next time.
	}

	private static bool IsDry(Point ground) => WorldGen.InWorld(ground.X, ground.Y, 50) && Main.tile[ground.X, ground.Y - 1].LiquidAmount < 128;

	public override void Save(TagCompound tag)
	{
		if (!Place.IsBand)
			return;
		(tag["roam"], tag["origin"], tag["wait"]) = (roam, Origin.ToVector2(), wait);
		if (goal is Point to)
			tag["goal"] = to.ToVector2();
		if (PeopleCanDie)
			tag["mortal"] = true;
	}

	public override void Send(TagCompound tag)
	{
		if (PeopleCanDie)
			tag["mortal"] = true;
	}

	public override void Load(TagCompound tag)
	{
		(roam, Origin, wait, PeopleCanDie) = (tag.GetString("roam"), tag.Get<Vector2>("origin").ToPoint(), tag.GetInt("wait"), tag.GetBool("mortal"));
		goal = tag.ContainsKey("goal") ? tag.Get<Vector2>("goal").ToPoint() : null;
	}
}

/// <summary>Walks after the band.</summary>
public class Follow : Habit
{
	private const int Near = Band.Width / 2; // Tiles.

	private static Point Feet(Resident who) => who.Home.Get<Roaming>().Feet;

	public override float Wish(Resident who) => who.Home.IsBand && !who.Persona.IsAway && who.NPC.Distance(Feet(who).ToWorldCoordinates()) > Near * 16 ? 58 : 0;
	public override int Seconds => 5;

	public override Point? Goal(Resident who)
	{
		Point feet = Feet(who);
		return Resident.GroundAt(new Point(feet.X + who.Persona.Id % 5 * 2 - 4, feet.Y)) ?? feet; // Side by side.
	}
}
