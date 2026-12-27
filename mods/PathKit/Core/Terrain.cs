using System;
using System.Collections.Generic;

namespace PathKit.Core;

/// <summary>All that matters about a tile to somebody who walks. Soft: a wall that people with tools may remove. Weak: one that monsters may break.</summary>
[Flags]
public enum Cell : byte { Air = 0, Wall = 1, Platform = 2, Rope = 4, Door = 8, Soft = 16, Weak = 32 }

/// <summary>
/// A copy of the parts of the map that somebody walks through, in squares. It looks at them again and again, a few in every update,
/// so it notices every change, no matter who makes it: players, explosions or other mods.
/// </summary>
/// <param name="read">Reads one tile of the real map.</param>
public sealed class Terrain(int width, int height, Func<int, int, Cell> read)
{
	public const int Shift = 5, Size = 1 << Shift; // Squares of 32 tiles.
	private const int Mask = Size - 1, Margin = 10; // Nobody walks at the edge of the map.

	private sealed class Square
	{
		public readonly Cell[] Cells = new Cell[Size * Size];
		public int Version, LastUse;
	}

	private readonly int columns = (width >> Shift) + 1;
	private readonly Square[] squares = new Square[((width >> Shift) + 1) * ((height >> Shift) + 1)];
	private readonly List<int> used = new();
	private int looking, now;

	public int Width => width;
	public int Height => height;

	/// <summary>How many squares it remembers.</summary>
	public int Count => used.Count;

	public bool Contains(int x, int y) => x >= Margin && y >= Margin && x < width - Margin && y < height - Margin;

	/// <summary>The edge of the map is a wall.</summary>
	public Cell this[int x, int y] => Contains(x, y) ? Get(NumberOf(x, y)).Cells[(y & Mask) << Shift | x & Mask] : Cell.Wall;

	public int NumberOf(int x, int y) => (y >> Shift) * columns + (x >> Shift);

	/// <summary>Another number after every change in this square.</summary>
	public int VersionOf(int square) => Get(square).Version;

	private Square Get(int number)
	{
		Square square = squares[number];
		if (square == null)
		{
			squares[number] = square = new Square();
			Read(number, square);
			used.Add(number);
		}
		square.LastUse = now;
		return square;
	}

	private bool Read(int number, Square square)
	{
		(int left, int top) = (number % columns << Shift, number / columns << Shift);
		bool isChanged = false;
		for (int i = 0; i < square.Cells.Length; i++)
		{
			(int x, int y) = (left + (i & Mask), top + (i >> Shift));
			Cell cell = x < width && y < height ? read(x, y) : Cell.Wall;
			isChanged |= square.Cells[i] != cell;
			square.Cells[i] = cell;
		}
		return isChanged;
	}

	/// <summary>Once per update: compares some squares with the real map, and forgets those that nobody has asked for in a long time.</summary>
	public void Refresh(int count, int forgetAfter)
	{
		now++;
		for (int i = Math.Min(count, used.Count); i > 0; i--)
		{
			looking = looking >= used.Count ? 0 : looking;
			int number = used[looking];
			Square square = squares[number];
			if (now - square.LastUse > forgetAfter)
			{
				squares[number] = null;
				used[looking] = used[^1];
				used.RemoveAt(used.Count - 1);
				if (used.Count == 0)
					return;
				continue;
			}
			if (Read(number, square))
				square.Version = now;
			looking++;
		}
	}
}
