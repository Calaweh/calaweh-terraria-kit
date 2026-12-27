using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>
/// A part of a larger monster, such as an arm or a head, that can be hit by itself. With <see cref="IActor"/> it also has moves of its own.
/// Every computer works out where it is from its owner, so it needs no traffic. Uses ai[0] to ai[2].
/// </summary>
public abstract class BodyPart : ModNPC
{
	/// <summary>Null when it is gone.</summary>
	public NPC Owner => Main.npc[Math.Clamp((int)NPC.ai[0], 0, Main.maxNPCs)] is { active: true } owner && owner.type == (int)NPC.ai[1] ? owner : null;

	/// <summary>Which one it is, when there are several of the same kind.</summary>
	public int Number => (int)NPC.ai[2];

	/// <summary>Its middle.</summary>
	public abstract Vector2 PlaceOn(NPC owner);

	/// <summary>Hits on it hurt the owner. Otherwise it has a life of its own, and can be shot off.</summary>
	public virtual bool SharesLife => false;

	/// <summary>Every update, after it has moved.</summary>
	public virtual void Act(NPC owner) { }

	/// <summary>Only where the world is calculated.</summary>
	public static NPC Attach<T>(NPC owner, int number = 0) where T : BodyPart
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return null;
		var part = NPC.NewNPCDirect(owner.GetSource_FromAI(), owner.Center, ModContent.NPCType<T>(), owner.whoAmI, owner.whoAmI, owner.type, number);
		part.target = owner.target;
		return part;
	}

	public sealed override void AI()
	{
		if (Owner is not NPC owner)
		{
			(NPC.life, NPC.active) = (0, false);
			return;
		}
		NPC.realLife = SharesLife ? owner.whoAmI : -1;
		(NPC.target, NPC.velocity) = (owner.target, Vector2.Zero);
		NPC.Center = PlaceOn(owner);
		NPC.timeLeft = 600; // Stays as long as its owner.
		Act(owner);
	}

	public override bool CheckActive() => false;
	public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => SharesLife ? false : null;
}
