using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace WorldTravel.Boats;

/// <summary>Places a boat, so that worlds made before this mod can have one too.</summary>
public class Boat : ModItem
{
	private const int WaterNeeded = 20, SearchWidth = 10, SearchHeight = 5;

	public static LocalizedText NeedsWater { get; private set; }

	public override void SetStaticDefaults() => NeedsWater = this.GetLocalization(nameof(NeedsWater));

	public override void SetDefaults()
	{
		Item.DefaultToPlaceableTile(ModContent.TileType<BoatTile>());
		Item.width = 32;
		Item.height = 26;
		Item.value = Item.sellPrice(silver: 20);
	}

	public override bool CanUseItem(Player player)
	{
		if (player.whoAmI != Main.myPlayer || HasWater(Player.tileTargetX, Player.tileTargetY))
			return true;

		if (Main.mouseLeftRelease)
			Main.NewText(NeedsWater.Value);
		return false;
	}

	private static bool HasWater(int x, int y)
	{
		int water = 0;
		for (int i = x - SearchWidth; i <= x + SearchWidth; i++)
		{
			for (int j = y - SearchHeight; j <= y + SearchHeight; j++)
			{
				if (WorldGen.InWorld(i, j) && Main.tile[i, j].LiquidAmount > 0 && Main.tile[i, j].LiquidType == LiquidID.Water)
					water++;
			}
		}
		return water >= WaterNeeded;
	}

	public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Wood, 100).AddIngredient(ItemID.Rope, 10).AddTile(TileID.WorkBenches).Register();
}
