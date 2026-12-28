using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace PlaceKit.Layouts;

/// <summary>Keeps the <see cref="Layout"/> of the place in which it stands. Anywhere else it makes a new place around itself.</summary>
public class LayoutFlag : ModItem
{
	public override void SetDefaults()
	{
		Item.DefaultToPlaceableTile(ModContent.TileType<LayoutFlagTile>());
		(Item.width, Item.height, Item.rare, Item.value) = (28, 32, ItemRarityID.Green, Item.sellPrice(silver: 5));
	}

	public override void HoldItem(Player player)
	{
		if (player.whoAmI == Main.myPlayer)
			FlagCare.Show(FlagCare.AreaFor(Main.MouseWorld.ToTileCoordinates()), 2);
	}

	public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood, 10).AddIngredient(ItemID.Silk, 3).AddTile(TileID.WorkBenches).Register();
}

public class LayoutFlagTile : ModTile
{
	private const int Wide = 2, High = 4, Pictures = 4;

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		Main.tileLavaDeath[Type] = false;
		TileID.Sets.DisableSmartCursor[Type] = true;
		TileID.Sets.HasOutlines[Type] = false;
		TileObjectData.newTile.CopyFrom(TileObjectData.Style2xX);
		TileObjectData.newTile.Height = High;
		TileObjectData.newTile.Origin = new Point16(0, High - 1);
		TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16, 16 };
		TileObjectData.newTile.DrawYOffset = 2;
		TileObjectData.newTile.LavaDeath = false;
		TileObjectData.addTile(Type);
		AnimationFrameHeight = 18 * High;
		DustType = DustID.WoodFurniture;
		AddMapEntry(new Color(207, 74, 64), CreateMapEntryName());
	}

	public override void AnimateTile(ref int frame, ref int frameCounter)
	{
		if (++frameCounter < 9)
			return;
		(frameCounter, frame) = (0, (frame + 1) % Pictures);
	}

	/// <summary>Whether its upper left corner is there.</summary>
	internal static bool IsAt(Point corner) => WorldGen.InWorld(corner.X, corner.Y, 10) && Main.tile[corner.X, corner.Y] is { HasTile: true, TileFrameX: 0, TileFrameY: 0 } tile && tile.TileType == ModContent.TileType<LayoutFlagTile>();

	internal static Point CornerOf(int x, int y) => new(x - Main.tile[x, y].TileFrameX / 18 % Wide, y - Main.tile[x, y].TileFrameY / 18 % High);

	public override void PlaceInWorld(int i, int j, Item item) // Only on the computer of that player.
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendPlanted(i, j);
		else
			FlagCare.Plant(i, j);
	}

	public override bool RightClick(int i, int j)
	{
		if (Atlas.At(i, j) is not Place place)
			return false;
		FlagCare.Show(place.Area, 240);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendUseFlag(place);
		else
			place.Get<Layout>().Use(Main.LocalPlayer);
		return true;
	}

	public override void MouseOver(int i, int j)
	{
		Player player = Main.LocalPlayer;
		(player.noThrow, player.cursorItemIconEnabled, player.cursorItemIconID) = (2, true, ModContent.ItemType<LayoutFlag>());
	}
}

/// <summary>Gives new flags to their places, and shows the borders.</summary>
public sealed class FlagCare : ModSystem
{
	internal const string Key = "flag/";
	private const int Wide = 100, Above = 40, Below = 15; // Tiles of a new place.
	private const int Patience = 120; // Updates until the message with the tile itself has to be there.

	private static readonly List<(Point Tile, uint Since)> planted = new();
	private static Rectangle shown;
	private static uint until;

	internal static void Plant(int x, int y) => planted.Add((new Point(x, y), Main.GameUpdateCount));

	/// <summary>What a flag at this tile would keep.</summary>
	internal static Rectangle AreaFor(Point tile) => Atlas.At(tile.X, tile.Y)?.Area ?? new Rectangle(tile.X - Wide / 2, tile.Y - Above, Wide, Above + Below);

	internal static void Show(Rectangle area, uint updates) => (shown, until) = (area, Main.GameUpdateCount + updates);

	public override void PostUpdateWorld()
	{
		for (int i = planted.Count - 1; i >= 0 && Atlas.IsAuthority; i--)
		{
			((int x, int y), uint since) = planted[i];
			bool isThere = Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<LayoutFlagTile>();
			if (!isThere && Main.GameUpdateCount - since < Patience)
				continue;
			planted.RemoveAt(i);
			if (isThere)
				Join(LayoutFlagTile.CornerOf(x, y));
		}
	}

	private static void Join(Point corner)
	{
		Place place = Atlas.At(corner.X, corner.Y);
		if (place == null)
		{
			Rectangle area = Rectangle.Intersect(AreaFor(corner), new Rectangle(10, 10, Main.maxTilesX - 20, Main.maxTilesY - 20));
			place = new Place($"{Key}{corner.X}/{corner.Y}") { Name = "Mods.PlaceKit.Flag.Home", Area = area, Tags = { "home" } };
			if (!Atlas.Add(place))
				return;
		}
		if (place.Spots.Contains(new Spot(Layout.Spot, corner)))
			return;
		place.Spots.Add(new Spot(Layout.Spot, corner));
		Packets.SendPlace(place);
		Packets.Tell(place, "Mods.PlaceKit.Flag.Planted", place.Area.Width.ToString(), place.Area.Height.ToString());
	}

	public override void ClearWorld()
	{
		planted.Clear();
		until = 0;
	}

	public override void PostDrawTiles()
	{
		if (Main.GameUpdateCount >= until)
			return;
		SpriteBatch batch = Main.spriteBatch;
		batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
		(int x, int y, int width, int height) = (shown.X * 16 - (int)Main.screenPosition.X, shown.Y * 16 - (int)Main.screenPosition.Y, shown.Width * 16, shown.Height * 16);
		Color color = new Color(255, 214, 110) * 0.6f;
		foreach (Rectangle side in new Rectangle[] { new(x, y, width, 2), new(x, y + height - 2, width, 2), new(x, y, 2, height), new(x + width - 2, y, 2, height) })
			batch.Draw(TextureAssets.MagicPixel.Value, side, new Rectangle(0, 0, 1, 1), color);
		batch.End();
	}
}
