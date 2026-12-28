using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace WorldKit.Lands;

/// <summary>A piece of the world, and what was found there. Made by <see cref="Survey"/>.</summary>
public sealed class Patch
{
	/// <summary>In tiles. At the surface it reaches from above the ground to some tiles below it.</summary>
	public Rectangle Area { get; internal init; }

	/// <summary>The first solid row of every column, at the surface. Empty underground.</summary>
	public IReadOnlyList<int> Ground { get; internal init; } = Array.Empty<int>();

	public bool IsUnderground => Ground.Count == 0;

	/// <summary>Columns to the next sea, also one between two parts of a <see cref="Segments.LongMap"/>.</summary>
	public int ToSea { get; internal init; }

	/// <summary>From 0 to 1: how much of it is free to stand and build in.</summary>
	public float Free { get; internal init; }

	/// <summary>From 0 to 1: how much is under water, honey or lava.</summary>
	public float Wet { get; internal init; }

	/// <summary>Null when none fits.</summary>
	public Land Land { get; internal set; }

	internal Dictionary<int, int> Tiles { get; init; }
	internal int Solid { get; init; }

	/// <summary>From 0 to 1: how much of the solid ground is made of these tiles.</summary>
	public float PartOf(params int[] tiles) => Solid == 0 ? 0 : tiles.Sum(tile => Tiles.GetValueOrDefault(tile)) / (float)Solid;

	/// <summary>From the highest to the lowest ground, in tiles.</summary>
	public int Rise => IsUnderground ? 0 : Ground.Max() - Ground.Min();

	/// <summary>Mean height of the ground.</summary>
	public int Level => IsUnderground ? Area.Bottom : (int)Ground.Average();
}
