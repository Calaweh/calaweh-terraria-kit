using System;
using System.Collections.Generic;
using Infuser.Core;
using Infuser.Medicine;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Chair;

/// <summary>Draws the chairs: machines and back behind the player, clamps and needle in front. A chair unfolds and folds by itself.</summary>
[Autoload(Side = ModSide.Client)]
public class ChairView : ModSystem
{
	private const int FrameWidth = 88, FrameHeight = 68, Columns = 8, Scale = 2;
	private const int Above = 54, Beside = 72; // How far the picture reaches over the tiles, up and to the back. In pixels of the game.
	private const int OpenPictures = 10, Idle = 10, Empty = 59, Loop = 8, LoopTicks = 6;

	// How far a chair is unfolded, in updates. Folded chairs are not in here.
	private static readonly Dictionary<Point, int> unfolded = new();
	private static readonly Dictionary<Point, Sitter> sitters = new();
	private static readonly List<Point> seen = new(); // Drawn in this picture so far.

	public override void Load() => On_Main.DrawPlayers_BehindNPCs += DrawAroundPlayers;

	public override void OnWorldUnload()
	{
		unfolded.Clear();
		sitters.Clear();
	}

	public override void PostUpdatePlayers()
	{
		sitters.Clear();
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.GetModPlayer<Sitter>() is { Seat: Point corner } sitter)
			{
				sitters[corner] = sitter;
				unfolded.TryAdd(corner, 0);
			}
		}
		foreach ((Point corner, int time) in unfolded)
		{
			int now = time + (sitters.ContainsKey(corner) ? 1 : -1);
			if (now <= 0)
				unfolded.Remove(corner); // Allowed during foreach in .NET.
			else
				unfolded[corner] = Math.Min(now, Sitter.OpeningTime);
		}
	}

	private static (int Main, int Light, int Far, Drug Drug) Look(Point corner)
	{
		sitters.TryGetValue(corner, out Sitter sitter);
		int loop = (int)(Main.GameUpdateCount / LoopTicks % Loop);
		int open = unfolded.GetValueOrDefault(corner);
		Drug drug = sitter?.Drug ?? ModContent.GetInstance<Adrenaline>();
		if (sitter != null && sitter.Injection.Stage != Stage.None)
			return (sitter.Injection.Frame, sitter.Injection.LightFrame, Loop * (sitter.Injection.LightFrame >= 0 ? 2 : 1) + loop, drug);
		if (open == 0)
			return (Empty + loop, -1, loop, drug);
		return (open < Sitter.OpeningTime ? open * OpenPictures / Sitter.OpeningTime : Idle + loop, -1, Loop + loop, drug);
	}

	private static void Draw(SpriteBatch batch, Point corner, string layer, int frame, Drug drug, Color color)
	{
		bool right = ChairTile.Facing(corner) == 1;
		// Mirrored around the middle of the tiles.
		int left = corner.X * 16 - (right ? Beside : FrameWidth * Scale - Beside - ChairTile.Width * 16);
		Vector2 place = new Vector2(left, corner.Y * 16 - Above) - Main.screenPosition.Floor();
		var source = new Rectangle(frame % Columns * FrameWidth, frame / Columns * FrameHeight, FrameWidth, FrameHeight);
		batch.Draw(Pictures.Get(layer, ChairTile.Grade(corner), drug), place, source, color, 0, Vector2.Zero, Scale, right ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
	}

	private static Color LightAt(Point corner) => Lighting.GetColor(corner.X + 2, corner.Y + 2);

	internal static void DrawBehind(Point corner, SpriteBatch batch)
	{
		seen.Add(corner);
		var look = Look(corner);
		// Large pixels need sharp edges.
		batch.End();
		batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
		Draw(batch, corner, "Far", look.Far, look.Drug, LightAt(corner));
		Draw(batch, corner, "Back", look.Main, look.Drug, LightAt(corner));
		batch.End();
		batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
	}

	/// <summary>Sitting players are drawn here, and no batch is open.</summary>
	private static void DrawAroundPlayers(On_Main.orig_DrawPlayers_BehindNPCs original, Main self)
	{
		original(self);
		if (seen.Count == 0)
			return;
		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.Transform);
		foreach (Point corner in seen)
		{
			if (ChairTile.CornerAt(corner.X, corner.Y) != corner) // Taken away since the tiles were drawn.
				continue;
			var look = Look(corner);
			Draw(Main.spriteBatch, corner, "Front", look.Main, look.Drug, LightAt(corner));
			if (look.Light < 0)
				continue;
			Draw(Main.spriteBatch, corner, "Light", look.Light, look.Drug, Color.White);
			if (sitters.TryGetValue(corner, out Sitter sitter))
				Effects.DrawGlow(Main.spriteBatch, sitter);
		}
		Main.spriteBatch.End();
		seen.Clear();
	}
}
