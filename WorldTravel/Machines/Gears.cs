using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent.Drawing;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace WorldTravel.Machines;

/// <summary>
/// The gears on the wall. Source always turns; players change the gears on an Axle; Winch drives an elevator.
/// The size of a gear is stored in its tile frame. So the game itself saves it and sends it to other players.
/// </summary>
public sealed class Gears : ILoadable
{
	private const double SourceSpeed = 0.012;
	private const int CheckInterval = 15; // Updates until a change made by another player is noticed.

	public static readonly GearTile Source = new("GearSource"), Axle = new("GearAxle"), Winch = new("GearWinch");

	private static readonly Dictionary<Point, Motion?> known = new();
	private static uint knownSince;

	public void Load(Mod mod)
	{
		foreach (GearTile gear in new[] { Source, Axle, Winch })
			mod.AddContent(gear);
	}

	public void Unload() => Forget();

	internal static void Forget() => known.Clear();

	/// <summary>Size of the gear with its middle at this tile. 0 when there is none, or only an empty axle.</summary>
	public static int SizeAt(Point place)
	{
		if (!WorldGen.InWorld(place.X, place.Y, 2))
			return 0;
		Tile tile = Main.tile[place.X, place.Y];
		return tile.HasTile && IsGear(tile.TileType) && tile.TileFrameX % GearTile.FieldWidth == 18 && tile.TileFrameY == 18 ? tile.TileFrameX / GearTile.FieldWidth : 0;
	}

	private static bool IsGear(int type) => type == Source.Type || type == Axle.Type || type == Winch.Type;

	/// <summary>How the gear at this place turns, or null when nothing drives it. Only for the main thread.</summary>
	public static Motion? MotionAt(Point place)
	{
		if (Main.GameUpdateCount - knownSince >= CheckInterval)
		{
			known.Clear();
			knownSince = Main.GameUpdateCount;
		}
		if (known.TryGetValue(place, out Motion? motion))
			return motion;

		// Whatever is connected to this gear is also connected to the source, so the search may start here.
		known[place] = null;
		if (SizeAt(place) == 0)
			return null;
		foreach (Point other in GearTrain.Solve(place, 0, SizeAt).Keys)
		{
			if (Main.tile[other.X, other.Y].TileType != Source.Type)
				continue;
			foreach ((Point gear, Motion turns) in GearTrain.Solve(other, SourceSpeed, SizeAt))
				known[gear] = turns;
			break;
		}
		return known[place];
	}
}

/// <summary>Three by three tiles, with the axle of the gear in the middle.</summary>
[Autoload(false)]
public class GearTile : ModTile
{
	public const int FieldWidth = 3 * 18;
	private const int MiddleFrame = 18, LinkHeight = 12, LongestChain = 24;

	private static readonly int[] FramesOf = { 1, 36, 36, 24 }; // Rotation steps in the picture of each size...
	private static readonly int[] RepeatsOf = { 1, 4, 4, 6 }; // ...and how often a gear looks the same in one turn.
	private static Asset<Texture2D>[] wheels;
	private static Asset<Texture2D> hubs, chain;

	private readonly string name;

	public GearTile(string name) => this.name = name;

	public override string Name => name;
	public override string Texture => "WorldTravel/Machines/Art/GearHubs"; // Only a stand-in: SpecialDraw draws everything.

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		TileID.Sets.DisableSmartCursor[Type] = true;

		TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3Wall);
		TileObjectData.newTile.StyleHorizontal = true;
		TileObjectData.newTile.LavaDeath = false;
		TileObjectData.addTile(Type);

		DustType = DustID.Copper;
		HitSound = SoundID.Tink;
		AddMapEntry(new Color(190, 160, 85), CreateMapEntryName());
		if (Main.dedServ)
			return;
		wheels = new[] { null, Picture("GearSmall"), Picture("GearMedium"), Picture("GearLarge") };
		hubs = Picture("GearHubs");
		chain = Picture("Chain");
	}

	private static Asset<Texture2D> Picture(string file) => ModContent.Request<Texture2D>("WorldTravel/Machines/Art/" + file);

	// Without its gears nobody could reach the vault anymore.
	public override bool CanKillTile(int i, int j, ref bool blockDamaged) => blockDamaged = false;
	public override bool CanExplode(int i, int j) => false;
	public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => false;

	public void Place(Point middle, int size)
	{
		for (int x = 0; x < 3; x++)
		{
			for (int y = 0; y < 3; y++)
			{
				Tile tile = Main.tile[middle.X - 1 + x, middle.Y - 1 + y];
				tile.HasTile = true;
				tile.TileType = Type;
				tile.TileFrameX = (short)(size * FieldWidth + x * 18);
				tile.TileFrameY = (short)(y * 18);
			}
		}
		Gears.Forget();
	}

	private static Point MiddleOf(int i, int j)
	{
		Tile tile = Main.tile[i, j];
		return new Point(i - tile.TileFrameX % FieldWidth / 18 + 1, j - tile.TileFrameY / 18 + 1);
	}

	public override bool RightClick(int i, int j)
	{
		if (this != Gears.Axle)
			return false;
		Point middle = MiddleOf(i, j);
		int before = Gears.SizeAt(middle), size = GearTrain.NextSize(middle, Gears.SizeAt);
		Place(middle, size);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			NetMessage.SendTileSquare(-1, middle.X - 1, middle.Y - 1, 3, 3);

		Vector2 center = middle.ToWorldCoordinates();
		bool turns = Gears.MotionAt(middle) != null;
		SoundEngine.PlaySound((turns ? SoundID.Item37 : SoundID.Tink) with { Pitch = -0.2f * size, Volume = 0.8f }, center);
		int reach = Math.Max(before, size) * 16;
		for (int n = 0; n < 6 + reach / 4; n++)
		{
			Vector2 side = Main.rand.NextVector2Unit();
			Dust.NewDustPerfect(center + side * reach, turns ? DustID.GemDiamond : DustID.Copper, side * 1.5f, Scale: 0.9f).noGravity = true;
		}
		return true;
	}

	public override bool HasSmartInteract(int i, int j, Terraria.GameContent.ObjectInteractions.SmartInteractScanSettings settings) => this == Gears.Axle;

	public override void MouseOver(int i, int j)
	{
		if (this != Gears.Axle)
			return;
		Player player = Main.LocalPlayer;
		player.noThrow = 2;
		player.cursorItemIconEnabled = true;
		player.cursorItemIconID = -1;
		player.cursorItemIconText = Mod.GetLocalization("Machines.ChangeGear").Value;
	}

	public override void NearbyEffects(int i, int j, bool closer)
	{
		if (Main.dedServ || MiddleOf(i, j) != new Point(i, j))
			return;
		bool turns = Gears.MotionAt(new Point(i, j)) != null;
		if (this != Gears.Axle && turns)
			Lighting.AddLight(new Vector2(i, j).ToWorldCoordinates(), 0.35f, 0.85f, 0.95f);
		else
			Lighting.AddLight(new Vector2(i, j).ToWorldCoordinates(), 0.22f, 0.24f, 0.2f); // Just enough to see that something is there.
	}

	public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
	{
		if (MiddleOf(i, j) == new Point(i, j))
			Main.instance.TilesRenderer.AddSpecialPoint(i, j, TileDrawing.TileCounterType.CustomNonSolid);
		return false;
	}

	public override void SpecialDraw(int i, int j, SpriteBatch spriteBatch)
	{
		var place = new Point(i, j);
		int size = Gears.SizeAt(place);
		Motion? motion = Gears.MotionAt(place);
		double angle = motion?.AngleAt(Main.GameUpdateCount) ?? 0;
		Vector2 center = place.ToWorldCoordinates() - Main.screenPosition;
		Color light = Lighting.GetColor(i, j);

		if (this == Gears.Winch)
			DrawChain(spriteBatch, chain.Value, center, CeilingAbove(i, j) * 16 - Main.screenPosition.Y, (float)(angle * size * 16));
		if (size > 0)
			DrawWheel(spriteBatch, center, size, angle, light);

		int hub = this == Gears.Axle ? 0 : motion != null ? 2 : 1;
		Rectangle source = hubs.Value.Frame(3, 1, hub);
		spriteBatch.Draw(hubs.Value, center, source, hub == 2 ? Color.White : light, 0, source.Size() / 2, 1, SpriteEffects.None, 0);
	}

	/// <summary>Every step of the rotation is a picture of its own. So pixels stay straight and light always comes from above.</summary>
	internal static void DrawWheel(SpriteBatch spriteBatch, Vector2 center, int size, double angle, Color light)
	{
		int frames = FramesOf[size];
		double part = angle / Math.Tau * RepeatsOf[size];
		int frame = (int)((part - Math.Floor(part)) * frames + 0.5) % frames;
		Rectangle source = wheels[size].Value.Frame(1, frames, 0, frame);
		spriteBatch.Draw(wheels[size].Value, center.Floor(), source, light, 0, source.Size() / 2, 1, SpriteEffects.None, 0);
	}

	/// <summary>A chain from <paramref name="bottom"/> up to a height. All in screen coordinates.</summary>
	internal static void DrawChain(SpriteBatch spriteBatch, Texture2D link, Vector2 bottom, float top, float shift)
	{
		float y = bottom.Y - ((shift % LinkHeight) + LinkHeight) % LinkHeight;
		for (y = Math.Min(y, Main.screenHeight + LinkHeight * 3); y > Math.Max(top, -LinkHeight); y -= LinkHeight)
		{
			int hidden = (int)Math.Max(0, top - (y - LinkHeight)); // Goes into the ceiling.
			Vector2 position = new Vector2(bottom.X - link.Width / 2, y - LinkHeight + hidden).Floor();
			Color light = Lighting.GetColor((position + Main.screenPosition).ToTileCoordinates());
			spriteBatch.Draw(link, position, new Rectangle(0, hidden, link.Width, LinkHeight - hidden), light);
		}
	}

	internal static Texture2D Chain => chain.Value;

	private static int CeilingAbove(int x, int y)
	{
		int top = y;
		while (top > y - LongestChain && !WorldGen.SolidTile(x, top - 1))
			top--;
		return top;
	}
}
