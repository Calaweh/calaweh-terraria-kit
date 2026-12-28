using System.Collections.Generic;
using ActionKit.Core;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using PathKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionProbe;

/// <summary>Strikes the ground: a warning, a hit, and a hole.</summary>
public class Slam : MonsterMove
{
	public static readonly Breaker Fists = new(Power: 100);

	public override Timing TimingFor(NPC body) => new(40, 6, 30);

	public static Rectangle AreaOf(NPC npc) => Hits.Around(npc.Bottom, 160, 64);

	public override void Enter(Run<NPC> run, Phase phase)
	{
		if (phase == Phase.Strike)
			Breaking.Hit(run.Body, Fists, AreaOf(run.Body));
	}

	public override void Update(Run<NPC> run)
	{
		if (run.Phase == Phase.Windup)
			Warnings.Area(AreaOf(run.Body), run.Progress);
		if (run.Phase == Phase.Strike)
			Hits.OnPlayers(run, AreaOf(run.Body), 30);
	}
}

public class Rush : MonsterMove
{
	public override Timing TimingFor(NPC body) => new(20, 20, 10);
	public override void Update(Run<NPC> run) => run.Body.velocity.X = run.Phase == Phase.Strike ? 6 * System.Math.Sign(run.Aim.X - run.Body.Center.X + 0.1f) : 0;
}

public class Roar : MonsterMove
{
	public static int Count;
	public override Timing TimingFor(NPC body) => new(0, 30, 0);
	public override int Priority => 1;
	public override void Begin(Run<NPC> run) => Count++;
}

/// <summary>A small boss with two stages. The second one has a combo made of the moves of the first one.</summary>
public class Ogre : ModNPC, IActor
{
	private static IReadOnlyList<Stage<NPC>> stages;

	public override string Texture => "Terraria/Images/NPC_" + NPCID.GoblinWarrior;
	IReadOnlyList<Stage<NPC>> IActor.Stages => stages;

	public override void Load() => Moves<NPC>.Add(Mod, "Combo", new Chain<NPC>(new Rush(), new Slam()));

	public override void SetStaticDefaults()
	{
		Move<NPC> slam = ModContent.GetInstance<Slam>(), rush = ModContent.GetInstance<Rush>();
		stages = new Stage<NPC>[]
		{
			new(new Option<NPC>(slam, 2, When: _ => MayRepeat(slam)), new Option<NPC>(rush, When: npc => npc.HasValidTarget && MayRepeat(rush))) { Pause = 20 },
			new(Moves<NPC>.Find("ActionProbe/Combo")) { Begins = npc => npc.life < npc.lifeMax / 2, Opening = ModContent.GetInstance<Roar>(), Pause = 10 },
		};
	}

	/// <summary>The last move, and how often it came in a row. The test sees only four moves, and by chance they could all be the same.</summary>
	internal static (Move<NPC> Move, int Times) Last;

	private static bool MayRepeat(Move<NPC> move) => Last.Move != move || Last.Times < 2;

	public override void SetDefaults() => (NPC.width, NPC.height, NPC.lifeMax, NPC.damage, NPC.aiStyle, NPC.knockBackResist) = (40, 48, 1000, 10, -1, 0);
	public override void AI() => NPC.TargetClosest();
}

/// <summary>An arm that shares the life of the ogre, and a shield that does not.</summary>
public class Arm : BodyPart, IActor
{
	public override string Texture => "Terraria/Images/NPC_" + NPCID.GoblinWarrior;
	public override bool SharesLife => Number == 0;
	public override Vector2 PlaceOn(NPC owner) => owner.Center + new Vector2(Number == 0 ? 50 : -50, 0);
	public override void SetDefaults() => (NPC.width, NPC.height, NPC.lifeMax, NPC.aiStyle, NPC.noGravity, NPC.noTileCollide) = (20, 20, 100, -1, true, true);
}

/// <summary>Walks to a point, and digs through what is in the way.</summary>
public class Mole : ModNPC
{
	public static readonly Breaker Claws = new(Power: 45) { Pace = 4 };
	public static Point Goal;

	public override string Texture => "Terraria/Images/NPC_" + NPCID.GoblinWarrior;
	public override void SetDefaults() => (NPC.width, NPC.height, NPC.lifeMax, NPC.aiStyle) = (18, 40, 100, -1);

	public override void AI()
	{
		NPC.timeLeft = 600;
		NPC.velocity.X = 0;
		if (!Breaking.Dig(NPC, Claws) && Walker.Of(NPC).Follow(NPC, Goal, out int direction))
			NPC.velocity.X = direction * 2;
		Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
	}
}

/// <summary>Another mod protects something by a rule of its own.</summary>
public class HolyGround : BreakRule
{
	public static Rectangle Area;
	public override Verdict Judge(BreakQuestion question) => Area.Contains(question.X, question.Y) ? Verdict.No : Verdict.None;
}

public class Dodge : PlayerMove
{
	public override string DefaultKey => "F";
	public override int Priority => 1;
	public override int Cooldown => 40;
	public override Timing TimingFor(Player body) => new(2, 14, 6);

	public override void Update(Run<Player> run)
	{
		if (run.Phase == Phase.Strike)
			run.Body.velocity.X = run.Aim.X < run.Body.Center.X ? -9 : 9;
	}
}

public class Punch : PlayerMove
{
	public override Timing TimingFor(Player body) => new(10, 5, 15);

	public override void Update(Run<Player> run)
	{
		if (run.Phase == Phase.Strike)
			Hits.OnMonsters(run, Hits.Around(run.Body.Center, 120, 120), 20);
	}
}
