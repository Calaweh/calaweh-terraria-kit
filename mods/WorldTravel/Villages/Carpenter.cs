using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;
using WorldTravel.Island;

namespace WorldTravel.Villages;

public enum RoofShape { Gable, Hip, Gambrel, Swept, Steep, Shed }

/// <summary>What makes a house different from its neighbours.</summary>
/// <param name="Width">With both outer walls.</param>
public readonly record struct HouseDesign(RoofShape Roof, int Floors, int Width);

/// <summary>A floor of a house where furniture can stand. In tiles; <paramref name="Rope"/> is a column that must stay free, or -1.</summary>
public readonly record struct Room(int Left, int Right, int Floor, int Rope, bool HasDoors);

/// <summary>Puts single blocks, furniture and whole houses into the world. It only knows blocks of the game and our decorations.</summary>
public static class Carpenter
{
	public const int Storey = 6, DoorHeight = 3, Overhang = 2;

	// Blocks.

	public static void Block(int x, int y, int type, SlopeType slope = SlopeType.Solid)
	{
		if (!WorldGen.InWorld(x, y, 10))
			return;
		Tile tile = Main.tile[x, y];
		(tile.HasTile, tile.TileType, tile.Slope, tile.IsHalfBlock, tile.LiquidAmount) = (true, (ushort)type, slope, false, 0);
		(tile.TileFrameX, tile.TileFrameY) = (0, 0);
	}

	public static void Clear(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		(tile.HasTile, tile.LiquidAmount) = (false, 0);
	}

	public static void Fill(int left, int right, int top, int bottom, int type)
	{
		for (int x = left; x <= right; x++)
		{
			for (int y = top; y <= bottom; y++)
				Block(x, y, type);
		}
	}

	public static void ClearArea(int left, int right, int top, int bottom)
	{
		for (int x = left; x <= right; x++)
		{
			for (int y = top; y <= bottom; y++)
				Clear(x, y);
		}
	}

	/// <param name="item">A wall of the game as an item.</param>
	public static void Wall(int left, int right, int top, int bottom, int item)
	{
		int type = ContentSamples.ItemsByType[item].createWall;
		for (int x = left; x <= right; x++)
		{
			for (int y = top; y <= bottom; y++)
				Main.tile[x, y].WallType = (ushort)type;
		}
	}

	public static void Platform(int left, int right, int y, int item)
	{
		for (int x = left; x <= right; x++)
		{
			Block(x, y, TileID.Platforms);
			Main.tile[x, y].TileFrameY = (short)(ContentSamples.ItemsByType[item].placeStyle * 18);
		}
	}

	/// <summary>A post down to the ground.</summary>
	public static void Post(int x, int y, int type)
	{
		for (; y < Main.maxTilesY - 50 && !WorldGen.SolidTile(x, y); y++)
		{
			Tile tile = Main.tile[x, y];
			if (!tile.HasTile)
				(tile.HasTile, tile.TileType) = (true, (ushort)type);
		}
	}

	// Furniture.

	public static int WidthOf(int item) => Data(item).Width;

	private static TileObjectData Data(int item) => TileObjectData.GetTileData(ContentSamples.ItemsByType[item].createTile, ContentSamples.ItemsByType[item].placeStyle);

	/// <summary>Furniture of the game with its lower left corner here, or its upper left corner when it hangs.</summary>
	public static bool Furnish(int left, int y, int item, int direction = 1, bool hangs = false)
	{
		(int type, int style) = (ContentSamples.ItemsByType[item].createTile, ContentSamples.ItemsByType[item].placeStyle);
		TileObjectData data = Data(item);
		if (!hangs)
			y -= data.Height - 1;
		WorldGen.PlaceObject(left + data.Origin.X, y + data.Origin.Y, type, true, style, direction: direction);
		return Main.tile[left, y].HasTile && Main.tile[left, y].TileType == type;
	}

	/// <summary>As near to this column as the furniture below allows.</summary>
	public static bool HangLantern(int x, int y, int left, int right, int item)
	{
		for (int away = 0; away <= right - left; away++)
		{
			if (x + away <= right && Furnish(x + away, y, item, hangs: true) || x - away >= left && Furnish(x - away, y, item, hangs: true))
				return true;
		}
		return false;
	}

	/// <summary>One door, in a wall that is already there.</summary>
	public static void Door(int x, int bottom, int item)
	{
		int top = bottom - DoorHeight + 1;
		ClearArea(x, x, top, bottom);
		WorldGen.PlaceObject(x, top, TileID.ClosedDoor, true, ContentSamples.ItemsByType[item].placeStyle);
	}

