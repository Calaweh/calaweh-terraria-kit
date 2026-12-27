using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;

namespace PlaceKit.Events;

/// <summary>What the attackers want. Inherit from it for something else.</summary>
public abstract class Goal
{
	public Assault Assault { get; internal set; }
	protected Place Place => Assault.Place;

	/// <summary>Once per second. <see cref="Outcome.Lost"/> when they have it, <see cref="Outcome.Won"/> when they give up.</summary>
	public abstract Outcome Update();

	/// <summary>Where this one should go.</summary>
	public virtual Vector2 TargetOf(NPC attacker) => Place.SpotsOf("square").Select(spot => (Vector2?)spot.World).FirstOrDefault() ?? Place.Center;

	protected Vector2 SpotOrCenter(string kind) => Place.SpotsOf(kind).Select(spot => (Vector2?)spot.World).FirstOrDefault() ?? Place.Center;
}

/// <summary>Nobody is left who could defend the place.</summary>
public class Beat : Goal
{
	private const int Patience = 8; // Seconds.
	private int without;

	public override Outcome Update()
	{
		without = Assault.Attackers.Count > 0 && !Assault.Defenders().Any() ? without + 1 : 0;
		return without >= Patience ? Outcome.Lost : Outcome.GoesOn;
	}
}

/// <summary>Stand at a spot for a while, without a defender there.</summary>
public class Hold(string spot, int seconds, int radius = 12) : Goal
{
	private int held;

	public override Vector2 TargetOf(NPC attacker) => SpotOrCenter(spot);

	public override Outcome Update()
	{
		Vector2 middle = SpotOrCenter(spot);
		bool IsThere(Entity entity) => entity.Distance(middle) < radius * 16;
		if (Assault.Attackers.Any(IsThere) && !Assault.Defenders().Any(IsThere))
			held++;
		else
			held = Math.Max(0, held - 1);
		return held >= seconds ? Outcome.Lost : Outcome.GoesOn;
	}
}

/// <summary>Fetch something from a spot and carry it out of the place. Whoever beats the carrier saves it.</summary>
public class Steal(string spot) : Goal
{
	private NPC carrier;
	private Vector2 exit;

	/// <summary>Who has it now, or null.</summary>
	public NPC Carrier => carrier;

	public override Vector2 TargetOf(NPC attacker) => attacker == carrier ? exit : SpotOrCenter(spot);

	public override Outcome Update()
	{
		if (carrier != null && !Assault.Attackers.Contains(carrier))
			carrier = null;
		if (carrier != null)
			return Place.DistanceTo(carrier.Center) > 2 ? Outcome.Lost : Outcome.GoesOn;
		carrier = Assault.Attackers.FirstOrDefault(npc => npc.Distance(SpotOrCenter(spot)) < 48);
		if (carrier != null)
			exit = new Vector2(Assault.Direction < 0 ? Place.Area.Left - 8 : Place.Area.Right + 8, Place.Area.Center.Y) * 16;
		return Outcome.GoesOn;
	}
}

/// <summary>The defenders only have to last so long. Best with many waves.</summary>
public class Survive(int seconds) : Beat
{
	public override Outcome Update() => Assault.Time >= seconds ? Outcome.Won : base.Update();
}
