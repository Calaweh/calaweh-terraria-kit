using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Island;

namespace WorldTravel.Villages;

/// <summary>What the game does not have. A new one needs a line here and a picture in village_export.py.</summary>
public sealed class VillageThings : ILoadable
{
	public static readonly Decoration
		Hive = Make("Hive", 2, 3),
		Sheep = Make("Sheep", 3, 2, 2),
		Well = Make("Well", 5, 5),
		NetRack = Make("NetRack", 5, 4),
		Cart = Make("Cart", 4, 3),
		Wheat = Make("Wheat", 2, 3, 4),
		Cabbages = Make("Cabbages", 2, 1),
		Fountain = Make("Fountain", 9, 6),
		BoatFrame = Make("BoatFrame", 8, 5),
		LogPile = Make("LogPile", 5, 3),
		Stall = Make("Stall", 6, 5, 4),
		Bell = Make("Bell", 3, 3, hangs: true),
		ClockFace = Make("ClockFace", 5, 5, onWall: true);

	public static readonly Decoration[] All = { Hive, Sheep, Well, NetRack, Cart, Wheat, Cabbages, Fountain, BoatFrame, LogPile, Stall, Bell, ClockFace };

	private static Decoration Make(string name, int width, int height, int styles = 1, bool hangs = false, bool onWall = false)
		=> new("Village" + name, width, height, styles) { Folder = "Villages", Hangs = hangs, OnWall = onWall };

	public void Load(Mod mod)
	{
		foreach (Decoration thing in All)
			mod.AddContent(thing);
	}

	public void Unload()
	{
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
