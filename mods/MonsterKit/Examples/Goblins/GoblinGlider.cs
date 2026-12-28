using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonsterKit.Core;
using MonsterKit.Game;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples.Goblins;

/// <summary>Circles above the player on patched wings and dives when the others are ready.</summary>
public class GoblinGlider() : ExampleMonster(NPCID.Harpy)
{
	// The pictures, in the order in which art/scripts/goblin.py draws them.
	private const int HoverFrames = 6, WindupStart = 6, WindupFrames = 4, DiveStart = 10, DiveFrames = 3, RecoverStart = 13, RecoverFrames = 3, WindupArms = 16, DiveArms = 20, AllFrames = 23;
	private const int HoverTime = 5, WindupTime = 7, DiveTime = 3, RecoverTime = 7; // Updates for each picture.
	private const int DiveDuration = 38, TrailLength = 6, SwingStart = 6, SwingTime = 24;
	private const float StopsAt = 0.75f; // The sword points ahead, not down.
	private const float DrawnDiveAngle = MathHelper.Pi / 6; // The diving pictures already point this far down.

	// The middle of the body in a picture that faces left.
	private static readonly Vector2 Body = new(32, 43);

	/// <summary>Swung like a player does. The numbers are the pitch in degrees and the bob of the windup in goblin.py.</summary>
	private const int Weapon = ItemID.IronBroadsword;
	private static readonly Vector2 Hand = new(6, 11);
	private static readonly (float Pitch, float Bob)[] Windup = { (2, -1), (-12, -2), (-20, -3), (-22, -3) };

	private static Brain brain;
	private static readonly MonsterTraits Alone = new()
	{
		Attack = new Dive(speed: 13, DiveDuration),
		Tactic = new Tactic(new Timing(), new Station(-170, -230)),
		Together = new Together(GoblinTeam.Raid, GoblinTeam.Glider) { Flock = new FlockRules(), Brain = () => brain },
	};
	public override MonsterTraits Traits => Alone;
	public override string Texture => "MonsterKit/Examples/Goblins/GoblinGlider";

	private CoordinatedNPC Coordinated => NPC.GetGlobalNPC<CoordinatedNPC>();
	private bool IsDiving => Coordinated.Order.Role == Role.Strike && Coordinated.OrderAge <= DiveDuration;

	// Trained for the speed and acceleration in AI, see MonsterKit.Training.
	public override void Load() => brain = Brain.FromBytes(Mod.GetFileBytes("Assets/glider.weights"));
	public override void Unload() => brain = null;

	public override void SetStaticDefaults()
	{
		Main.npcFrameCount[Type] = AllFrames;
		NPCID.Sets.TrailCacheLength[Type] = TrailLength;
		NPCID.Sets.TrailingMode[Type] = 0; // Remembers the position.
	}

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.width = 34;
		NPC.height = 28;
		AnimationType = NPCID.None;
	}

	public override void AI()
	{
		Movement.Fly(NPC, maxSpeed: 7, acceleration: 0.3f);
	}

	public override void FindFrame(int frameHeight)
	{
		int age = System.Math.Max(0, Coordinated.OrderAge);
		int frame = (int)(++NPC.frameCounter / HoverTime) % HoverFrames;
		if (Coordinated.Order.Role == Role.Windup)
			frame = WindupStart + System.Math.Min(age / WindupTime, WindupFrames - 1);
		else if (IsDiving)
			frame = DiveStart + age / DiveTime % DiveFrames;
		else if (Coordinated.Order.Role == Role.Strike && (age - DiveDuration - 1) / RecoverTime < RecoverFrames)
			frame = RecoverStart + (age - DiveDuration - 1) / RecoverTime;
		NPC.frame.Y = frame * frameHeight;

		float forward = NPC.velocity.X * NPC.spriteDirection;
		float wanted = IsDiving && NPC.velocity.LengthSquared() > 1
			? MathHelper.WrapAngle(NPC.velocity.ToRotation() - (NPC.spriteDirection > 0 ? DrawnDiveAngle : MathHelper.Pi - DrawnDiveAngle))
			: MathHelper.Clamp(forward * 0.03f, -0.25f, 0.25f) * NPC.spriteDirection;
		NPC.rotation = NPC.rotation.AngleLerp(wanted, IsDiving ? 0.6f : 0.15f);
	}

	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		Texture2D texture = TextureAssets.Npc[Type].Value;
		bool right = NPC.spriteDirection > 0;
		Vector2 origin = right ? new Vector2(texture.Width - Body.X, Body.Y) : Body;
		SpriteEffects effects = right ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
		Vector2 middle = NPC.Size / 2 - screenPos + new Vector2(0, NPC.gfxOffY);
		if (IsDiving && !NPC.IsABestiaryIconDummy)
		{
			for (int i = NPC.oldPos.Length - 1; i > 0; i--)
			{
				Color shadow = NPC.GetAlpha(drawColor) * (0.45f * (1 - i / (float)NPC.oldPos.Length));
				if (NPC.oldPos[i] != Vector2.Zero)
					spriteBatch.Draw(texture, NPC.oldPos[i] + middle, NPC.frame, shadow, NPC.rotation, origin, NPC.scale, effects, 0);
			}
		}
		void Part(Rectangle source) => spriteBatch.Draw(texture, NPC.position + middle, source, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, effects, 0);
		Part(NPC.frame);
		int number = NPC.frame.Y / NPC.frame.Height;
		if (number is >= WindupStart and < WindupStart + WindupFrames) // Lifted while it aims.
		{
			(float pitch, float bob) = Windup[number - WindupStart];
			ToolInHand.Draw(spriteBatch, NPC, screenPos, drawColor, Weapon, 0, Hand + new Vector2(0, bob * 1.2f), MathHelper.ToRadians(pitch));
			Part(NPC.frame with { Y = (WindupArms + number - WindupStart) * NPC.frame.Height });
		}
		else if (number is >= DiveStart and < DiveStart + DiveFrames) // Comes down on the way.
		{
			float progress = MathHelper.Clamp((Coordinated.OrderAge - SwingStart) / (float)SwingTime, 0, StopsAt);
			ToolInHand.Draw(spriteBatch, NPC, screenPos, drawColor, Weapon, progress, Hand, DrawnDiveAngle);
			Part(NPC.frame with { Y = (DiveArms + ToolInHand.ArmFor(progress)) * NPC.frame.Height });
		}
		return false;
	}
}
