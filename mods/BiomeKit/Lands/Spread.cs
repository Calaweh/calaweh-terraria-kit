using System;
using System.Collections.Generic;

namespace BiomeKit.Lands;

/// <summary>
/// How a biome grows and fades. There is no spread without a limit: the most tiles in one world and the tiles in a minute must be given.
/// By itself it never touches what players have built, and never enters villages and other kept places.
/// </summary>
public sealed class Spread
{
	/// <param name="most">Tiles in one world.</param>
	/// <param name="perMinute">How many tiles it takes in a minute.</param>
	/// <param name="turns">Which tile becomes which. All others stay as they are.</param>
	public Spread(int most, float perMinute, IReadOnlyDictionary<int, int> turns)
	{
		if (most <= 0 || most > 200000)
			throw new ArgumentOutOfRangeException(nameof(most), most, "A spread needs a limit from 1 to 200000 tiles.");
		if (perMinute <= 0 || perMinute > 6000 || float.IsNaN(perMinute))
			throw new ArgumentOutOfRangeException(nameof(perMinute), perMinute, "A spread needs a speed from more than 0 to 6000 tiles in a minute.");
		if (turns == null || turns.Count == 0)
			throw new ArgumentException("A spread needs at least one tile that it can turn into another.", nameof(turns));
		(Most, PerMinute, Turns) = (most, perMinute, turns);
	}

	public int Most { get; }
	public float PerMinute { get; }
	public IReadOnlyDictionary<int, int> Turns { get; }

	/// <summary>It jumps over this many tiles at most. A wider ditch stops it.</summary>
	public int Reach { get; init; } = 2;

	/// <summary>It only grows while this is true, for example after a boss.</summary>
	public Func<bool> While { get; init; }

	/// <summary>So many tiles become what they were before in a minute, while <see cref="While"/> is not true or its time is over. 0: it stays.</summary>
	public float FadesPerMinute { get; init; }

	/// <summary>One more condition for a single tile.</summary>
	public Func<int, int, bool> Where { get; init; }

	public bool TouchesBuildings { get; init; }
	public bool EntersPlaces { get; init; }
}
