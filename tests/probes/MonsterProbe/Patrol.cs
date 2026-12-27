using MonsterKit.Core;
using MonsterKit.Examples.Goblins;
using MonsterKit.Game;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterProbe;

// A team that MonsterKit has never heard of, with its own roles and size, and a stranger who joins the goblins.

public static class PatrolTeam
{
	public static readonly Team Patrol = new(new Tactic(new Timing(), new Station(-250, 0), new Station(250, 0), new Station(0, -260)), "guard", "guard", "drone");
}

public abstract class PatrolMonster : ModNPC, ICoordinatedMonster
{
	public abstract MonsterTraits Traits { get; }
	public override string Texture => "Terraria/Images/NPC_1";

	public override void SetDefaults()
	{
		NPC.width = NPC.height = 30;
		NPC.lifeMax = 50;
		NPC.noGravity = NPC.noTileCollide = true;
	}
}

public class Guard : PatrolMonster
{
	private static readonly MonsterTraits Guards = new()
	{
		Attack = new Shoot(() => ProjectileID.WoodenArrowHostile, speed: 9, damage: 1),
		Tactic = new Tactic(new Timing(), new Station(-250, 0)),
		Together = new Together(PatrolTeam.Patrol, "guard"),
	};
	public override MonsterTraits Traits => Guards;

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.noGravity = NPC.noTileCollide = false;
	}

	public override void AI() => Movement.Walk(NPC, maxSpeed: 4, acceleration: 0.2f);
}

public class Drone : PatrolMonster
{
	private static readonly MonsterTraits Drones = new()
	{
		Attack = new Dive(speed: 12),
		Tactic = new Tactic(new Timing(), new Station(0, -260)),
		Together = new Together(PatrolTeam.Patrol, "drone") { Flock = new FlockRules() },
	};
	public override MonsterTraits Traits => Drones;
	public override void AI() => Movement.Fly(NPC, maxSpeed: 6, acceleration: 0.3f);
}

/// <summary>Takes the place of a glider among the goblins.</summary>
public class Hireling : PatrolMonster
{
	private static readonly MonsterTraits Hired = new()
	{
		Attack = new Dive(speed: 12),
		Tactic = new Tactic(new Timing(), new Station(170, -230)),
		Together = new Together(GoblinTeam.Raid, "glider"),
	};
	public override MonsterTraits Traits => Hired;
	public override void AI() => Movement.Fly(NPC, maxSpeed: 7, acceleration: 0.3f);
}
