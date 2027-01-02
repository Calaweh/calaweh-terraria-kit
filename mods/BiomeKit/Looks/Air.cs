using System;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit.Looks;

/// <summary>The light and what floats in the air, for the player of this computer. Everything else is done by the game with <see cref="BiomeScene"/>.</summary>
public sealed class Air : ModSystem
{
	private Vector3 tint = Vector3.One;
	private float due;

	/// <summary>The biome whose look counts, or null. A covered one never does.</summary>
	public static Biome Best(Reading reading)
	{
		(Biome best, float weight) = (null, 0);
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			var biome = (Biome)one;
			if (reading.Active(biome) <= 0 || biome.Look == null)
				continue;
			float now = (int)biome.Look.Priority * 2 + WeightOf(biome, reading);
			if (now > weight)
				(best, weight) = (biome, now);
		}
		return best;
	}

	/// <summary>From 0 to 1. A layer is above the whole biome.</summary>
	public static float WeightOf(Biome biome, Reading reading) => reading.Active(biome) / 2 + (biome is Layer ? 0.5f : 0);

	/// <summary>What the daylight is multiplied with.</summary>
	internal static Vector3 LightOf(Biome biome, float strength) => biome?.Look == null ? Vector3.One : Vector3.Lerp(Vector3.One, biome.Look.Light.ToVector3(), strength);

	public override void PostUpdateDusts()
	{
		if (Main.dedServ || Main.gameMenu)
			return;
		Reading here = Main.LocalPlayer.Biomes();
		Biome best = Best(here);
		float strength = here.Active(best);
		tint = Vector3.Lerp(tint, LightOf(best, strength), 0.03f);
		if (best == null || best.Look.Air.Count == 0)
			return;
		float sum = 0;
		foreach (Mote mote in best.Look.Air)
			sum += mote.PerSecond;
		due = Math.Min(due + Math.Min(sum, Mote.Most) * strength * Main.gfxQuality / 60, 3);
		for (; due >= 1; due--)
			Float(best.Look, Main.rand.NextFloat(sum));
	}

	private static void Float(Look look, float chosen)
	{
		foreach (Mote mote in look.Air)
		{
			if ((chosen -= mote.PerSecond) > 0)
				continue;
			Vector2 at = Main.screenPosition + new Vector2(Main.rand.Next(Main.screenWidth), Main.rand.Next(Main.screenHeight));
			if (!WorldGen.InWorld((int)at.X / 16, (int)at.Y / 16) || WorldGen.SolidTile((int)at.X / 16, (int)at.Y / 16))
				return;
			Dust dust = Dust.NewDustPerfect(at, mote.Dust, mote.Drift + new Vector2(Main.windSpeedCurrent, 0), mote.Alpha, mote.Color, mote.Scale);
			dust.noGravity = !mote.Falls;
			return;
		}
	}

	public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
	{
		if (Main.gameMenu || Vector3.DistanceSquared(tint, Vector3.One) < 0.0001f)
			return;
		tileColor = new Color(tileColor.ToVector3() * tint) { A = tileColor.A };
		backgroundColor = new Color(backgroundColor.ToVector3() * tint) { A = backgroundColor.A };
	}

	public override void ClearWorld() => (tint, due) = (Vector3.One, 0);
}
