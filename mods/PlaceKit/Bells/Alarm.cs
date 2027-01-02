using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Bells;

/// <summary>
/// Notices enemies at a place and warns its people. With a bell, a guard runs to it and rings it.
/// Without one they shout, which only counts for enemies half as near. Then the place is in danger as long as the enemies are seen.
/// </summary>
public class Alarm : PlaceData
{
	public override bool NeedsGround => true;

	/// <summary>Where a bell hangs. The tile is the ground.</summary>
	public const string Spot = "bell";

	private const int Beyond = 10, Sight = 60; // Tiles: around the place, and how far a guard sees.
	private const int Quiet = 60, Patience = 12; // Seconds after a danger without a new one, and for reaching the bell.
	private const int Remembers = 5; // Seconds: so long a guard goes on to the bell after the enemies are out of sight.

	private int quiet, waited, unseen;
	private bool isStruck, wasRung;

	/// <summary>The <see cref="Persona.Id"/> of who is on the way to the bell, or -1.</summary>
	public int Ringer { get; private set; } = -1;

	/// <summary>Somebody who lives here was hit by a monster. Far from the place it is their own trouble.</summary>
	internal void Struck(Vector2 where) => isStruck |= Near.Contains(where.ToTileCoordinates());

	private Rectangle Near
	{
		get
		{
			Rectangle near = Place.Area;
			near.Inflate(Beyond, Beyond);
			return near;
		}
	}

	/// <summary>A bell hangs here now.</summary>
	internal void Hang(Point ground)
	{
		if (Place.Spots.Contains(new Spot(Spot, ground)))
			return;
		Place.Spots.Add(new Spot(Spot, ground));
		if (!WorldGen.gen)
			Atlas.TellAgain(Place);
	}

	public override void UpdateSecond()
	{
		if (Place.Spots.RemoveAll(spot => spot.Kind == Spot && !BellTile.StandsOn(spot.Tile)) > 0)
			Atlas.TellAgain(Place);
		bool struck = isStruck;
		isStruck = false;
		if (!PlaceKitConfig.Rules.AlarmBell || !Place.State.IsNormal)
			Forget(); // Nobody stands at the bell when it is war already.
		if (!PlaceKitConfig.Rules.AlarmBell)
			return;
		if (wasRung && Place.State.IsNormal)
			(wasRung, quiet) = (false, Quiet);
		List<Resident> guards = Guards();
		Point? bell = Place.SpotsOf(Spot).Select(spot => (Point?)spot.Tile).FirstOrDefault();
		bool isSeen = guards.Count > 0 && IsThreat(guards, bell == null ? Sight / 2 : Sight);
		if (Place.State is Alert)
		{
			if (wasRung && (isSeen || struck))
				Place.StateTime = 0;
			return;
		}
		if (!Place.State.IsNormal)
			return;
		if (quiet > 0)
		{
			quiet--;
			return;
		}
		unseen = isSeen || struck ? 0 : unseen + 1;
		if (unseen > 0 && (Ringer < 0 || unseen > Remembers))
		{
			Forget();
			return;
		}
		if (struck || bell is not Point where || guards.Count == 0 || ++waited > Patience)
		{
			Raise();
			return;
		}
		if (guards.All(guard => guard.Persona.Id != Ringer))
			Ringer = guards.MinBy(guard => guard.NPC.Distance(where.ToWorldCoordinates())).Persona.Id;
	}

	/// <summary>Everybody is warned now.</summary>
	public void Raise()
	{
		if (!Atlas.IsAuthority || !Place.State.IsNormal)
			return;
		Forget();
		wasRung = true;
		Atlas.SetState<Alert>(Place);
	}

	/// <summary>Nobody goes to the bell.</summary>
	private void Forget() => (Ringer, waited, unseen) = (-1, 0, 0);

	private List<Resident> Guards()
	{
		var guards = new List<Resident>();
		var people = Place.Get<Population>();
		if (!people.IsShown)
			return guards; // Looking for bodies that are not there takes long.
		foreach (Persona persona in people.All)
		{
			if (persona.Job.Fights && !persona.IsHired && !persona.IsAway && persona.Order == null && people.BodyOf(persona)?.ModNPC is Resident { IsDown: false } body)
				guards.Add(body);
		}
		return guards;
	}

	/// <summary>Several enemies at once, or a strong one, that somebody on guard can see.</summary>
	private bool IsThreat(List<Resident> guards, int sight)
	{
		Rectangle near = Near;
		int count = 0;
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.ModNPC is Resident or Hearts.HeartBody || !near.Contains(npc.Center.ToTileCoordinates()))
				continue;
			Resident seer = guards.FirstOrDefault(guard => Defend.Threatens(guard, npc) && npc.Distance(guard.NPC.Center) < sight * 16
				&& (Collision.CanHitLine(guard.NPC.position, guard.NPC.width, 20, npc.position, npc.width, npc.height) || Loophole.IsOpen(guard.NPC.Center, npc.Center)));
			if (seer == null)
				continue;
			if (npc.boss || npc.lifeMax >= PlaceKitConfig.Rules.AlarmLife || ++count >= PlaceKitConfig.Rules.AlarmEnemies)
				return true;
		}
		return false;
	}
}

/// <summary>Runs to the bell and rings it.</summary>
public class Ring : Habit
{
	public override float Wish(Resident who) => who.Home.Get<Alarm>().Ringer == who.Persona.Id ? 130 : 0;
	public override Point? Goal(Resident who) => who.Home.SpotsOf(Alarm.Spot).Select(spot => (Point?)spot.Tile).FirstOrDefault();
	public override float Reach => 32;
	public override bool Hurries => true;
	public override bool HasToArrive => false;
	public override Pose Pose => Pose.Fight;

	public override void Act(Resident who) => who.Home.Get<Alarm>().Raise();
}

/// <summary>Who is hit by a monster calls for help.</summary>
public class AlarmHits : GlobalNPC
{
	public override void OnHitNPC(NPC npc, NPC target, NPC.HitInfo hit)
	{
		if (target.ModNPC is Resident who && npc.ModNPC is not Resident && !npc.friendly)
			who.Home?.Get<Alarm>().Struck(target.Center);
	}

	public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
	{
		// Players have no side here, and places settle their fights as a war.
		if (npc.ModNPC is Resident who && projectile.GetGlobalProjectile<Thrown>().Side is string side && Side.PlaceOf(side) == null)
			who.Home?.Get<Alarm>().Struck(npc.Center);
	}
}

/// <summary>A bell is heard when a place with one is warned. On the computer of each player.</summary>
public class Ringing : ModSystem
{
	private const int Strokes = 6, Between = 25; // Updates.

	private static Vector2 at;
	private static int left, wait;

	internal static void Start(Vector2 where) => (at, left, wait) = (where, Strokes, 0);

	public override void PostUpdateEverything()
	{
		if (left <= 0 || Main.dedServ || --wait > 0)
			return;
		(left, wait) = (left - 1, Between);
		SoundEngine.PlaySound(SoundID.Item35, at);
	}

	public override void ClearWorld() => left = 0;
}

public class RingOnDanger : GlobalPlace
{
	public override void OnStateChanged(Place place, PlaceState before)
	{
		if (before.IsNormal && place.State.IsDangerous && place.SpotsOf(Alarm.Spot).Select(spot => (Point?)spot.Tile).FirstOrDefault() is Point bell)
			Ringing.Start(bell.ToWorldCoordinates(16, -32));
	}
}
