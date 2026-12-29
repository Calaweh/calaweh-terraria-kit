using System;
using System.Linq;
using Microsoft.Xna.Framework;

namespace ActionKit.Core;

/// <summary>Turns the way that something has flown into a smooth ribbon. Only the shape; <c>Trail</c> draws it.</summary>
public static class Ribbon
{
	/// <summary>One place on the ribbon: its two edges, and how far along it is, from 0 at the head to 1 at the end.</summary>
	public readonly record struct Cut(Vector2 Left, Vector2 Right, float Along);

	/// <summary>So many cuts between two points of the way.</summary>
	public const int Smooth = 3;

	/// <summary>How much each of four points in a row counts for a place between the middle two.</summary>
	private readonly record struct Weights(float Before, float A, float B, float After);

	// A Catmull-Rom curve, which goes through every point, and its direction. The same few places are needed again and again.
	private static readonly Weights[] places = At(t => new((-t + 2 * t * t - t * t * t) / 2, (2 - 5 * t * t + 3 * t * t * t) / 2, (t + 4 * t * t - 3 * t * t * t) / 2, (t * t * t - t * t) / 2));
	private static readonly Weights[] directions = At(t => new((-1 + 4 * t - 3 * t * t) / 2, (-10 * t + 9 * t * t) / 2, (1 + 8 * t - 9 * t * t) / 2, (3 * t * t - 2 * t) / 2));

	private static Weights[] At(Func<float, Weights> curve) => Enumerable.Range(0, Smooth).Select(part => curve(part / (float)Smooth)).ToArray();

	public static int CutsFor(int points) => points < 2 ? 0 : (points - 1) * Smooth + 1;

	/// <param name="way">The newest first.</param>
	/// <param name="width">Half of the width in pixels, by how far along it is.</param>
	/// <param name="cuts">Room for <see cref="CutsFor"/>.</param>
	/// <returns>How many cuts were made. 0 when it has not moved.</returns>
	public static int Build(ReadOnlySpan<Vector2> way, Func<float, float> width, Span<Cut> cuts)
	{
		int count = Math.Min(CutsFor(way.Length), cuts.Length), made = 0;
		if (count < 2)
			return 0;
		float asideX = 0, asideY = 0, step = 1f / (count - 1);
		for (int from = 0, i = 0; i < count; from++)
		{
			Vector2 a = way[from], b = way[Math.Min(from + 1, way.Length - 1)];
			Vector2 before = way[Math.Max(from - 1, 0)], after = way[Math.Min(from + 2, way.Length - 1)];
			for (int part = 0; part < Smooth && i < count; part++, i++)
			{
				ref readonly Weights at = ref places[part], to = ref directions[part];
				float x = before.X * at.Before + a.X * at.A + b.X * at.B + after.X * at.After, y = before.Y * at.Before + a.Y * at.A + b.Y * at.B + after.Y * at.After;
				float aheadX = before.X * to.Before + a.X * to.A + b.X * to.B + after.X * to.After, aheadY = before.Y * to.Before + a.Y * to.A + b.Y * to.B + after.Y * to.After;
				float length = aheadX * aheadX + aheadY * aheadY;
				if (length > 0.01f) // Where it stood still, the last direction holds.
				{
					length = 1 / MathF.Sqrt(length);
					(asideX, asideY) = (-aheadY * length, aheadX * length);
				}
				else if (asideX == 0 && asideY == 0)
					continue;
				float along = i == count - 1 ? 1 : i * step, wide = width(along);
				cuts[made++] = new Cut(new Vector2(x + asideX * wide, y + asideY * wide), new Vector2(x - asideX * wide, y - asideY * wide), along);
			}
		}
		return made < 2 ? 0 : made;
	}
}
