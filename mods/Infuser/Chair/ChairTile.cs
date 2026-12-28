using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.Drawing;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace Infuser.Chair;

/// <summary>
/// The chair. Its grade and the side it faces are stored in the tile frame, so the game itself saves them and sends them to others.
/// <see cref="ChairView"/> draws it.
/// </summary>
public class ChairTile : ModTile
{
	public const int Width = 4, Height = 5, HighestGrade = 3;
	private const int StyleWidth = Width * 18; // Left and right for each grade.

	public override string Texture => "Infuser/Art/ChairTile";

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		Main.tileLavaDeath[Type] = false;
		Main.tileLighted[Type] = true;
		TileID.Sets.DisableSmartCursor[Type] = true;
		TileID.Sets.CanBeSatOnForPlayers[Type] = true;
		TileID.Sets.HasOutlines[Type] = false;
		AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
		AdjTiles = new int[] { TileID.Chairs };

		TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
		TileObjectData.newTile.Width = Width;
		TileObjectData.newTile.Height = Height;
		TileObjectData.newTile.Origin = new Point16(1, Height - 1);
		TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16, 16, 16 };
		TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, Width, 0);
		TileObjectData.newTile.StyleHorizontal = true;
		TileObjectData.newTile.StyleMultiplier = 2;
		TileObjectData.newTile.LavaDeath = false;
		TileObjectData.newTile.Direction = TileObjectDirection.PlaceLeft;
		TileObjectData.newAlternate.CopyFrom(TileObjectData.newTile);
		TileObjectData.newAlternate.Direction = TileObjectDirection.PlaceRight;
		TileObjectData.addAlternate(1);
		TileObjectData.addTile(Type);

		DustType = DustID.Electric;
		HitSound = SoundID.Tink;
		AddMapEntry(new Color(88, 190, 200), CreateMapEntryName());
	}

	// What a tile tells about its chair.

	/// <summary>The upper left tile of the chair at this tile, or null when there is none.</summary>
	public static Point? CornerAt(int i, int j)
	{
		if (!WorldGen.InWorld(i, j))
			return null;
		Tile tile = Main.tile[i, j];
		return tile.HasTile && tile.TileType == ModContent.TileType<ChairTile>() ? new Point(i - tile.TileFrameX % StyleWidth / 18, j - tile.TileFrameY / 18) : null;
	}

	/// <summary>From 1 to 3.</summary>
	public static int Grade(Point corner) => Main.tile[corner.X, corner.Y].TileFrameX / (StyleWidth * 2) + 1;
	public static int Facing(Point corner) => Main.tile[corner.X, corner.Y].TileFrameX / StyleWidth % 2 == 1 ? 1 : -1;

	public static void SetGrade(Point corner, int grade)
	{
		for (int x = corner.X; x < corner.X + Width; x++)
		{
			for (int y = corner.Y; y < corner.Y + Height; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.TileFrameX = (short)(tile.TileFrameX % (StyleWidth * 2) + (grade - 1) * StyleWidth * 2);
			}
		}
		if (Main.netMode != NetmodeID.SinglePlayer)
			NetMessage.SendTileSquare(-1, corner.X, corner.Y, Width, Height);
	}

	/// <summary>Everything that was put in comes out again.</summary>
	public override IEnumerable<Item> GetItemDrops(int i, int j)
	{
		int grade = Main.tile[i, j].TileFrameX / (StyleWidth * 2) + 1;
		yield return new Item(ModContent.ItemType<InfuserChair>());
		foreach (ChairPart part in ModContent.GetContent<ChairPart>())
		{
			if (part.Grade <= grade)
				yield return new Item(part.Type);
		}
	}

	// Sitting.

	public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
	{
		if (CornerAt(i, j) is not Point corner)
			return;
		info.TargetDirection = Facing(corner);
		info.AnchorTilePosition = new Point(corner.X + 1, corner.Y + 3);
		info.DirectionOffset = 0;
		info.VisualOffset = Vector2.Zero;
		info.FinalOffset = new Vector2(8, -6); // The middle of the seat.
	}

	public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings)
		=> settings.player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance);

	public override bool RightClick(int i, int j)
	{
		Player player = Main.LocalPlayer;
		if (CornerAt(i, j) is not Point corner || !player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance))
			return false;
		if (player.HeldItem.ModItem is ChairPart part && part.TryFit(corner))
			return true;
		if (Sitter.On(corner) is Player other && other != player)
			return false;
		player.GamepadEnableGrappleCooldown();
		player.sitting.SitDown(player, i, j);
		return true;
	}

	public override void MouseOver(int i, int j)
	{
		Player player = Main.LocalPlayer;
		if (CornerAt(i, j) is not Point corner || !player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance))
			return;
		player.noThrow = 2;
		player.cursorItemIconEnabled = true;
		player.cursorItemIconID = player.HeldItem.ModItem is ChairPart part && part.Fits(corner) ? part.Type : ModContent.ItemType<InfuserChair>();
	}

	// Drawing.

	public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b) => (r, g, b) = (0.12f, 0.26f, 0.3f);

	public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
	{
		if (CornerAt(i, j) == new Point(i, j))
			Main.instance.TilesRenderer.AddSpecialPoint(i, j, TileDrawing.TileCounterType.CustomNonSolid);
		return false;
	}

	public override void SpecialDraw(int i, int j, SpriteBatch spriteBatch) => ChairView.DrawBehind(new Point(i, j), spriteBatch);
}
