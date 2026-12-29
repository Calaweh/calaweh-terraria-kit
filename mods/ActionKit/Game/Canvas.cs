using System;
using System.Collections.Generic;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>
/// A picture of half the size of the screen that is enlarged when it is drawn, so that turned, stretched and glowing things have pixels as large as those of the game.
/// Whatever is on it is shown until the next update. While nothing is on it, it takes no time and no memory.
/// </summary>
public class Canvas : ModSystem
{
	/// <summary>So many trails and pictures are there at once at most.</summary>
	public const int MostTrails = 100, MostPictures = 200;

	private const int Pixel = 2, Margin = 64; // How large a pixel is; pixels around the screen, because the camera moves between drawing and showing.
	private const int KeepFor = 600; // Updates without anything on it, until the memory is given back.

	private static readonly List<Trail> trails = new(), left = new();
	private static readonly List<Action<SpriteBatch>> pictures = new();
	private static readonly Ribbon.Cut[] cuts = new Ribbon.Cut[Ribbon.CutsFor(Trail.Longest)];
	private static VertexPositionColor[] corners;
	private static readonly List<(int From, int Count)> strips = new();

	private static RenderTarget2D target;
	private static BasicEffect effect;
	private static Vector2 corner; // Of the world, in the upper left of the canvas.
	private static bool isDrawn;
	private static int unused;

	/// <summary>How much is on it now.</summary>
	public static int Trails => trails.Count + left.Count;

	/// <inheritdoc cref="Trails"/>
	public static int Pictures => pictures.Count;

	private static bool Works(Vector2 at) => ActionEffects.Choice.Canvas && Effects.Seen(at);

	/// <summary>Draws anything until the next update. The places are those of the world, not of the screen.</summary>
	/// <param name="at">About where it is. Nothing is drawn out of sight.</param>
	/// <param name="draw">The batch has begun already, and may be begun anew with other settings only with the same matrix.</param>
	/// <returns>False when it is not drawn: out of sight, too many at once, or switched off.</returns>
	public static bool Paint(Vector2 at, Action<SpriteBatch> draw)
	{
		if (pictures.Count >= MostPictures || !Works(at))
			return false;
		pictures.Add(draw);
		return true;
	}

	internal static bool Show(Trail trail)
	{
		if (Trails >= MostTrails || !Works(trail.Head))
			return false;
		trails.Add(trail);
		return true;
	}

	internal static bool Keep(Trail trail)
	{
		if (Trails >= MostTrails || !Works(trail.Head))
			return false;
		trails.Remove(trail); // Not twice in this update.
		left.Add(trail);
		return true;
	}

	/// <summary>Before anything moves: what was shown in the last update is over.</summary>
	public override void PreUpdateEntities() => Advance();

	internal static void Advance()
	{
		trails.Clear();
		pictures.Clear();
		for (int i = left.Count - 1; i >= 0; i--)
		{
			if (!left[i].Shorten())
				left.RemoveAt(i);
		}
	}

	/// <summary>The corners of all trails, seen from this place.</summary>
	/// <returns>How many.</returns>
	internal static int Shape(Vector2 from)
	{
		strips.Clear();
		int count = 0;
		if (Trails == 0)
			return 0;
		corners ??= new VertexPositionColor[MostTrails * cuts.Length * 2];
		for (int list = 0; list < 2; list++)
		{
			foreach (Trail trail in list == 0 ? trails : left)
			{
				int made = trail.Build(cuts), first = count;
				for (int i = 0; i < made; i++)
				{
					ref readonly Ribbon.Cut cut = ref cuts[i];
					Color color = trail.ColorAt(cut.Along);
					ref VertexPositionColor one = ref corners[count++], other = ref corners[count++];
					(one.Position.X, one.Position.Y, one.Color) = (cut.Left.X - from.X, cut.Left.Y - from.Y, color);
					(other.Position.X, other.Position.Y, other.Color) = (cut.Right.X - from.X, cut.Right.Y - from.Y, color);
				}
				if (made > 0)
					strips.Add((first, made));
			}
		}
		return count;
	}

	public override void Load()
	{
		if (!Main.dedServ)
			Main.OnPreDraw += Render;
	}

	private static void Render(GameTime time)
	{
		isDrawn = false;
		if (Main.gameMenu || Trails + Pictures == 0)
		{
			if (target != null && ++unused > KeepFor)
				Release();
			return;
		}
		unused = 0;
		GraphicsDevice device = Main.instance.GraphicsDevice;
		int width = (Main.screenWidth + 2 * Margin) / Pixel, height = (Main.screenHeight + 2 * Margin) / Pixel;
		if (target == null || target.IsDisposed || target.Width != width || target.Height != height)
		{
			target?.Dispose();
			target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
		}
		// Always on the same pixels of the world, so that nothing trembles when the camera moves.
		corner = new Vector2(MathF.Floor(Main.screenPosition.X / Pixel) * Pixel - Margin, MathF.Floor(Main.screenPosition.Y / Pixel) * Pixel - Margin);

		device.SetRenderTarget(target);
		device.Clear(Color.Transparent);
		try
		{
			DrawTrails(device, width * Pixel, height * Pixel);
			if (pictures.Count > 0)
			{
				Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateTranslation(-corner.X, -corner.Y, 0) * Matrix.CreateScale(1f / Pixel));
				foreach (Action<SpriteBatch> draw in pictures)
					draw(Main.spriteBatch);
				Main.spriteBatch.End();
			}
			isDrawn = true;
		}
		finally
		{
			device.SetRenderTarget(null);
		}
	}

	private static void DrawTrails(GraphicsDevice device, int width, int height)
	{
		if (Shape(corner) == 0)
			return;
		effect ??= new BasicEffect(device) { VertexColorEnabled = true };
		effect.Projection = Matrix.CreateOrthographicOffCenter(0, width, height, 0, -1, 1);
		(device.BlendState, device.RasterizerState, device.DepthStencilState) = (BlendState.AlphaBlend, RasterizerState.CullNone, DepthStencilState.None);
		foreach (EffectPass pass in effect.CurrentTechnique.Passes)
		{
			pass.Apply();
			foreach ((int from, int count) in strips)
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, corners, from, count * 2 - 2);
		}
	}

	/// <summary>Called by <see cref="Effects"/> in front of players and monsters.</summary>
	internal static void DrawOnScreen()
	{
		if (!isDrawn || target == null || target.IsDisposed)
			return;
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		Main.spriteBatch.Draw(target, corner - Main.screenPosition, null, Color.White, 0, Vector2.Zero, Pixel, SpriteEffects.None, 0);
		Main.spriteBatch.End();
	}

	private static void Release()
	{
		target?.Dispose();
		effect?.Dispose();
		(target, effect, corners, isDrawn) = (null, null, null, false);
	}

	internal static void Clear()
	{
		trails.Clear();
		left.Clear();
		pictures.Clear();
	}

	public override void ClearWorld() => Clear();

	public override void Unload()
	{
		Clear();
		if (Main.dedServ)
			return;
		Main.OnPreDraw -= Render;
		Main.QueueMainThreadAction(Release);
	}
}
