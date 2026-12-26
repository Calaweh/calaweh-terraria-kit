using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace WorldTravel.Machines;

/// <summary>How a gear turns. <paramref name="Speed"/> is in radians per update. At <paramref name="Offset"/> 0 a tooth points to the right.</summary>
public readonly record struct Motion(double Speed, double Offset)
{
	public double AngleAt(double time) => time * Speed + Offset;
}

/// <summary>
/// The rules for gears that touch each other. No physics and no state: everything follows from the places and sizes.
/// A gear of size n has a radius of n tiles and 8n teeth, so two gears mesh when their distance is the sum of their sizes.
/// </summary>
public static class GearTrain
{
	public const int LargestSize = 3, TeethPerSize = 8;
	private const double Tolerance = 0.05;

	/// <summary>Finds how all gears turn that are connected to the source. Gears that are not in the result stand still.</summary>
	/// <param name="sizeAt">Size of the gear with its middle at a tile, 0 for none.</param>
	public static Dictionary<Point, Motion> Solve(Point source, double speed, Func<Point, int> sizeAt)
	{
		var motions = new Dictionary<Point, Motion> { [source] = new(speed, 0) };
		var open = new Queue<Point>();
		open.Enqueue(source);
		while (open.TryDequeue(out Point place))
		{
			int size = sizeAt(place);
			foreach ((Point other, int otherSize) in Near(place, size, sizeAt))
			{
				if (Math.Abs(Distance(place, other) - size - otherSize) < Tolerance && motions.TryAdd(other, Drive(place, size, motions[place], other, otherSize)))
					open.Enqueue(other);
			}
		}
		return motions;
	}

	/// <summary>The second gear turns the other way, and its gap is where the tooth of the first one is.</summary>
	private static Motion Drive(Point place, int size, Motion motion, Point other, int otherSize)
	{
		double direction = Math.Atan2(other.Y - place.Y, other.X - place.X), ratio = size / (double)otherSize;
		double offset = direction + Math.PI - Math.PI / (otherSize * TeethPerSize) + ratio * (direction - motion.Offset);
		return new Motion(-motion.Speed * ratio, offset);
	}

	/// <summary>Whether a gear of this size has room, so that it does not overlap another one.</summary>
	public static bool Fits(Point place, int size, Func<Point, int> sizeAt)
	{
		foreach ((Point other, int otherSize) in Near(place, size, sizeAt))
		{
			if (Distance(place, other) < size + otherSize - Tolerance)
				return false;
		}
		return true;
	}

	/// <summary>The next size that fits. After the largest comes 0, an empty axle.</summary>
	public static int NextSize(Point place, Func<Point, int> sizeAt)
	{
		for (int size = sizeAt(place) + 1; size <= LargestSize; size++)
		{
			if (Fits(place, size, sizeAt))
				return size;
		}
		return 0;
	}

	private static IEnumerable<(Point Place, int Size)> Near(Point place, int size, Func<Point, int> sizeAt)
	{
		int reach = size + LargestSize;
		for (int x = place.X - reach; x <= place.X + reach; x++)
		{
			for (int y = place.Y - reach; y <= place.Y + reach; y++)
			{
				var other = new Point(x, y);
				int otherSize = other == place ? 0 : sizeAt(other);
				if (otherSize > 0)
					yield return (other, otherSize);
			}
		}
	}

	private static double Distance(Point a, Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
