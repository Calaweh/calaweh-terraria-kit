using System;
using System.Collections.Generic;

namespace BiomeKit.Biomes;

/// <summary>
/// A part of another biome, usually deeper inside, with its own surroundings and inhabitants. Who is in the layer is also in the biome.
/// Only the deepest layer that fits counts, and it has the hazards of those above it as well. So it is never easier farther down.
/// </summary>
public abstract class Layer : Biome
{
	/// <summary>The biome that has the layers, for example ModContent.GetInstance&lt;Abyss&gt;().</summary>
	public abstract Biome Of { get; }

	/// <summary>1 for the first one, and more for those deeper inside.</summary>
	public abstract int Depth { get; }

	/// <summary>Where in the biome it is, such as <see cref="Trait.Rows"/> or <see cref="Trait.Deeper"/>.</summary>
	protected abstract Trait MakePlace();

	protected override Trait MakeTrait()
	{
		if (Of is null or Layer)
			throw new InvalidOperationException($"{Key}: {nameof(Of)} must be a biome that is not a layer itself.");
		return Trait.In(() => Of) & MakePlace();
	}

	private List<Layer> above;

	/// <summary>The other layers of the same biome that are nearer to its edge.</summary>
	public IReadOnlyList<Layer> Above
	{
		get
		{
			if (above != null)
				return above;
			above = new List<Layer>();
			foreach (BiomeContent one in All<Biome>())
			{
				if (one is not Layer other || other == this || other.Of != Of)
					continue;
				if (other.Depth == Depth)
					throw new InvalidOperationException($"{Key} and {other.Key} have the same {nameof(Depth)}.");
				if (other.Depth < Depth)
					above.Add(other);
			}
			return above;
		}
	}
}

/// <summary>What two biomes become where both are. While it is there, it takes their place: they are still there when somebody asks, but their own hazards, looks and inhabitants rest.</summary>
public abstract class Mix : Biome
{
	public abstract Biome First { get; }
	public abstract Biome Second { get; }

	public override IEnumerable<Biome> Covers => new[] { First, Second };

	protected override Trait MakeTrait() => Trait.In(() => First) & Trait.In(() => Second);
}

/// <summary>
/// Between two biomes that are next to each other: where there is some of both, even when neither of them is complete there.
/// It covers nothing by itself. To let it have land of its own, give it an origin and its own tiles.
/// </summary>
public abstract class Between : Biome
{
	public abstract Biome First { get; }
	public abstract Biome Second { get; }

	/// <summary>Half of what each of the two needs is enough.</summary>
	protected override Trait MakeTrait() => Trait.Level(spot => Math.Min(1, 2 * Math.Min(spot.Reading.ValueOf(First, spot), spot.Reading.ValueOf(Second, spot))));
}