	/// <summary>A doorway with a door in it, in a wall that is already there.</summary>
	public static void Doors(int left, int right, int bottom, int item)
	{
		Door(left, bottom, item);
		Door(right, bottom, item);
	}

	// Houses.

	public static int WidthOf(HouseDesign design) => design.Width + 2 * Overhang + 1;

	/// <summary>Builds an empty house with doors at both sides, windows and lanterns.</summary>
	/// <param name="left">The column of its left wall.</param>
	/// <param name="ground">The first row of the earth.</param>
	/// <returns>The rooms, from the lowest one.</returns>
	public static List<Room> House(Style style, HouseDesign design, int left, int ground, bool chimney)
	{
		int right = left + design.Width - 1, floor = ground - style.Stilts, ceiling = floor - Storey * design.Floors;
		int[] top = RoofLine(design.Roof, design.Width, ceiling);
		int TopAt(int x) => top[x - left + Overhang];

		// The walls and the space between them.
		for (int x = left; x <= right; x++)
		{
			for (int y = TopAt(x) + 1; y < floor; y++)
			{
				bool isPost = x == left || x == right;
				if (isPost)
					Block(x, y, style.Frame);
				else
					Clear(x, y);
				if (!isPost && y > Math.Max(TopAt(x - 1), TopAt(x + 1))) // Walls look out a little at each side.
					Wall(x, x, y, y, style.Wall);
			}
		}
		Fill(left, right, floor, floor, style.Frame);
		for (int i = 1; i <= design.Floors; i++)
			Fill(left, right, floor - i * Storey, floor - i * Storey, style.Frame);
		Roof(style, top, left - Overhang);
		if (chimney)
			Chimney(left + (design.Roof == RoofShape.Shed || WorldGen.genRand.NextBool() ? 2 : design.Width - 5), TopAt);

		// The way up.
		int rope = -1;
		if (design.Floors > 1)
		{
			bool isLeft = WorldGen.genRand.NextBool();
			rope = isLeft ? left + 3 : right - 3;
			for (int i = 1; i < design.Floors; i++)
				Platform(rope - 1, rope + 1, floor - i * Storey, style.Platform);
			for (int y = ceiling + 1; y < floor; y++)
				Block(rope, y, TileID.Rope);
		}

		var rooms = new List<Room>();
		for (int i = 0; i < design.Floors; i++)
		{
			int below = floor - i * Storey;
			rooms.Add(new Room(left + 1, right - 1, below, rope, i == 0));
			int windows = design.Width >= 13 ? 2 : 1;
			for (int n = 0; n < windows; n++)
			{
				int x = left + (int)(design.Width * (n + 0.5) / windows) - 1;
				Wall(x, x + 1, below - 5, below - 4, style.Window);
			}
			int lantern = left + design.Width / 2 + (windows == 2 ? 0 : WorldGen.genRand.NextBool() ? -2 : 2);
			if (Math.Abs(lantern - rope) < 1)
				lantern = left + design.Width / 2;
			Furnish(lantern, below - Storey + 1, style.Lantern, hangs: true);
		}
		Doors(left, right, floor - 1, style.Door);
		if (style.Stilts > 0)
			Stilts(style, left, right, floor, ground);
		return rooms;
	}

	/// <summary>The upper edge of the roof for every column, with the part that hangs over.</summary>
	private static int[] RoofLine(RoofShape shape, int width, int ceiling)
	{
		int count = width + 2 * Overhang;
		var rise = new int[count];
		for (int i = 1; i < count; i++)
		{
			int side = Math.Min(i, count - 1 - i); // From the lower edge to the ridge.
			rise[i] = shape switch
			{
				RoofShape.Hip => Math.Min(side, count / 4 + 1),
				RoofShape.Gambrel => side <= 3 ? side * 2 : 6 + (side - 3) / 2,
				RoofShape.Swept => side <= 3 ? side : side * 2 - 3,
				RoofShape.Steep => side * 2,
				RoofShape.Shed => Math.Min(i, count - 2) / 2,
				_ => side,
			};
		}
		bool mirrored = shape == RoofShape.Shed && WorldGen.genRand.NextBool();
		int edge = rise[Overhang]; // Right above the wall.
		int[] top = rise.Select(high => Math.Min(ceiling + 1, ceiling - 1 - (high - edge))).ToArray(); // Never down in front of a door.
		return mirrored ? top.Reverse().ToArray() : top;
	}

