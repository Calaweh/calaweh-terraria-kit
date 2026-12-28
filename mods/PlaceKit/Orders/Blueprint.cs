using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;

namespace PlaceKit.Orders;

/// <summary>What belongs into one tile. Wall and Tile are -1 when it does not matter, and -2 for "must be empty".</summary>
public struct Part
{
	public const int Any = -1, Empty = -2;

	public int Tile = Any, Wall = Any;
	public short FrameX, FrameY;
	public byte Slope; // 5 for half a block.
	public byte Paint, WallPaint;

	public Part() { }

	public readonly bool HasTile => Tile >= 0;
	public readonly bool IsObject => Tile >= 0 && Main.tileFrameImportant[Tile] && !TileID.Sets.Platforms[Tile];
}

/// <summary>
/// The plan of a building. It is made by code, taken from a building that stands, or from what a player has marked.
/// Building and repairing are the same: to do is what differs from the world.
/// </summary>
public sealed class Blueprint
{
	private readonly Part[] parts;

	public int Width { get; }
	public int Height { get; }

	/// <summary>The points that matter in it, such as beds, from its upper left corner.</summary>
	public List<Spot> Spots { get; } = new();

	/// <summary>The row of its floor: the first row of the ground on which it stands. For choosing where it goes.</summary>
	public int Ground { get; set; }

	public Blueprint(int width, int height)
	{
		(Width, Height, Ground) = (width, height, height);
		parts = new Part[width * height];
		Array.Fill(parts, new Part());
	}

	public ref Part this[int x, int y] => ref parts[y * Width + x];

	public int Count => parts.Count(part => part.Tile >= 0 || part.Wall >= 0);

	/// <summary>Remembers a building as it stands now.</summary>
	/// <param name="area">In tiles.</param>
	/// <param name="clears">Whether empty tiles stay empty in the plan. False for the repair of something that others may have filled.</param>
	/// <param name="isAll">Also the solid ground of nature.</param>
	public static Blueprint Take(Rectangle area, bool clears, bool isAll = false)
	{
		var plan = new Blueprint(area.Width, area.Height);
		for (int x = 0; x < area.Width; x++)
		{
			for (int y = 0; y < area.Height; y++)
			{
				if (!WorldGen.InWorld(area.X + x, area.Y + y, 10))
					continue;
				Tile tile = Main.tile[area.X + x, area.Y + y];
				ref Part part = ref plan[x, y];
				if (tile.HasTile && (!Orders.Ground.IsNatural(tile.TileType) || isAll && IsSolidGround(tile.TileType)) && TileLoader.CloseDoorID(tile) < 0)
					(part.Tile, part.FrameX, part.FrameY, part.Slope, part.Paint) = (tile.TileType, tile.TileFrameX, tile.TileFrameY, SlopeOf(tile), tile.TileColor);
				else if (clears && !tile.HasTile)
					part.Tile = Part.Empty;
				if (!Orders.Ground.IsNaturalWall(tile.WallType))
					(part.Wall, part.WallPaint) = (tile.WallType, tile.WallColor);
			}
		}
		// Furniture that is only partly inside would never be complete.
		for (int x = 0; x < area.Width; x++)
		{
			for (int y = 0; y < area.Height; y++)
			{
				if (plan[x, y].IsObject && plan.CornerOf(x, y) == null)
					plan[x, y].Tile = Part.Any;
			}
		}
		return plan;
	}

	private static bool IsSolidGround(int type) => Main.tileSolid[type] && !Main.tileFrameImportant[type] && Orders.Ground.IsNatural(type);

	private static byte SlopeOf(Tile tile) => tile.IsHalfBlock ? (byte)5 : (byte)tile.Slope;

	/// <summary>Size and upper left corner of the furniture to which this part belongs, or null when it is not complete.</summary>
	public Rectangle? CornerOf(int x, int y)
	{
		Part part = this[x, y];
		if (TileObjectData.GetTileData(part.Tile, 0) is not TileObjectData data)
			return new Rectangle(x, y, 1, 1);
		int left = x - part.FrameX % data.CoordinateFullWidth / (data.CoordinateWidth + data.CoordinatePadding), top = y;
		for (int height = part.FrameY % data.CoordinateFullHeight, row = 0; row < data.Height - 1 && height >= data.CoordinateHeights[row] + data.CoordinatePadding; row++)
		{
			height -= data.CoordinateHeights[row] + data.CoordinatePadding;
			top--;
		}
		var all = new Rectangle(left, top, data.Width, data.Height);
		if (left < 0 || top < 0 || all.Right > Width || all.Bottom > Height)
			return null;
		for (int i = all.Left; i < all.Right; i++)
		{
			for (int j = all.Top; j < all.Bottom; j++)
			{
				if (this[i, j].Tile != part.Tile)
					return null;
			}
		}
		return all;
	}

