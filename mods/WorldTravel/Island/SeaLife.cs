using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Island;

/// <summary>Fish and glowing jellyfish around the player. Only a picture on this computer: the server does no work for them.</summary>
[Autoload(Side = ModSide.Client)]
public class SeaLife : ModSystem
{
	private const int Most = 26, TriesPerUpdate = 3, FishKinds = 4, JellyKinds = 3;

	private static readonly Vector3[] Glow = { new(0.45f, 0.3f, 0.7f), new(0.7f, 0.3f, 0.45f), new(0.25f, 0.6f, 0.75f) };

	private sealed class Swimmer
	{
		public Vector2 Position, Velocity;
		public int Kind;
		public bool Jelly;
		public float Phase, Opacity;
	}

	private readonly List<Swimmer> swimmers = new();
	private Asset<Texture2D> fish, jelly;

	public override void Load()
	{
		fish = ModContent.Request<Texture2D>("WorldTravel/Island/Art/Fish");
		jelly = ModContent.Request<Texture2D>("WorldTravel/Island/Art/Jellyfish");
	}

	public override void ClearWorld() => swimmers.Clear();

	public override void PostUpdateEverything()
	{
		if (!SubworldSystem.IsActive<Island>())
			return;

		for (int i = 0; i < TriesPerUpdate && swimmers.Count < Most; i++)
			TryAdd();
		for (int i = swimmers.Count - 1; i >= 0; i--)
		{
			if (!Move(swimmers[i]))
				swimmers.RemoveAt(i);
		}
	}

	private void TryAdd()
	{
		Vector2 position = Main.screenPosition + new Vector2(Main.rand.NextFloat(-0.2f, 1.2f) * Main.screenWidth, Main.rand.NextFloat(-0.2f, 1.2f) * Main.screenHeight);
		if (!IsDeepWater(position))
			return;

		Tile tile = Main.tile[position.ToTileCoordinates()];
		bool isJelly = tile.WallType > WallID.None && Main.rand.NextBool(3);
		swimmers.Add(new Swimmer
		{
			Position = position,
			Velocity = isJelly ? Vector2.Zero : new Vector2(Main.rand.NextBool() ? 0.7f : -0.7f, 0) * Main.rand.NextFloat(0.6f, 1.5f),
			Kind = isJelly ? tile.WallType == Rocks.Reef.Wall.Type ? Main.rand.Next(2) : JellyKinds - 1 : Main.rand.Next(FishKinds),
			Jelly = isJelly,
			Phase = Main.rand.NextFloat(6.28f),
		});
	}

	private static bool Move(Swimmer swimmer)
	{
		swimmer.Phase += swimmer.Jelly ? 0.035f : 0.06f;
		swimmer.Opacity = MathHelper.Min(1, swimmer.Opacity + 0.02f);
		if (swimmer.Jelly)
		{
			float push = System.MathF.Sin(swimmer.Phase);
			swimmer.Velocity = new Vector2(System.MathF.Sin(swimmer.Phase * 0.31f) * 0.25f, push > 0 ? -push * 0.55f : 0.33f);
		}
		else
			swimmer.Velocity.Y = System.MathF.Sin(swimmer.Phase) * 0.18f;

		Vector2 next = swimmer.Position + swimmer.Velocity;
		if (IsDeepWater(next + new Vector2(System.Math.Sign(swimmer.Velocity.X) * 12, 0)))
			swimmer.Position = next;
		else
			swimmer.Velocity.X *= -1;

		if (swimmer.Jelly)
			Lighting.AddLight(swimmer.Position, Glow[swimmer.Kind] * swimmer.Opacity);
		Vector2 fromCenter = swimmer.Position - Main.screenPosition - new Vector2(Main.screenWidth, Main.screenHeight) / 2;
		return System.Math.Abs(fromCenter.X) < Main.screenWidth * 0.8f && System.Math.Abs(fromCenter.Y) < Main.screenHeight * 0.8f;
	}

	private static bool IsDeepWater(Vector2 position)
	{
		Point place = position.ToTileCoordinates();
		if (!WorldGen.InWorld(place.X, place.Y, 10))
			return false;
		Tile tile = Main.tile[place], above = Main.tile[place.X, place.Y - 1];
		return IsOpenWater(tile) && IsOpenWater(above);
	}

	private static bool IsOpenWater(Tile tile) => tile.LiquidAmount > 200 && tile.LiquidType == LiquidID.Water && !(tile.HasTile && Main.tileSolid[tile.TileType]);

	public override void PostDrawTiles()
	{
		if (swimmers.Count == 0 || !SubworldSystem.IsActive<Island>())
			return;

		Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		foreach (Swimmer swimmer in swimmers)
		{
			Texture2D texture = swimmer.Jelly ? jelly.Value : fish.Value;
			int width = texture.Width / (swimmer.Jelly ? JellyKinds : FishKinds);
			var source = new Rectangle(swimmer.Kind * width, 0, width, texture.Height);
			Color color = Lighting.GetColor(swimmer.Position.ToTileCoordinates());
			if (swimmer.Jelly)
				color = Color.Lerp(color, Color.White, 0.6f);
			var scale = swimmer.Jelly ? new Vector2(1 + System.MathF.Sin(swimmer.Phase) * 0.08f, 1 - System.MathF.Sin(swimmer.Phase) * 0.08f) : Vector2.One;
			SpriteEffects turned = swimmer.Velocity.X > 0 && !swimmer.Jelly ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
			Main.spriteBatch.Draw(texture, swimmer.Position - Main.screenPosition, source, color * swimmer.Opacity, 0, source.Size() / 2, scale, turned, 0);
		}
		Main.spriteBatch.End();
	}
}