	/// <summary>Only a roof, for towers.</summary>
	/// <param name="ceiling">The row below its lowest part above the walls.</param>
	public static void Roof(Style style, RoofShape shape, int left, int width, int ceiling, bool chimney = false)
	{
		int[] top = RoofLine(shape, width, ceiling);
		if (chimney) // Behind the roof.
			Chimney(left + (WorldGen.genRand.NextBool() ? 2 : width - 5), x => top[x - left + Overhang]);
		Roof(style, top, left - Overhang);
		for (int i = 1; i < top.Length - 1; i++)
			Wall(left - Overhang + i, left - Overhang + i, Math.Max(top[i], Math.Max(top[i - 1], top[i + 1])) + 1, ceiling - 1, style.Wall);
	}

	private static void Roof(Style style, int[] top, int left)
	{
		for (int i = 0; i < top.Length; i++)
		{
			int before = i > 0 ? top[i - 1] : top[i] + 1, after = i < top.Length - 1 ? top[i + 1] : top[i] + 1;
			int bottom = Math.Max(top[i] + 1, Math.Max(i > 0 ? before : 0, i < top.Length - 1 ? after : 0));
			if (i == 0 || i == top.Length - 1)
				bottom = top[i];
			SlopeType slope = before > top[i] && after <= top[i] ? SlopeType.SlopeDownRight : after > top[i] && before <= top[i] ? SlopeType.SlopeDownLeft : SlopeType.Solid;
			for (int y = top[i]; y <= bottom; y++)
				Block(left + i, y, style.Roof, y == top[i] && !style.Snow ? slope : SlopeType.Solid);
			if (style.Snow)
				Block(left + i, top[i] - 1, TileID.SnowBlock, slope);
		}
	}

	/// <summary>Three columns wide, because the game's own chimney with its smoke stands on top.</summary>
	private static void Chimney(int left, Func<int, int> topAt)
	{
		int top = Enumerable.Range(left, 3).Min(topAt) - 2;
		for (int x = left; x < left + 3; x++)
			Fill(x, x, top, topAt(x), TileID.GrayBrick);
		Furnish(left, top - 1, ItemID.Chimney);
	}

	private static void Stilts(Style style, int left, int right, int floor, int ground)
	{
		for (int x = left; x <= right; x += Math.Max(3, (right - left) / 3))
			Post(x, floor + 1, style.Beam);
		Post(right, floor + 1, style.Beam);
		for (int i = 1; i <= ground - floor; i++) // A step for each row.
		{
			foreach (int x in new[] { left - i, right + i })
			{
				Block(x, floor + i - 1, style.Frame);
				Post(x, floor + i, style.Beam);
			}
		}
	}

	/// <summary>Puts things next to each other on the floor of a room, as many as there is space for.</summary>
	/// <param name="things">A piece of furniture, and what is called with its middle when it stands.</param>
	/// <returns>How many stand.</returns>
	public static int Fit(Room room, IEnumerable<(Thing What, Action<Point> Then)> things)
	{
		int free = room.HasDoors ? 1 : 0, count = 0; // A column beside each door.
		int left = room.Left + free, right = room.Right - free;
		bool isSplit = room.Rope >= left - 1 && room.Rope <= right;
		// On each side of the rope: the next free column and the last one.
		(int Next, int Last)[] sides = isSplit ? new[] { (left, room.Rope - 1), (room.Rope + 2, right) } : new[] { (left, right) };
		foreach ((Thing what, Action<Point> then) in things)
		{
			for (int side = 0; side < sides.Length; side++)
			{
				int x = sides[side].Next;
				if (x + what.Width - 1 > sides[side].Last || !what.Place(x, room.Floor - 1))
					continue;
				then?.Invoke(new Point(x + (what.Width - 1) / 2, room.Floor));
				sides[side].Next += what.Width + (what.Width < 4 && WorldGen.genRand.NextBool(3) ? 1 : 0);
				count++;
				break;
			}
		}
		return count;
	}
}

/// <summary>Something to put on the ground: an item of the game or one of our own decorations.</summary>
public readonly struct Thing
{
	private readonly int item;
	private readonly Decoration own;

	private Thing(int item, Decoration own) => (this.item, this.own) = (item, own);

	public static implicit operator Thing(int item) => new(item, null);
	public static implicit operator Thing(short item) => new(item, null);
	public static implicit operator Thing(Decoration own) => new(0, own);

	public int Width => own?.Width ?? Carpenter.WidthOf(item);

	/// <summary>With its lower left corner here.</summary>
	public bool Place(int left, int bottom)
		=> own?.TryPlace(left, bottom, WorldGen.genRand.Next(own.Styles)) ?? Carpenter.Furnish(left, bottom, item, WorldGen.genRand.NextBool() ? 1 : -1);
}
