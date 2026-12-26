using MonsterKit.Core;
using MonsterKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples;

/// <summary>Shared by the examples: looks like a vanilla monster and never appears naturally. Use <c>/monsters</c> to try them.</summary>
public abstract class ExampleMonster(int looksLike) : ModNPC, ICoordinatedMonster
{
	protected const float Speed = 5;

	public abstract MonsterTraits Traits { get; }

	public override string Texture => "Terraria/Images/NPC_" + looksLike;

	public override void SetStaticDefaults() => Main.npcFrameCount[Type] = Main.npcFrameCount[looksLike];

	public override void SetDefaults()
	{
		NPC.width = 30;
		NPC.height = 30;
		NPC.lifeMax = 60;
		NPC.damage = 15;
		NPC.defense = 4;
		NPC.knockBackResist = 0.5f;
		NPC.noGravity = true;
		NPC.noTileCollide = true;
		NPC.HitSound = SoundID.NPCHit1;
		NPC.DeathSound = SoundID.NPCDeath1;
		AnimationType = looksLike;
	}

	public override void AI() => Movement.Fly(NPC, Speed, acceleration: 0.2f);
}
