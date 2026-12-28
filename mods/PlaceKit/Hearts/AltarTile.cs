using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Layouts;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;
using Body = PathKit.Core.Body;
using Field = PathKit.Core.Field;

namespace PlaceKit.Hearts;

/// <summary>Something that a place gets by standing there. Make another class for one that only revives, or is only a heart.</summary>
public abstract class AltarTile : ModTile
{
	internal const int Wide = 3, High = 4;
	private const int Pictures = 4;

	/// <summary>The people of the place stand up here again after they were knocked out.</summary>
	public virtual bool Revives => true;

	/// <summary>The place is lost when enemies destroy it.</summary>
	public virtual bool IsHeart => true;

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLighted[Type] = true;
		Main.tileLavaDeath[Type] = false;
		TileID.Sets.DisableSmartCursor[Type] = true;
		TileID.Sets.PreventsTileRemovalIfOnTopOfIt[Type] = TileID.Sets.PreventsTileReplaceIfOnTopOfIt[Type] = TileID.Sets.PreventsSandfall[Type] = true;
		TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
		TileObjectData.newTile.Origin = new Point16(1, High - 1);
		TileObjectData.newTile.CoordinateHeights = new[] { 16, 16, 16, 16 };
		TileObjectData.newTile.DrawYOffset = 2;
		TileObjectData.newTile.LavaDeath = false;
		TileObjectData.addTile(Type);
		AnimationFrameHeight = 18 * High;
		DustType = DustID.GemEmerald;
		AddMapEntry(new Color(92, 214, 158), CreateMapEntryName());
	}

	public override void AnimateTile(ref int frame, ref int frameCounter)
	{
		if (++frameCounter < 10)
			return;
		(frameCounter, frame) = (0, (frame + 1) % Pictures);
	}

	public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
	{
		if (Main.tile[i, j].TileFrameY % (18 * High) < 36)
			(r, g, b) = (0.25f, 0.75f, 0.5f);
	}

	/// <summary>The ground in the middle below the altar to which this tile belongs.</summary>
	internal static Point GroundOf(int x, int y) => new(x - Main.tile[x, y].TileFrameX / 18 % Wide + 1, y - Main.tile[x, y].TileFrameY / 18 % High + High);

	internal static bool StandsOn(Point ground) => WorldGen.InWorld(ground.X, ground.Y, 10) && Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile && TileLoader.GetTile(tile.TileType) is AltarTile && GroundOf(ground.X, ground.Y - 1) == ground;

	/// <summary>Nothing is left of it, also no item.</summary>
	internal static void Clear(Point ground)
	{
		if (!StandsOn(ground))
			return;
		for (int x = ground.X - 1; x < ground.X - 1 + Wide; x++)
		{
			for (int y = ground.Y - High; y < ground.Y; y++)
				Main.tile[x, y].ClearTile();
		}
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendTileSquare(-1, ground.X - 1, ground.Y - High, Wide, High);
	}

	/// <summary>Puts one near a spot, where there is room for it and people can walk to it from there. For whoever builds a place.</summary>
	/// <returns>False without room. The place is a place all the same.</returns>
	public static bool PutNear<T>(Place place, Point ground, int within = 60) where T : AltarTile
	{
		const int farthest = 100_000; // Steps that are looked at.
		var ways = new Field(Paths.Look(), new Body(0, 3), new PathKit.Core.Spot(ground.X, ground.Y));
		ways.Grow(farthest);
		foreach (int away in Enumerable.Range(0, within * 2).Select(i => i % 2 == 0 ? i / 2 : -i / 2 - 1))
		{
			foreach (int y in Enumerable.Range(0, 31).Select(i => ground.Y + (i % 2 == 0 ? i / 2 : -i / 2 - 1)))
			{
				var here = new Point(ground.X + away, y);
				if (ways.PriceFrom(new PathKit.Core.Spot(here.X, here.Y)) == null || !HasRoom(place, here))
					continue;
				WorldGen.PlaceObject(here.X, here.Y - 1, ModContent.TileType<T>(), mute: true);
				if (!StandsOn(here))
					continue;
				T kind = ModContent.GetInstance<T>();
				place.Get<Heart>().Join(here, kind.Revives, kind.IsHeart, null);
				return true;
			}
		}
		return false;
	}

	private static bool HasRoom(Place place, Point ground)
	{
		if (!place.Area.Contains(ground) || !WorldGen.InWorld(ground.X, ground.Y, 12))
			return false;
		for (int x = ground.X - 1; x <= ground.X + 1; x++)
		{
			if (Main.tile[x, ground.Y] is not { HasUnactuatedTile: true } below || !Main.tileSolid[below.TileType] || Main.tileSolidTop[below.TileType] || Main.tileFrameImportant[below.TileType])
				return false;
			for (int y = ground.Y - High; y < ground.Y; y++)
			{
				if (Main.tile[x, y].LiquidAmount > 0 || Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType])
					return false;
			}
		}
		for (int x = ground.X - 1; x <= ground.X + 1; x++)
		{
			Tile floor = Main.tile[x, ground.Y];
			(floor.Slope, floor.IsHalfBlock) = (SlopeType.Solid, false);
			for (int y = ground.Y - High; y < ground.Y; y++)
				Main.tile[x, y].ClearTile(); // Grass and flowers.
		}
		return true;
	}

	// Taking it away.

	public override bool CanKillTile(int i, int j, ref bool blockDamaged) => MayGo(i, j);
	public override bool CanExplode(int i, int j) => false;
	public override void KillTile(int i, int j, ref bool fail, ref bool effectOnly, ref bool noItem) => fail |= IsKept(i, j);
	public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => false;

	/// <summary>The last word, for whatever does not ask before. Other players only repeat what the server says.</summary>
	internal static bool IsKept(int x, int y) => Main.netMode != NetmodeID.MultiplayerClient && !WorldGen.gen && !MayGo(x, y);

	/// <summary>Whoever has put it there may have it back. Everybody else has to fight for it, and then its <see cref="HeartBody"/> is hit.</summary>
	internal static bool MayGo(int x, int y)
	{
		if (Atlas.At(x, y) is not Place place || !place.Spots.Contains(new Spot(Heart.Spot, GroundOf(x, y))))
			return true;
		var heart = place.Get<Heart>();
		return Main.dedServ ? heart.IsFromPlayer : heart.MayTake(Main.LocalPlayer);
	}

	public override void PlaceInWorld(int i, int j, Item item) // Only on the computer of that player.
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendPlanted(i, j);
		else
			FlagCare.Plant(i, j, Main.LocalPlayer.name);
	}

	public override bool RightClick(int i, int j)
	{
		if (Atlas.At(i, j) is not Place place)
			return false;
		bool isHeart = place.Spots.Contains(new Spot(Heart.Spot, GroundOf(i, j)));
		Main.NewText(Language.GetTextValue(isHeart ? "Mods.PlaceKit.Heart.Fine" : "Mods.PlaceKit.Heart.Revives", place.DisplayName, (int)System.MathF.Ceiling(place.Get<Heart>().Health * 100)), new Color(150, 235, 190));
		return true;
	}

	public override void MouseOver(int i, int j)
	{
		Player player = Main.LocalPlayer;
		(player.noThrow, player.cursorItemIconEnabled, player.cursorItemIconID) = (2, true, TileLoader.GetItemDropFromTypeAndStyle(Type));
	}
}

