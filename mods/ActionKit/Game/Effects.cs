using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.Graphics.CameraModifiers;
using Terraria.Graphics.Renderers;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>
/// The ready-made effects and the particles of the game, with limits, for moves and attacks.
/// Everything happens on the computer of each player and nothing is sent: call it where every computer runs the same move.
/// Nothing is made out of sight, and the server does nothing.
/// </summary>
public class Effects : ModSystem
{
	/// <summary>So many sparks are there at once at most, and so many ready-made effects begin in one update.</summary>
	public const int MostSparks = 600, MostReady = 8;

	private const int Margin = 320; // Pixels around the screen in which something may still be seen.

	internal static bool Shows = !Main.dedServ; // The tests look at it on a server.

	private static readonly ParticleRenderer sparks = new();
	private static ParticlePool<PrettySparkleParticle> pool;
	private static uint update;
	private static int ready;
	private static float owed; // Parts of a spark, when only some of them are shown.

	/// <summary>How many sparks there are now.</summary>
	public static int Sparks => sparks.Particles.Count;

	/// <summary>One of the effects that the game has made, such as the light of a sword. See <see cref="ParticleOrchestraType"/>.</summary>
	/// <returns>False when it is not made: out of sight, too many at once, or switched off.</returns>
	public static bool Ready(ParticleOrchestraType type, Vector2 at, Vector2 movement = default)
	{
		if (!Seen(at) || ActionEffects.Choice.Amount == 0)
			return false;
		if (update != Main.GameUpdateCount)
			(update, ready) = (Main.GameUpdateCount, 0);
		if (ready >= MostReady)
			return false;
		ready++;
		ParticleOrchestrator.SpawnParticlesDirect(type, new ParticleOrchestraSettings { PositionInWorld = at, MovementVector = movement, IndexOfPlayerWhoInvokedThis = (byte)Main.myPlayer });
		return true;
	}

	/// <summary>Bright stars that fly apart and fade.</summary>
	/// <returns>How many were made. Fewer than asked for when there are too many, or when the player wants fewer.</returns>
	public static int Spark(Vector2 at, Color color, int count = 1, float speed = 3, float size = 1, int updates = 30)
	{
		if (!Seen(at) || count <= 0)
			return 0;
		owed += count * ActionEffects.Choice.Amount / 100f;
		int wanted = (int)owed;
		owed -= wanted;
		wanted = Math.Min(wanted, MostSparks - Sparks);
		pool ??= new ParticlePool<PrettySparkleParticle>(MostSparks, () => new PrettySparkleParticle());
		for (int i = 0; i < wanted; i++)
		{
			PrettySparkleParticle spark = pool.RequestParticle();
			spark.LocalPosition = at;
			spark.Velocity = Main.rand.NextVector2Circular(speed, speed);
			spark.AccelerationPerFrame = -spark.Velocity / Math.Max(1, updates);
			spark.Rotation = MathHelper.PiOver2;
			spark.Scale = new Vector2(2, 1) * size;
			spark.ColorTint = color;
			spark.TimeToLive = spark.FadeOutEnd = updates;
			spark.FadeInEnd = spark.FadeOutStart = updates / 2f;
			sparks.Add(spark);
		}
		return Math.Max(0, wanted);
	}

	/// <summary>A short shake of the picture, unless the player has switched it off.</summary>
	/// <returns>False when it is not made.</returns>
	public static bool Shake(Vector2 at, float strength, int updates = 20)
	{
		if (!Seen(at) || !ActionEffects.Choice.Shakes)
			return false;
		Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Vector2.UnitY, strength, 8, updates, 1000, "ActionKit/Effects"));
		return true;
	}

	internal static bool Seen(Vector2 at) => Shows && at.X > Main.screenPosition.X - Margin && at.X < Main.screenPosition.X + Main.screenWidth + Margin
		&& at.Y > Main.screenPosition.Y - Margin && at.Y < Main.screenPosition.Y + Main.screenHeight + Margin;

	public override void Load()
	{
		if (!Main.dedServ)
			On_Main.DrawDust += Draw; // In front of players and monsters, like dust.
	}

	public override void PostUpdateDusts()
	{
		if (Sparks > 0)
			sparks.Update();
	}

	private static void Draw(On_Main.orig_DrawDust orig, Main main)
	{
		orig(main);
		Canvas.DrawOnScreen();
		if (Sparks == 0)
			return;
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		sparks.Settings.AnchorPosition = -Main.screenPosition;
		sparks.Draw(Main.spriteBatch);
		Main.spriteBatch.End();
	}

	internal static void Clear()
	{
		foreach (IParticle particle in sparks.Particles)
			(particle as IPooledParticle)?.RestInPool();
		sparks.Particles.Clear();
		(owed, ready) = (0, 0);
	}

	public override void ClearWorld() => Clear();

	public override void Unload()
	{
		Clear();
		pool = null;
	}
}
