using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace PlaceKit.People;

public enum Pose { Stand, Sit, Work, Talk, Lie, Fight }

/// <summary>
/// One thing that people do, such as working or hiding. The server asks all habits once per second how much somebody wants to do it,
/// and the strongest wish wins. It is told to all players; they walk there by themselves.
/// </summary>
public abstract class Habit : PlaceContent
{
	/// <summary>0 for not at all. Usual values: 10 for spare time, 30 for work, 50 for the night, 100 for danger.</summary>
	public abstract float Wish(Resident who);

	/// <summary>Where it is done. Null to stay. Asked when it begins and again after <see cref="Seconds"/>.</summary>
	public virtual Point? Goal(Resident who) => null;

	/// <summary>How long it takes until a new goal is chosen. 0 for one goal the whole time.</summary>
	public virtual int Seconds => 0;

	/// <summary>In pixels: near enough to begin.</summary>
	public virtual float Reach => 10;

	public virtual bool Hurries => false;

	/// <summary>Whoever finds no way for some time is brought there. False when any other place is as good.</summary>
	public virtual bool HasToArrive => true;

	/// <summary>What it looks like after arriving.</summary>
	public virtual Pose Pose => Pose.Stand;

	/// <summary>Runs every update on all computers after arriving.</summary>
	public virtual void Act(Resident who) { }

	// For the habits below and those of other mods.

	/// <summary>From 0 to 24.</summary>
	public static float Hour => Utils.GetDayTimeAs24FloatStartingFromMidnight();

	/// <summary>One of the spots of this kind, always the same for one person.</summary>
	protected static Point? OwnSpot(Resident who, string kind)
	{
		List<Spot> spots = who.Home.SpotsOf(kind).ToList();
		return spots.Count == 0 ? null : spots[who.Persona.Id % spots.Count].Tile;
	}

	protected static Point? Bed(Resident who) => who.Persona.Bed >= 0 ? who.Home.SpotsOf("bed").Select(spot => (Point?)spot.Tile).ElementAtOrDefault(who.Persona.Bed) : null;

	/// <summary>A place on the ground that is not far away.</summary>
	protected static Point? Nearby(Resident who, int distance)
	{
		for (int tries = 0; tries < 10; tries++)
		{
			Point here = who.NPC.Bottom.ToTileCoordinates();
			var there = new Point(here.X + Main.rand.Next(-distance, distance + 1), here.Y - 1);
			if (who.Home.Area.Contains(there) && Resident.GroundAt(there) is Point ground && Math.Abs(ground.Y - here.Y) < 8)
				return ground;
		}
		return null;
	}

	protected static bool Defends(Resident who) => who.Persona.Job.Fights || who.Persona.Temper.IsBrave;
}

/// <summary>What people do when they have nothing else to do.</summary>
public class Stroll : Habit
{
	public override float Wish(Resident who) => 10;
	public override int Seconds => 14;
	public override bool HasToArrive => false;
	public override Point? Goal(Resident who) => Main.rand.NextBool(3) ? null : Nearby(who, 18);
}

/// <summary>Meets the others at noon and in the evening.</summary>
public class Meet : Habit
{
	public override float Wish(Resident who)
	{
		if (!who.Home.SpotsOf("square").Any())
			return 0;
		if (who.Home.Get<Happening>().Event is { Gathers: true })
			return 60; // A festival, also at night and in the rain.
		return Hour is > 12 and < 13 or > 18 and < 21 ? 25 + who.Persona.Id % 3 : 0;
	}

	public override int Seconds => 40;

	public override Point? Goal(Resident who)
	{
		Point? middle = OwnSpot(who, "square");
		return middle is Point place ? Resident.GroundAt(new Point(place.X + Main.rand.Next(-6, 7), place.Y - 1)) ?? middle : null;
	}
}

public class Work : Habit
{
	public override float Wish(Resident who) => Hour > who.Persona.Job.Begins && Hour < who.Persona.Job.Ends && who.Home.SpotsOf(who.Persona.Job.Spot).Any() ? 24 : 0;
	public override Point? Goal(Resident who) => OwnSpot(who, who.Persona.Job.Spot);
	public override Pose Pose => Pose.Work;
}

public class Sleep : Habit
{
	public override float Wish(Resident who) => Hour is > 21.5f or < 5.5f && Bed(who) != null ? 50 : 0;
	public override Point? Goal(Resident who) => Bed(who);
	public override Pose Pose => Pose.Lie;
}

/// <summary>Goes home when it rains.</summary>
public class Shelter : Habit
{
	public override float Wish(Resident who) => Main.raining && Bed(who) is Point bed && bed.Y < Main.worldSurface ? 40 : 0;
	public override Point? Goal(Resident who) => Bed(who);
}

/// <summary>Runs home and hides while the place is in danger.</summary>
public class Hide : Habit
{
	public override float Wish(Resident who) => who.Home.State.IsDangerous ? 100 : 0;
	public override Point? Goal(Resident who) => Bed(who);
	public override bool Hurries => true;
	public override Pose Pose => Pose.Sit;
}

/// <summary>Fights whoever is an enemy of the place. Only those who can.</summary>
public class Defend : Habit
{
	public const int Between = 45; // Updates.

	public override float Wish(Resident who) => who.Home.State.IsDangerous && Defends(who) && FindEnemy(who) != null ? 110 : 0;
	public override Point? Goal(Resident who) => FindEnemy(who)?.Bottom.ToTileCoordinates();
	public override int Seconds => 1;
	public override float Reach => 44;
	public override bool Hurries => true;
	public override Pose Pose => Pose.Fight;

	private static Entity FindEnemy(Resident who)
	{
		Entity nearest = null;
		float best = 60 * 16;
		foreach (NPC npc in Main.ActiveNPCs)
			Offer(npc, !npc.friendly && !npc.dontTakeDamage && Side.AreEnemies(who.Side, Side.Of(npc)));
		foreach (Player player in Main.ActivePlayers)
			Offer(player, !player.dead && War.IsAtWar(player, who.Home));
		return nearest;

		void Offer(Entity entity, bool isEnemy)
		{
			float distance = entity.Distance(who.NPC.Center);
			if (isEnemy && distance < best && who.Home.DistanceTo(entity.Center) < 10)
				(nearest, best) = (entity, distance);
		}
	}

	public override void Act(Resident who)
	{
		if (who.HabitTime % Between != 0)
			return;
		NPC npc = who.NPC;
		var reach = new Rectangle((int)npc.Center.X - 52, (int)npc.position.Y - 16, 104, npc.height + 24);
		if (Atlas.IsAuthority)
		{
			foreach (NPC enemy in Main.ActiveNPCs)
			{
				if (!enemy.friendly && enemy.Hitbox.Intersects(reach) && Side.AreEnemies(who.Side, Side.Of(enemy)))
				{
					enemy.SimpleStrikeNPC(who.Persona.Job.Damage, Math.Sign(enemy.Center.X - npc.Center.X), knockBack: 4);
					break;
				}
			}
		}
		if (!Main.dedServ && Main.LocalPlayer is { dead: false } player && player.Hitbox.Intersects(reach) && War.IsAtWar(player, who.Home))
			player.Hurt(PlayerDeathReason.ByNPC(npc.whoAmI), who.Persona.Job.Damage, Math.Sign(player.Center.X - npc.Center.X));
	}
}
