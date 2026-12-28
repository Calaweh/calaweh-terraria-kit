using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.People;
using PlaceKit.Places;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Island;

namespace WorldTravel.Villages;

/// <summary>What the game does not have. A new one needs a line here, and a picture from village_export.py or in art/sprites.</summary>
public sealed class VillageThings : ILoadable
{
	private static readonly Vector3 Fire = new(0.9f, 0.55f, 0.22f);

	public static readonly Decoration
		Hive = Make("Hive", 2, 3),
		Well = Make("Well", 5, 5),
		NetRack = Make("NetRack", 5, 4),
		Cart = Make("Cart", 4, 3),
		Wheat = Make("Wheat", 2, 3, 4),
		HayBox = new("VillageHayBox", 1, 1, 5) { Folder = "Villages", Carries = true },
		Cabbages = Make("Cabbages", 2, 1),
		Fountain = Make("Fountain", 9, 6, frames: 4),
		BoatFrame = Make("BoatFrame", 8, 5),
		LogPile = Make("LogPile", 5, 3),
		Stall = Make("Stall", 6, 5, 4),
		Bell = Make("Bell", 3, 3, hangs: true),
		ClockFace = Make("ClockFace", 5, 5, onWall: true),
		NoticeBoard = Make("NoticeBoard", 3, 3),
		StoreSign = Make("StoreSign", 2, 2, onWall: true),
		Trestle = Make("Trestle", 3, 3),
		ToolRack = Make("ToolRack", 3, 2, onWall: true),
		ToolBoard = Make("ToolBoard", 3, 3, onWall: true),
		Stove = new("VillageStove", 4, 4, 1) { Folder = "Villages", Light = Fire, WorksAs = new int[] { TileID.Furnaces, TileID.CookingPots } },
		Forge = new("VillageForge", 5, 4, 1) { Folder = "Villages", Light = Fire, WorksAs = new int[] { TileID.Furnaces } },
		MayorDesk = new("VillageMayorDesk", 5, 4, 1) { Folder = "Villages", Light = Fire * 0.4f, WorksAs = new int[] { TileID.Tables } },
		TaxDesk = Make("TaxDesk", 4, 3),
		Bar = Make("Bar", 5, 3),
		Shelf = Make("Shelf", 4, 4),
		Signpost = Make("Signpost", 2, 4),
		MineLamp = new("VillageMineLamp", 2, 3, 1) { Folder = "Villages", Hangs = true, Light = new(1f, 0.8f, 0.45f) },
		Stalactite = Make("Stalactite", 2, 4, 6, hangs: true); // The first three pictures are green, the others violet.

	public static readonly Decoration[] All = { Hive, Well, NetRack, Cart, Wheat, HayBox, Cabbages, Fountain, BoatFrame, LogPile, Stall, Bell, ClockFace, NoticeBoard, StoreSign, Trestle, ToolRack, ToolBoard, Stove, Forge, MayorDesk, TaxDesk, Bar, Shelf, Signpost, MineLamp, Stalactite };

	/// <summary>Wheat on a piece of ground whose grass is as yellow as it is.</summary>
	/// <param name="ground">The row of the grass.</param>
	public static bool Sow(int left, int ground)
	{
		for (int x = left; x < left + Wheat.Width; x++)
		{
			Tile tile = Main.tile[x, ground];
			tile.TileType = TileID.Grass;
			tile.TileColor = PaintID.YellowPaint;
		}
		return ((Thing)Wheat).Place(left, ground - 1);
	}

	/// <summary>One long planter box. People stand on it like on those of the game, and it needs nothing below it.</summary>
	public static bool PlaceBox(int left, int right, int y)
	{
		bool isWhole = true;
		for (int x = left; x <= right; x++)
			isWhole &= HayBox.TryPlace(x, y, x == left ? 0 : x == right ? 4 : 1 + (x - left) % 3);
		return isWhole;
	}

	private static Decoration Make(string name, int width, int height, int styles = 1, bool hangs = false, bool onWall = false, int frames = 1)
		=> new("Village" + name, width, height, styles) { Folder = "Villages", Hangs = hangs, OnWall = onWall, Frames = frames };

	public void Load(Mod mod)
	{
		foreach (Decoration thing in All)
			mod.AddContent(thing);
	}

	public void Unload()
	{
	}
}

/// <summary>Whoever brings goods to another village pushes a cart.</summary>
public class TradeCart : GlobalPlace
{
	private const int Ahead = 6, Deepest = 3;

	private static Asset<Texture2D> picture;

	public override void DrawBehind(Resident who, SpriteBatch batch, Vector2 screen)
	{
		if (!who.HasGoods || who.IsDown)
			return;
		picture ??= ModContent.Request<Texture2D>("WorldTravel/Villages/Art/TradeCart");
		int direction = who.NPC.direction;
		var middle = new Vector2(who.NPC.Center.X + direction * (Ahead + picture.Width() / 2), who.NPC.Bottom.Y);
		Point below = middle.ToTileCoordinates();
		// It stands on the ground there, which can be a little higher or lower.
		if (Resident.GroundAt(new Point(below.X, below.Y - Deepest)) is not Point ground || System.Math.Abs(ground.Y - below.Y) > Deepest)
			return; // On a rope or at a cliff.
		var place = new Vector2(middle.X, ground.Y * 16 + 2);
		batch.Draw(picture.Value, (place - screen).Floor(), null, Lighting.GetColor(ground.X, ground.Y - 1), 0, new Vector2(picture.Width() / 2, picture.Height()), 1, direction > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
	}
}

/// <summary>The sails of the windmill. They turn with the wind, each step as a picture of its own.</summary>
public class WindmillSails : ModTile
{
	private const int Frames = 12, FramesPerRow = 6; // For a quarter turn; after that it looks the same.

	private static Asset<Texture2D> picture;

	public override string Texture => "WorldTravel/Villages/Art/Sails";

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		TileID.Sets.DisableSmartCursor[Type] = true;
		TileID.Sets.FramesOnKillWall[Type] = true;
		DustType = DustID.WoodFurniture;
		AddMapEntry(new Color(244, 234, 208));
		if (!Main.dedServ)
			picture = ModContent.Request<Texture2D>(Texture);
	}

	public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
	{
		Main.instance.TilesRenderer.AddSpecialPoint(i, j, TileDrawing.TileCounterType.CustomNonSolid);
		return false;
	}

	public override void SpecialDraw(int i, int j, SpriteBatch spriteBatch)
	{
		int slowness = (int)MathHelper.Lerp(14, 5, Math.Min(1, Math.Abs(Main.windSpeedCurrent) * 1.5f)); // Updates for each step.
		int step = (int)(Main.GameUpdateCount / (uint)slowness % Frames);
		if (Main.windSpeedCurrent < 0)
			step = Frames - 1 - step;
		Rectangle source = picture.Value.Frame(FramesPerRow, Frames / FramesPerRow, step % FramesPerRow, step / FramesPerRow);
		spriteBatch.Draw(picture.Value, (new Vector2(i * 16 + 8, j * 16 + 8) - Main.screenPosition).Floor(), source, Lighting.GetColor(i, j), 0, source.Size() / 2, 1, SpriteEffects.None, 0);
	}
}
