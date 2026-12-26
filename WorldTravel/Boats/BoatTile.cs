using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace WorldTravel.Boats;

/// <summary>Right-click it to choose a world to sail to.</summary>
public class BoatTile : ModTile
{
	public const int Width = 6, Height = 4;
	public static readonly Point16 Origin = new(2, Height - 1);

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		Main.tileLavaDeath[Type] = true;
		TileID.Sets.DisableSmartCursor[Type] = true;

		TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
		TileObjectData.newTile.Width = Width;
		TileObjectData.newTile.Height = Height;
		TileObjectData.newTile.Origin = Origin;
		TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16, 16 };
		TileObjectData.newTile.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, Width, 0);
		TileObjectData.newTile.WaterDeath = false;
		TileObjectData.newTile.WaterPlacement = LiquidPlacement.Allowed;
		TileObjectData.addTile(Type);

		DustType = DustID.WoodFurniture;
		AddMapEntry(new Color(190, 120, 60), CreateMapEntryName());
	}

	public override bool RightClick(int i, int j)
	{
		Tile tile = Main.tile[i, j];
		HarborMenu.Open(new Point(i - tile.TileFrameX / 18, j - tile.TileFrameY / 18));
		return true;
	}

	public override void MouseOver(int i, int j)
	{
		Player player = Main.LocalPlayer;
		player.noThrow = 2;
		player.cursorItemIconEnabled = true;
		player.cursorItemIconID = ModContent.ItemType<Boat>();
	}
}
