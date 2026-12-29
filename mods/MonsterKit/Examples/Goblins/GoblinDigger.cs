using System;
using System.Collections.Generic;
using ActionKit.Core;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonsterKit.Core;
using MonsterKit.Game;
using PathKit.Game;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Timing = ActionKit.Core.Timing;

namespace MonsterKit.Examples.Goblins;

/// <summary>Digs its way to the player with a pickaxe, and strikes with it. Only exists together with ActionKit, which MonsterKit does not need otherwise.</summary>
[ExtendsFromMod("ActionKit")]
public class GoblinDigger() : ExampleMonster(NPCID.GoblinWarrior), IActor
{
	// The pictures, in the order in which art/scripts/goblin_digger.py draws them.
	private const int WalkStart = 1, WalkFrames = 6, InAir = 7, Swinging = 8, Arms = 11, AllFrames = 14;
	private const float StepLength = 9; // Pixels on the ground for each picture.

	/// <summary>As strong as a Nightmare Pickaxe: all ground before hard mode, but no cobalt.</summary>
	public static readonly Breaker Pick = new(Power: 65) { Pace = 16 };

	private static readonly MonsterTraits Alone = new();
	private static IReadOnlyList<Stage<NPC>> stages;

	// The middle of the body and the soles, in a picture that faces left.
	private static readonly Vector2 Feet = new(49, 74);

	/// <summary>On its back while it walks. It swings it like a player.</summary>
	private const int Tool = ItemID.IronPickaxe;
	private const float TurnOnBack = -1.1f;
	private static readonly Vector2 OnBack = new(-4, 14);

	private bool isDigging;
	private float? swing; // How far, or null while the pickaxe is on the back.

	public override MonsterTraits Traits => Alone;
	protected override bool IsInBestiary => true;
	public override string Texture => "MonsterKit/Examples/Goblins/GoblinDigger";
	IReadOnlyList<Stage<NPC>> IActor.Stages => stages;

	public override void SetStaticDefaults()
	{
		Main.npcFrameCount[Type] = AllFrames;
		stages = new Stage<NPC>[] { new(new Option<NPC>(ModContent.GetInstance<PickSwing>(), When: PickSwing.IsInReach)) { Pause = 30 } };
	}

	public override void Unload() => stages = null;

	public override void SetDefaults()
	{
		base.SetDefaults();
		(NPC.width, NPC.height, NPC.lifeMax, NPC.defense) = (18, 40, 90, 6);
		NPC.noGravity = NPC.noTileCollide = false;
		AnimationType = NPCID.None;
	}

	public override void AI()
	{
		Lighting.AddLight(NPC.Top, 0.5f, 0.34f, 0.12f); // The candle on the helmet.
		isDigging = false;
		if (Actor.Of(NPC).Current != null)
		{
			NPC.velocity.X *= 0.8f;
			return;
		}
		if (!Breaking.Dig(NPC, Pick) || NPC.velocity.Y != 0)
		{
			Movement.Walk(NPC, maxSpeed: 2.2f, acceleration: 0.12f);
			return;
		}
		isDigging = true;
		NPC.velocity.X *= 0.7f;
		if (Walker.Of(NPC).InTheWay(NPC) is Point tile && Math.Abs(tile.X * 16 + 8 - NPC.Center.X) > 8)
			NPC.direction = NPC.spriteDirection = Math.Sign(tile.X * 16 + 8 - NPC.Center.X);
	}

	public override void FindFrame(int frameHeight)
	{
		int frame;
		swing = NPC.IsABestiaryIconDummy ? null
			: Actor.Of(NPC).Current is { Move: PickSwing } blow ? PickSwing.ProgressOf(blow)
			: isDigging ? (Main.GameUpdateCount + (uint)NPC.whoAmI + Pick.Pace * 0.8f) % Pick.Pace / Pick.Pace // The blow falls at 0, and then the pickaxe is almost down.
			: null;
		if (swing is float progress)
			frame = Swinging + ToolInHand.ArmFor(progress);
		else if (NPC.velocity.Y != 0)
			frame = InAir;
		else if (Math.Abs(NPC.velocity.X) < 0.2f && !NPC.IsABestiaryIconDummy)
			frame = 0;
		else
		{
			NPC.frameCounter += NPC.IsABestiaryIconDummy ? 1.5 : Math.Abs(NPC.velocity.X);
			frame = WalkStart + (int)(NPC.frameCounter / StepLength) % WalkFrames;
		}
		NPC.frame.Y = frame * frameHeight;
	}

	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		Texture2D texture = TextureAssets.Npc[Type].Value;
		bool right = NPC.spriteDirection > 0;
		Vector2 origin = right ? new Vector2(texture.Width - Feet.X, Feet.Y) : Feet;
		void Part(Rectangle source) => spriteBatch.Draw(texture, NPC.Bottom - screenPos + new Vector2(0, NPC.gfxOffY), source, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, right ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
		if (swing == null)
			ToolInHand.DrawOnBack(spriteBatch, NPC, screenPos, drawColor, Tool, OnBack, TurnOnBack);
		Part(NPC.frame);
		if (swing is float progress)
		{
			ToolInHand.Draw(spriteBatch, NPC, screenPos, drawColor, Tool, progress);
			Part(NPC.frame with { Y = (Arms + ToolInHand.ArmFor(progress)) * NPC.frame.Height });
		}
		return false;
	}

	/// <summary>Lifts the pickaxe over the head, and strikes whoever is in front.</summary>
	[ExtendsFromMod("ActionKit")]
	public class PickSwing : MonsterMove
	{
		private const int Damage = 22, Reach = 50;

		public override Timing TimingFor(NPC body) => new(Windup: 24, Strike: 8, Recover: 18);

		public static bool IsInReach(NPC npc) => npc.velocity.Y == 0 && npc.HasValidTarget && Main.player[npc.target] is Player player
			&& Math.Abs(player.Center.X - npc.Center.X) < Reach && Math.Abs(player.Center.Y - npc.Center.Y) < 40 && Collision.CanHitLine(npc.Center, 1, 1, player.Center, 1, 1);

		/// <summary>Lifted first, so that one sees it coming, then down in one go.</summary>
		public static float? ProgressOf(Run<NPC> run) => run.Phase switch
		{
			Phase.Windup => 0,
			Phase.Strike => run.Progress * 0.8f,
			_ => run.Progress < 0.5f ? 0.8f + run.Progress * 0.4f : null,
		};

		public override void Enter(Run<NPC> run, Phase phase)
		{
			NPC npc = run.Body;
			if (phase == Phase.Windup)
				npc.direction = npc.spriteDirection = run.Aim.X >= npc.Center.X ? 1 : -1;
			if (phase == Phase.Strike)
				SoundEngine.PlaySound(SoundID.Item1, npc.Center);
		}

		public override void Update(Run<NPC> run)
		{
			if (run.Phase == Phase.Strike)
				Hits.OnPlayers(run, Hits.InFront(run.Body, Reach, 56), Damage);
		}
	}
}
