using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;

namespace BiomeKit.Biomes;

/// <summary>
/// How a biome is recognised. It answers with a number from 0 to 1, and 0.5 is the border: from there on it is the biome, and at 1 it is as strong as it gets.
/// Traits are put together with &amp; (both), | (one of them) and ! (not). Another kind of trait is one more class, or <see cref="When"/> for a single question.
/// </summary>
public abstract class Trait
{
	public const float Border = 0.5f;

	public abstract float At(Spot spot);

	/// <summary>Said by /biome, to see why something is or is not a biome.</summary>
	public virtual string Explain(Spot spot) => $"{GetType().Name} {At(spot):0.00}";

	public static Trait operator &(Trait one, Trait other) => new Both(one, other);
	public static Trait operator |(Trait one, Trait other) => new Either(one, other);
	public static Trait operator !(Trait one) => new Not(one);

	/// <summary>Any question with yes or no.</summary>
	public static Trait When(Func<Spot, bool> question) => new Asked(spot => question(spot) ? 1 : 0);

	/// <summary>Any number from 0 to 1, with the border at 0.5.</summary>
	public static Trait Level(Func<Spot, float> level) => new Asked(level);

	/// <summary>Enough tiles of these types are around: the biome begins at <paramref name="from"/> and is strongest at <paramref name="full"/>, or at twice as many when that is 0.</summary>
	public static Trait Tiles(int from, int full, params int[] types) => new Counted(from, full, types.Distinct().Select(type => (type, 1)).ToArray());

	/// <summary>The same with a weight for each type. The game has such lists in TileID.Sets, for example SnowBiome. A negative weight works against it.</summary>
	public static Trait Weighted(int from, int full, params int[][] weights) => new Counted(from, full, weights.SelectMany(list => list.Select((weight, type) => (type, weight))).Where(pair => pair.weight != 0).ToArray());

	/// <summary>Enough of a liquid is around.</summary>
	public static Trait Liquid(int type, int from, int full) => Level(spot => Scale(spot.CountLiquid(type), from, full));

	/// <summary>Between two rows, which are asked each time because worlds differ. Everywhere inside it is equally strong.</summary>
	public static Trait Rows(Func<double> top, Func<double> bottom) => Level(spot =>
	{
		double outside = Math.Max(top() - spot.Tile.Y, spot.Tile.Y - bottom());
		return outside <= 0 ? 1 : Math.Max(0, Border - (float)outside / 100);
	});

	/// <summary>It begins at a row and becomes stronger the deeper it is, until the other row. It also works upwards.</summary>
	public static Trait Deeper(Func<double> from, Func<double> full) => Level(spot =>
	{
		double way = (spot.Tile.Y - from()) / (full() - from());
		return way >= 0 ? Border + Border * (float)Math.Min(way, 1) : Math.Max(0, Border - Math.Abs(spot.Tile.Y - (float)from()) / 100);
	});

	/// <summary>One of these walls is behind it.</summary>
	public static Trait Wall(Func<int, bool> isRight) => When(spot => isRight(spot.Wall));

	/// <summary>As strong as another biome is there.</summary>
	public static Trait In(Func<Biome> biome) => Level(spot => spot.Reading.ValueOf(biome(), spot));

	/// <inheritdoc cref="In(Func{Biome})"/>
	public static Trait In<T>() where T : Biome => In(Terraria.ModLoader.ModContent.GetInstance<T>);

	/// <summary>A number of something as a trait: 0.5 at <paramref name="from"/>, 1 at <paramref name="full"/>.</summary>
	public static float Scale(float number, float from, float full)
	{
		if (number < from)
			return Math.Max(0, Border * number / from);
		return full <= from ? 1 : Math.Min(1, Border + Border * (number - from) / (full - from));
	}

	private sealed class Both(Trait one, Trait other) : Trait
	{
		public override float At(Spot spot) => one.At(spot) is var first && first <= 0 ? 0 : Math.Min(first, other.At(spot));
		public override string Explain(Spot spot) => $"({one.Explain(spot)} & {other.Explain(spot)})";
	}

	private sealed class Either(Trait one, Trait other) : Trait
	{
		public override float At(Spot spot) => one.At(spot) is var first && first >= 1 ? 1 : Math.Max(first, other.At(spot));
		public override string Explain(Spot spot) => $"({one.Explain(spot)} | {other.Explain(spot)})";
	}

	private sealed class Not(Trait one) : Trait
	{
		public override float At(Spot spot) => 1 - one.At(spot);
		public override string Explain(Spot spot) => "!" + one.Explain(spot);
	}

	private sealed class Asked(Func<Spot, float> level) : Trait
	{
		public override float At(Spot spot) => Math.Clamp(level(spot), 0, 1);
		public override string Explain(Spot spot) => At(spot).ToString("0.00");
	}

	private sealed class Counted(int from, int full, IReadOnlyList<(int Type, int Weight)> weights) : Trait
	{
		private int Sum(Spot spot)
		{
			int sum = 0;
			for (int i = 0; i < weights.Count; i++)
				sum += spot.Count(weights[i].Type) * weights[i].Weight;
			return sum;
		}

		public override float At(Spot spot) => Scale(Sum(spot), from, full > 0 ? full : from * 2);
		public override string Explain(Spot spot) => $"{Sum(spot)}/{from}";
	}
}
