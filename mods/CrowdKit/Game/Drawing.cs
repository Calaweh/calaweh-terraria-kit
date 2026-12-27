using System.Collections.Generic;
using CrowdKit.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace CrowdKit.Game;

/// <summary>Draws those on the screen with the pictures of the real NPCs, one kind after the other, so that the graphics card changes the picture only a few times.</summary>
internal sealed class Drawing : ModSystem
{
	private const int StepLength = 7; // Pixels of walking for each picture.
	private const int MostDust = 40; // In one update.

	private static readonly List<int> seen = new();
	private static uint lastDust;
	private static int dust;

	public override void PostDrawTiles()
	{
		Herd herd = Crowds.Herd;
		if (herd == null || herd.Alive == 0)
			return;
		herd.Find(Main.screenPosition.X - 60, Main.screenPosition.Y - 20, Main.screenPosition.X + Main.screenWidth + 60, Main.screenPosition.Y + Main.screenHeight + 80, seen);
		if (seen.Count == 0)
			return;
		seen.Sort((a, b) => herd.BandOf(a).Kind != herd.BandOf(b).Kind ? herd.BandOf(a).Kind.CompareTo(herd.BandOf(b).Kind) : a.CompareTo(b));
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (int i in seen)
		{
			Kind kind = Kind.Of(herd.BandOf(i).Kind);
			Main.instance.LoadNPC(kind.Type);
			Texture2D sheet = TextureAssets.Npc[kind.Type].Value;
			int height = sheet.Height / Main.npcFrameCount[kind.Type], picture = kind.Walk.First + (int)(herd.Walked[i] / StepLength) % kind.Walk.Count;
			var frame = new Rectangle(0, picture * height, sheet.Width, height - 2);
			Color light = Lighting.GetColor((int)herd.X[i] / 16, (int)(herd.Y[i] - kind.Height / 2) / 16);
			var feet = new Vector2(herd.X[i], herd.Y[i] + 4) - Main.screenPosition;
			Main.spriteBatch.Draw(sheet, new Vector2((int)feet.X, (int)feet.Y), frame, light, 0, new Vector2(sheet.Width / 2, height - 2), 1, herd.Direction[i] > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
		}
		Main.spriteBatch.End();
	}

	/// <summary>A little blood. Not for all when hundreds die at once.</summary>
	public static void Die(int type, Vector2 feet)
	{
		if (Main.dedServ || Vector2.DistanceSquared(feet, Main.LocalPlayer.Center) > 1500 * 1500)
			return;
		if (lastDust != Main.GameUpdateCount)
			(lastDust, dust) = (Main.GameUpdateCount, 0);
		for (int i = 0; i < 6 && dust++ < MostDust; i++)
			Dust.NewDust(feet - new Vector2(10, 40), 20, 40, DustID.Blood, Main.rand.NextFloat(-2, 2), -1.5f);
		if (dust <= 6 && ContentSamples.NpcsByNetId[type].DeathSound is { } sound)
			Terraria.Audio.SoundEngine.PlaySound(sound, feet);
	}

	public override void Unload() => Kind.Forget();
}
