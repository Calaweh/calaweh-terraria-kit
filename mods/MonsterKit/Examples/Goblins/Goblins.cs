using Microsoft.Xna.Framework;
using MonsterKit.Core;
using MonsterKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples.Goblins;

// Each goblin can fight alone. Goblins that meet form a team by themselves, and GoblinRaid is a team that appears together.

public static class GoblinTeam
{
	internal const string Mage = "mage", Marksman = "marksman", Glider = "glider";

	/// <summary>Monsters of other mods may take one of these roles too.</summary>
	public static readonly Team Raid = new(
		new Tactic(new Timing(Strike: 70, Rest: 150), new Station(-300, 0), new Station(300, 0), new Station(-420, 0), new Station(-170, -230), new Station(170, -230)),
		Mage, Mage, Marksman, Glider, Glider);
}

/// <summary>Teleports next to the player and throws a hex.</summary>
public class GoblinMage() : ExampleMonster(NPCID.GoblinSorcerer)
{
	protected static readonly IAttack Hex = new Shoot(ModContent.ProjectileType<HexBolt>, speed: 8, damage: 12, shots: 2, interval: 14);
	protected static readonly Together AsMage = new(GoblinTeam.Raid, GoblinTeam.Mage);
	private static readonly MonsterTraits Alone = new()
	{
		Attack = Hex,
		Tactic = new Tactic(new Timing(Rest: 150), new Station(-300, 0)),
		Together = AsMage,
	};
	public override MonsterTraits Traits => Alone;
	protected override bool IsInBestiary => GetType() == typeof(GoblinMage); // Not its leaders of a team.

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.width = 18;
		NPC.height = 40;
		NPC.noGravity = false;
		NPC.noTileCollide = false;
		NPC.knockBackResist = 0.6f;
	}

	public override void AI()
	{
		Movement.Blink(NPC);
		NPC.ai[1] = IsCasting(NPC) ? 1 : 0; // The game shows the casting picture for this.
	}

	internal static bool IsCasting(NPC npc) => npc.GetGlobalNPC<CoordinatedNPC>().Order.Role is Role.Windup or Role.Strike;
}

/// <summary>Two mages appear on both sides of the player at once and cast together.</summary>
public class MageTwins : GoblinMage
{
	private static readonly MonsterTraits Pincer = new()
	{
		Attack = Hex,
		Party = new[] { ModContent.NPCType<GoblinMage> },
		Tactic = new Tactic(new Timing(), new Station(-300, 0), new Station(300, 0)),
		Together = AsMage,
	};
	public override MonsterTraits Traits => Pincer;
}

public class GoblinMarksman() : ExampleMonster(NPCID.GoblinArcher)
{
	private static readonly MonsterTraits Alone = new()
	{
		Attack = new Shoot(() => ProjectileID.WoodenArrowHostile, speed: 11, damage: 10, shots: 2, interval: 18, fall: 0.07f, dust: DustID.Torch),
		Tactic = new Tactic(new Timing(Rest: 60), new Station(-420, 0)),
		Together = new Together(GoblinTeam.Raid, GoblinTeam.Marksman) { Flock = new FlockRules { Alignment = 0, Cohesion = 0 } },
	};
	public override MonsterTraits Traits => Alone;
	protected override bool IsInBestiary => true;

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.width = 18;
		NPC.height = 40;
		NPC.noGravity = false;
		NPC.noTileCollide = false;
	}

	public override void AI()
	{
		Movement.Walk(NPC, maxSpeed: 3.5f, acceleration: 0.15f);
		bool aims = GoblinMage.IsCasting(NPC);
		NPC.ai[1] = aims ? 1 : 0; // The game shows the bow for this, held level.
		NPC.ai[2] = aims ? 3 : 0;
	}
}

/// <summary>The whole team at once: two mages, two gliders and a marksman, counting itself.</summary>
public class GoblinRaid : GoblinMage
{
	private static readonly MonsterTraits Raid = new()
	{
		Attack = Hex,
		Party = new[] { ModContent.NPCType<GoblinMage>, ModContent.NPCType<GoblinMarksman>, ModContent.NPCType<GoblinGlider>, ModContent.NPCType<GoblinGlider> },
		Tactic = GoblinTeam.Raid.Tactic,
		Together = AsMage,
	};
	public override MonsterTraits Traits => Raid;
}

public class HexBolt : ModProjectile
{
	private const int Frames = 4;

	public override void SetStaticDefaults() => Main.projFrames[Type] = Frames;

	public override void SetDefaults()
	{
		Projectile.width = Projectile.height = 16;
		Projectile.hostile = true;
		Projectile.timeLeft = 180;
		Projectile.light = 0.5f;
	}

	public override void AI()
	{
		Projectile.frame = Projectile.timeLeft / 5 % Frames;
		Dust.NewDustPerfect(Projectile.Center, DustID.Shadowflame, -Projectile.velocity * 0.15f).noGravity = true;
	}

	public override Color? GetAlpha(Color lightColor) => Color.White;

	public override void OnKill(int timeLeft)
	{
		for (int i = 0; i < 10; i++)
			Dust.NewDustPerfect(Projectile.Center, DustID.Shadowflame, Main.rand.NextVector2Circular(3, 3)).noGravity = true;
	}
}