	internal void Change(Rectangle area, Point at, Func<Point, Part, Part> change)
	{
		area = Rectangle.Intersect(area, new Rectangle(at.X, at.Y, Width, Height));
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top; y < area.Bottom; y++)
				this[x - at.X, y - at.Y] = change(new Point(x, y), this[x - at.X, y - at.Y]);
		}
	}

	/// <summary>Draws the block, wall, platform or furniture of an item.</summary>
	/// <param name="x">Its left column.</param>
	/// <param name="bottom">Its lowest row.</param>
	public void Put(int item, int x, int bottom)
	{
		Item sample = ContentSamples.ItemsByType[item];
		if (sample.createWall > 0)
		{
			this[x, bottom].Wall = sample.createWall;
			return;
		}
		(int type, int style) = (sample.createTile, sample.placeStyle);
		if (TileID.Sets.Platforms[type] || !Main.tileFrameImportant[type])
		{
			(this[x, bottom].Tile, this[x, bottom].FrameY) = (type, (short)(TileID.Sets.Platforms[type] ? style * 18 : 0));
			return;
		}
		TileObjectData data = TileObjectData.GetTileData(type, style);
		int number = style * Math.Max(1, data.StyleMultiplier), wrap = data.StyleWrapLimit > 0 ? data.StyleWrapLimit : int.MaxValue;
		(int across, int down) = data.StyleHorizontal ? (number % wrap, number / wrap) : (number / wrap, number % wrap);
		for (int i = 0; i < data.Width; i++)
		{
			for (int j = 0, y = 0; j < data.Height; y += data.CoordinateHeights[j++] + data.CoordinatePadding)
			{
				ref Part part = ref this[x + i, bottom - data.Height + 1 + j];
				(part.Tile, part.FrameX, part.FrameY) = (type, (short)(across * data.CoordinateFullWidth + i * (data.CoordinateWidth + data.CoordinatePadding)), (short)(down * data.CoordinateFullHeight + y));
			}
		}
	}

	/// <summary>Whether the world is already like this part of the plan.</summary>
	public bool IsRight(int x, int y, Point at, bool wall)
	{
		Part part = this[x, y];
		Tile tile = Main.tile[at.X + x, at.Y + y];
		if (wall)
			return part.Wall < 0 || tile.WallType == part.Wall;
		if (part.Tile == Part.Any)
			return true;
		if (part.Tile == Part.Empty)
			return !tile.HasTile || Main.tileCut[tile.TileType];
		return tile.HasTile && (tile.TileType == part.Tile || IsSolidGround(part.Tile) && IsSolidGround(tile.TileType) || TileLoader.CloseDoorID(tile) == part.Tile); // Grass grows on earth.
	}

	/// <summary>The item for this part, or 0 when there is none; then it costs nothing.</summary>
	public int ItemFor(int x, int y, bool wall)
	{
		Part part = this[x, y];
		if (wall)
			return part.Wall > 0 ? Crafts.ItemOfWall(part.Wall) : 0;
		if (part.Tile < 0)
			return 0;
		if (TileID.Sets.Platforms[part.Tile])
			return Crafts.ItemOfTile(part.Tile, part.FrameY / 18);
		if (!part.IsObject)
			return Crafts.ItemOfTile(part.Tile, 0);
		return Crafts.ItemOfTile(part.Tile, StyleOf(part));
	}

	private static int StyleOf(Part part)
	{
		if (TileObjectData.GetTileData(part.Tile, 0) is not TileObjectData data)
			return 0;
		(int across, int down) = (part.FrameX / Math.Max(1, data.CoordinateFullWidth), part.FrameY / Math.Max(1, data.CoordinateFullHeight));
		int wrap = data.StyleWrapLimit > 0 ? data.StyleWrapLimit : 1, multiplier = Math.Max(1, data.StyleMultiplier);
		int number = data.StyleHorizontal ? down * wrap + across : across * wrap + down;
		return number / multiplier;
	}

	/// <summary>All that it takes to build it here, without what stands already.</summary>
	public Dictionary<int, int> Needs(Point at)
	{
		var needs = new Dictionary<int, int>();
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				if (!IsRight(x, y, at, true) && ItemFor(x, y, true) is int wall and > 0)
					needs[wall] = needs.GetValueOrDefault(wall) + 1;
				if (this[x, y].Tile < 0 || IsRight(x, y, at, false) || ItemFor(x, y, false) is not (int item and > 0) || this[x, y].IsObject && CornerOf(x, y)?.Location != new Point(x, y))
					continue;
				needs[item] = needs.GetValueOrDefault(item) + 1;
			}
		}
		return needs;
	}

	/// <summary>Changes the world to be like this part. Furniture is put there as a whole.</summary>
	public void Build(int x, int y, Point at, bool wall)
	{
		Part part = this[x, y];
		if (wall)
		{
			Tile tile = Main.tile[at.X + x, at.Y + y];
			(tile.WallType, tile.WallColor) = ((ushort)part.Wall, part.WallPaint);
			WorldGen.SquareWallFrame(at.X + x, at.Y + y);
			Worker.Tell(new Point(at.X + x, at.Y + y));
			return;
		}
		Rectangle all = part.IsObject && CornerOf(x, y) is Rectangle whole ? whole : new Rectangle(x, y, 1, 1);
		for (int i = all.Left; i < all.Right; i++)
		{
			for (int j = all.Top; j < all.Bottom; j++)
			{
				part = this[i, j];
				Tile tile = Main.tile[at.X + i, at.Y + j];
				(tile.HasTile, tile.TileType, tile.TileFrameX, tile.TileFrameY, tile.TileColor, tile.LiquidAmount) = (true, (ushort)part.Tile, part.FrameX, part.FrameY, part.Paint, 0);
				(tile.IsHalfBlock, tile.Slope) = (part.Slope == 5, part.Slope == 5 ? SlopeType.Solid : (SlopeType)part.Slope);
			}
		}
		if (part.Tile >= 0 && TileID.Sets.BasicChest[part.Tile] && Chest.FindChest(at.X + all.X, at.Y + all.Y) < 0)
			Chest.CreateChest(at.X + all.X, at.Y + all.Y);
		if (!part.IsObject)
			WorldGen.SquareTileFrame(at.X + x, at.Y + y);
		Worker.Tell(new Point(at.X + all.X, at.Y + all.Y), all.Width, all.Height);
	}

	// Saving. Names instead of numbers, because the numbers of mods change.

	public TagCompound Save()
	{
		List<int> tiles = parts.Where(part => part.Tile >= 0).Select(part => part.Tile).Distinct().ToList(), walls = parts.Where(part => part.Wall >= 0).Select(part => part.Wall).Distinct().ToList();
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
		foreach (Part part in parts)
		{
			writer.Write((short)(part.Tile >= 0 ? tiles.IndexOf(part.Tile) : part.Tile));
			writer.Write((short)(part.Wall >= 0 ? walls.IndexOf(part.Wall) : part.Wall));
			if (part.Tile >= 0)
			{
				writer.Write(part.FrameX);
				writer.Write(part.FrameY);
				writer.Write(part.Slope);
				writer.Write(part.Paint);
			}
			if (part.Wall >= 0)
				writer.Write(part.WallPaint);
		}
		writer.Flush();
		return new TagCompound
		{
			["width"] = Width, ["height"] = Height, ["ground"] = Ground, ["parts"] = bytes.ToArray(),
			["tiles"] = tiles.Select(type => TileLoader.GetTile(type)?.FullName ?? type.ToString()).ToList(),
			["walls"] = walls.Select(type => WallLoader.GetWall(type)?.FullName ?? type.ToString()).ToList(),
			["kinds"] = Spots.Select(spot => spot.Kind).ToList(), ["spots"] = Spots.Select(spot => spot.Tile.ToVector2()).ToList(),
		};
	}

	/// <summary>What belongs to a missing mod does not matter any more.</summary>
	public static Blueprint Load(TagCompound tag)
	{
		var plan = new Blueprint(tag.GetInt("width"), tag.GetInt("height")) { Ground = tag.GetInt("ground") };
		int[] tiles = tag.GetList<string>("tiles").Select(name => int.TryParse(name, out int type) ? type : ModContent.TryFind(name, out ModTile found) ? found.Type : Part.Any).ToArray();
		int[] walls = tag.GetList<string>("walls").Select(name => int.TryParse(name, out int type) ? type : ModContent.TryFind(name, out ModWall found) ? found.Type : Part.Any).ToArray();
		using var reader = new BinaryReader(new MemoryStream(tag.GetByteArray("parts")));
		for (int i = 0; i < plan.parts.Length; i++)
		{
			var part = new Part();
			(int tile, int wall) = (reader.ReadInt16(), reader.ReadInt16());
			(part.Tile, part.Wall) = (tile >= 0 ? tiles[tile] : tile, wall >= 0 ? walls[wall] : wall);
			if (tile >= 0)
				(part.FrameX, part.FrameY, part.Slope, part.Paint) = (reader.ReadInt16(), reader.ReadInt16(), reader.ReadByte(), reader.ReadByte());
			if (wall >= 0)
				part.WallPaint = reader.ReadByte();
			plan.parts[i] = part;
		}
		plan.Spots.AddRange(tag.GetList<string>("kinds").Zip(tag.GetList<Vector2>("spots"), (kind, tile) => new Spot(kind, tile.ToPoint())));
		return plan;
	}
}

/// <summary>A house that people can build when they need one more. Written by a mod.</summary>
public abstract class Design : PlaceContent
{
	public virtual bool Fits(Place place) => true;

	/// <summary>A new plan. It may be different every time. It should have a spot "bed" for each person who can move in.</summary>
	public abstract Blueprint Draw(Place place);
}
