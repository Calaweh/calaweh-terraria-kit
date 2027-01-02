using System;
using System.Collections.Generic;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace BiomeKit.Life;

/// <summary>A creature that comes here by itself. It is at home here, so the hazards of the biome do nothing to it.</summary>
/// <param name="Type">Of the game or of a mod.</param>
/// <param name="Weight">How often, compared with everything of the game together, which is 1.</param>
public sealed record Dweller(int Type, float Weight)
{
	/// <summary>Only there and then. By itself not in the water.</summary>
	public Func<NPCSpawnInfo, bool> When { get; init; } = info => !info.Water;

	/// <summary>So many in the whole world at the same time. 0 for no limit besides that of the game.</summary>
	public int Most { get; init; }
}

/// <summary>Something that can be caught here with a rod.</summary>
/// <param name="Chance">For each catch, from 0 to 1, where the biome is strongest.</param>
public sealed record Catch(int Item, float Chance)
{
	/// <summary>By itself only in water.</summary>
	public Func<FishingAttempt, bool> When { get; init; } = attempt => !attempt.inLava && !attempt.inHoney;
}

/// <summary>Something that lies in the chests that are put into the land of the biome, see <see cref="Lands.Plot.Chest"/>.</summary>
public sealed record Treasure(int Item, float Chance, int Least = 1, int Most = 1);

/// <summary>A plant that comes up again by itself. There is none without a limit.</summary>
public sealed class Sprout
{
	/// <param name="tile">The plant.</param>
	/// <param name="most">So many within 40 tiles and no more.</param>
	/// <param name="ground">What it grows on.</param>
	public Sprout(int tile, int most, params int[] ground)
	{
		if (most <= 0)
			throw new ArgumentOutOfRangeException(nameof(most), most, "A plant needs a limit.");
		if (ground.Length == 0)
			throw new ArgumentException("A plant needs something to grow on.", nameof(ground));
		(Tile, Most, Ground) = (tile, most, ground);
	}

	public int Tile { get; }
	public int Most { get; }
	public IReadOnlyList<int> Ground { get; }
	public int Style { get; init; }

	/// <summary>Each time the game looks at such a piece of ground, which is about every few minutes.</summary>
	public float Chance { get; init; } = 0.05f;

	/// <summary>Gets the tile of the plant.</summary>
	public Func<int, int, bool> Where { get; init; }
}