/// <summary>Nobody gets rid of an altar by taking the ground away below it.</summary>
public class AltarGround : GlobalTile
{
	private static bool MayGo(int x, int y) => y < 1 || !Main.tile[x, y - 1].HasTile || TileLoader.GetTile(Main.tile[x, y - 1].TileType) is not AltarTile || TileLoader.GetTile(Main.tile[x, y].TileType) is AltarTile || AltarTile.MayGo(x, y - 1);

	public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => MayGo(i, j);
	public override bool CanExplode(int i, int j, int type) => MayGo(i, j);
	public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem) => fail |= Main.netMode != NetmodeID.MultiplayerClient && !WorldGen.gen && !MayGo(i, j);
	public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => MayGo(i, j);
	public override bool Slope(int i, int j, int type) => MayGo(i, j);
}

/// <summary>The altar of a village: people come back here, and it is the heart of the village.</summary>
public class RevivalAltarTile : AltarTile { }

public class RevivalAltar : ModItem
{
	public override void SetDefaults()
	{
		Item.DefaultToPlaceableTile(ModContent.TileType<RevivalAltarTile>());
		(Item.width, Item.height, Item.rare, Item.value) = (32, 40, ItemRarityID.Green, Item.sellPrice(silver: 50));
	}

	public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.StoneBlock, 50).AddIngredient(ItemID.LifeCrystal).AddIngredient(ItemID.Emerald, 3).AddTile(TileID.WorkBenches).Register();
}
