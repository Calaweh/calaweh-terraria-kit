using System;
using System.Collections.Generic;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Utilities;

namespace BiomeKit.Lands;

/// <summary>How a biome comes into the world: when, where, how large, and what it looks like there.</summary>
/// <param name="Width">In tiles.</param>
/// <param name="Height">In tiles.</param>
public sealed record Origin(int Width, int Height)
{
	public Arrival When { get; init; } = Arrival.Creation;

	/// <summary>How many of them one world gets.</summary>
	public int Count { get; init; } = 1;

	/// <summary>The points to try, each the middle of one possible area. See <see cref="Spots"/>.</summary>
	public Func<UnifiedRandom, IEnumerable<Point>> Where { get; init; } = Spots.Anywhere;

	/// <summary>How good an area is, from 0 (impossible) to 1.</summary>
	public Func<Site, float> Fits { get; init; } = _ => 1;

	/// <summary>Free tiles around it.</summary>
	public int Margin { get; init; } = 10;

	/// <summary>Makes the land. When it is null, only the <see cref="Spread"/> begins in the middle.</summary>
	public Action<Plot> Build { get; init; }
}

/// <summary>When a biome comes into the world.</summary>
public abstract record Arrival
{
	/// <summary>When the world is made.</summary>
	public static readonly Arrival Creation = new AtCreation();

	/// <summary>Only when somebody calls <see cref="Grounds.Raise"/>, for example because a player used something.</summary>
	public static readonly Arrival ByHand = new AtRequest();

	/// <summary>The first time that this is true in a world, for example when a boss has been defeated.</summary>
	public static Arrival Once(Func<bool> condition) => new WhenFirst(condition);

	/// <summary>As long as this is true, for example during an event. Afterwards it fades away, so it needs a <see cref="Spread"/> and no Build.</summary>
	public static Arrival During(Func<bool> condition) => new Meanwhile(condition);

	internal sealed record AtCreation : Arrival;
	internal sealed record AtRequest : Arrival;
	internal sealed record WhenFirst(Func<bool> Condition) : Arrival;
	internal sealed record Meanwhile(Func<bool> Condition) : Arrival;
}

/// <summary>A possible area for a biome.</summary>
public readonly record struct Site(Rectangle Area, Reading Here);

/// <summary>Ready answers to where a biome could be.</summary>
public static class Spots
{
	private const int Tries = 200, Edge = 60;

	public static IEnumerable<Point> Anywhere(UnifiedRandom random) => Rows(() => Edge, () => Main.maxTilesY - Edge)(random);

	/// <summary>With the middle between two rows, such as Main.rockLayer and Main.UnderworldLayer.</summary>
	public static Func<UnifiedRandom, IEnumerable<Point>> Rows(Func<double> top, Func<double> bottom)
	{
		return Some;

		IEnumerable<Point> Some(UnifiedRandom random)
		{
			for (int i = 0; i < Tries; i++)
				yield return new Point(random.Next(Edge, Main.maxTilesX - Edge), random.Next((int)top(), Math.Max((int)top() + 1, (int)bottom())));
		}
	}

	/// <summary>On the ground under the sky. With a biome only where that is.</summary>
	public static Func<UnifiedRandom, IEnumerable<Point>> OnSurface(Func<Biome> within = null)
	{
		return Some;

		IEnumerable<Point> Some(UnifiedRandom random)
		{
			for (int i = 0; i < Tries; i++)
			{
				int x = random.Next(Edge, Main.maxTilesX - Edge);
				var at = new Point(x, Surface.RowAt(x));
				if (within == null || Ecology.At(at).In(within()))
					yield return at;
			}
		}
	}

	/// <summary>Where two biomes meet on the surface.</summary>
	public static Func<UnifiedRandom, IEnumerable<Point>> Between(Func<Biome> first, Func<Biome> second) => _ => Surface.Meetings(first(), second());

	/// <summary>Inside another biome, at any depth.</summary>
	public static Func<UnifiedRandom, IEnumerable<Point>> Inside(Func<Biome> biome)
	{
		return Some;

		IEnumerable<Point> Some(UnifiedRandom random)
		{
			foreach (Point at in Anywhere(random))
			{
				if (Ecology.At(at).In(biome()))
					yield return at;
			}
		}
	}
}
