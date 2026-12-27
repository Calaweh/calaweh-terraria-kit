using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace PlaceKit.Core;

/// <summary>Finds what lies at a position without asking everything. Sorted into squares of the map.</summary>
public sealed class AreaIndex<T> where T : class
{
	private const int Shift = 6; // Squares of 64 tiles.

	private readonly Dictionary<long, List<(Rectangle Area, T Value)>> squares = new();

	public void Add(Rectangle area, T value) => ForSquares(area, square =>
	{
		if (!squares.TryGetValue(square, out var list))
			squares[square] = list = new();
		list.Add((area, value));
	});

	public void Remove(Rectangle area, T value) => ForSquares(area, square =>
	{
		if (squares.TryGetValue(square, out var list) && list.RemoveAll(entry => entry.Value == value) > 0 && list.Count == 0)
			squares.Remove(square);
	});

	public void Clear() => squares.Clear();

	/// <summary>The smallest area at this position, so that a house can lie in a village. Null when there is none.</summary>
	public T At(int x, int y)
	{
		if (!squares.TryGetValue(Key(x >> Shift, y >> Shift), out var list))
			return null;
		T found = null;
		long size = long.MaxValue;
		foreach ((Rectangle area, T value) in list)
		{
			if (area.Contains(x, y) && (long)area.Width * area.Height < size)
				(found, size) = (value, (long)area.Width * area.Height);
		}
		return found;
	}

	private static long Key(int x, int y) => (long)x << 32 | (uint)y;

	private static void ForSquares(Rectangle area, Action<long> action)
	{
		for (int x = area.Left >> Shift; x <= area.Right - 1 >> Shift; x++)
		{
			for (int y = area.Top >> Shift; y <= area.Bottom - 1 >> Shift; y++)
				action(Key(x, y));
		}
	}

	/// <summary>In tiles, 0 inside.</summary>
	public static float Distance(Rectangle area, float x, float y)
	{
		float dx = Math.Max(0, Math.Max(area.Left - x, x - area.Right)), dy = Math.Max(0, Math.Max(area.Top - y, y - area.Bottom));
		return MathF.Sqrt(dx * dx + dy * dy);
	}
}
