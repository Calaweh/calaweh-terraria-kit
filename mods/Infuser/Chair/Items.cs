using Infuser.Medicine;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.Enums;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace Infuser.Chair;

public class InfuserChair : ModItem
{
	public override string Texture => "Infuser/Art/Chair";

	public override void SetDefaults()
	{
		Item.DefaultToPlaceableTile(ModContent.TileType<ChairTile>());
		Item.SetShopValues(ItemRarityColor.Blue1, Item.sellPrice(gold: 1));
	}

	public override void AddRecipes() => CreateRecipe()
		.AddRecipeGroup(RecipeGroupID.IronBar, 12)
		.AddIngredient(ItemID.Glass, 10)
		.AddIngredient(ItemID.FallenStar, 3)
		.AddTile(TileID.Anvils)
		.Register();
}

/// <summary>Fits into a chair that already stands, with a right click. Taking the chair away gives it back.</summary>
public abstract class ChairPart : ModItem
{
	/// <summary>The grade that the chair gets. Parts can only be added in this order.</summary>
	public abstract int Grade { get; }

	public override string Texture => "Infuser/Art/" + Name;

	public override void SetDefaults() => Item.SetShopValues(ItemRarityColor.Orange3, Item.sellPrice(gold: 2));

	public bool Fits(Point corner) => ChairTile.Grade(corner) == Grade - 1 && Sitter.On(corner) == null;

	public bool TryFit(Point corner)
	{
		if (!Fits(corner))
			return false;
		ChairTile.SetGrade(corner, Grade);
		if (--Item.stack <= 0)
			Item.TurnToAir();
		Vector2 middle = new Vector2(corner.X + ChairTile.Width / 2f, corner.Y + ChairTile.Height / 2f) * 16;
		SoundEngine.PlaySound(SoundID.Item37, middle);
		for (int i = 0; i < 20; i++)
			Dust.NewDustPerfect(middle + Main.rand.NextVector2Circular(30, 38), DustID.Electric, Main.rand.NextVector2Circular(3, 3)).noGravity = true;
		return true;
	}
}

public class ExoFrame : ChairPart
{
	public override int Grade => 2;
}

public class SingularityCore : ChairPart
{
	public override int Grade => 3;
}

/// <summary>The parts lie in the locked chests of the dungeon and of the underworld, and in the lock boxes, so old worlds have them too.</summary>
public class PartLoot : GlobalItem
{
	private const int OneOf = 4;

	public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
	{
		if (item.type == ItemID.LockBox)
			itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<ExoFrame>(), OneOf));
		else if (item.type == ItemID.ObsidianLockbox)
			itemLoot.Add(ItemDropRule.Common(ModContent.ItemType<SingularityCore>(), OneOf));
	}
}

public class PartChests : ModSystem
{
	private const int OneOf = 4, LockedGold = 2, LockedShadow = 4; // Styles of the chests.

	public override void PostWorldGen()
	{
		Hide(LockedGold, ModContent.ItemType<ExoFrame>());
		Hide(LockedShadow, ModContent.ItemType<SingularityCore>());
	}

	/// <summary>At least the first chest of this kind gets one.</summary>
	private static void Hide(int style, int item)
	{
		int seen = 0;
		foreach (Chest chest in Main.chest)
		{
			if (chest == null || !Main.tile[chest.x, chest.y].HasTile || Main.tile[chest.x, chest.y].TileType != TileID.Containers || Main.tile[chest.x, chest.y].TileFrameX / 36 != style)
				continue;
			if (seen++ > 0 && !WorldGen.genRand.NextBool(OneOf))
				continue;
			int place = System.Array.FindIndex(chest.item, slot => slot == null || slot.IsAir);
			if (place >= 0)
				chest.item[place] = new Item(item);
		}
	}
}
