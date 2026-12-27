using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>Shows players where something will hit. Call it in every update of the windup; it is only visible for that update.</summary>
public sealed class Warnings : ModSystem
{
	private static readonly List<(Vector2 From, Vector2 To, float Width, float Progress, Color Color)> all = new();
	private static readonly Color usual = new(255, 70, 50);

	/// <param name="progress">From 0 to 1: it becomes brighter until the strike.</param>
	public static void Line(Vector2 from, Vector2 to, float width, float progress, Color? color = null)
	{
		if (!Main.dedServ)
			all.Add((from, to, width, MathHelper.Clamp(progress, 0, 1), color ?? usual));
	}

	public static void Area(Rectangle area, float progress, Color? color = null) => Line(new Vector2(area.Left, area.Center.Y), new Vector2(area.Right, area.Center.Y), area.Height, progress, color);

	public override void PreUpdateNPCs() => all.Clear();

	public override void PostDrawTiles()
	{
		if (all.Count == 0)
			return;
		SpriteBatch batch = Main.spriteBatch;
		batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		foreach ((Vector2 from, Vector2 to, float width, float progress, Color color) in all)
		{
			float angle = (to - from).ToRotation(), length = Vector2.Distance(from, to);
			var pixel = new Rectangle(0, 0, 1, 1);
			void Bar(float wide, float strength) => batch.Draw(TextureAssets.MagicPixel.Value, from - Main.screenPosition, pixel, color * strength, angle, new Vector2(0, 0.5f), new Vector2(length, wide), SpriteEffects.None, 0);
			Bar(width, 0.12f + 0.1f * progress);
			Bar(width * progress, 0.15f + 0.2f * progress); // Grows until it fills all.
		}
		batch.End();
	}
}
