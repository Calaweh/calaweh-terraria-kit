using System;
using System.Collections.Generic;

namespace PathKit.Core;

/// <summary>
/// A map of signposts to one goal: for every place, the next step and how far it is. Everybody with this goal shares it, so a thousand walkers cost as much as one.
/// It grows outwards from the goal, only as far as somebody needs it, and goes on later from where it stopped.
/// </summary>
public sealed class Field
{
	/// <summary>Next is where to go; Price 0 means unknown, otherwise the price of the whole way plus 1.</summary>
	private struct Sign
	{
		public int Price;
		public sbyte X, Y;
		public How How;
		public bool IsDone;
	}

	private const int Mask = Terrain.Size - 1;

	private readonly Terrain terrain;
	private readonly Steps steps;
	private readonly Dictionary<int, Sign[]> squares = new();
	private readonly Dictionary<int, int> versions = new(); // Also of the squares around, because a wall there may have ended the way.
	private readonly PriorityQueue<Spot, int> open = new();
	private readonly List<(Step Step, int Price)> found = new();
	private (int Number, Sign[] Signs) last = (-1, null);

	public Spot Goal { get; }
	public Body Body { get; }

	/// <summary>Places whose way is known.</summary>
	public int Count { get; private set; }

	/// <summary>It has seen every place from which the goal can be reached.</summary>
	public bool IsComplete => open.Count == 0;

	/// <summary>For whoever keeps it: the last update in which it was useful.</summary>
	public int LastUse { get; set; }

	public Field(Terrain terrain, Body body, Spot goal)
	{
		(this.terrain, Body, Goal, steps) = (terrain, body, goal, new Steps(terrain, body));
		if (!steps.CanBe(goal) && !steps.CanHang(goal))
			return;
		At(goal).Price = 1;
		open.Enqueue(goal, 1);
	}

	private int VersionOf(int square) => Body.OpensDoors ? terrain.ShapeOf(square) : terrain.VersionOf(square);

	private ref Sign At(Spot spot)
	{
		int number = terrain.NumberOf(spot.X, spot.Y);
		if (number != last.Number)
		{
			if (!squares.TryGetValue(number, out Sign[] signs))
			{
				squares[number] = signs = new Sign[Terrain.Size * Terrain.Size];
				for (int i = 0; i < 9; i++)
				{
					(int x, int y) = (spot.X + (i % 3 - 1) * Terrain.Size, spot.Y + (i / 3 - 1) * Terrain.Size);
					if (terrain.Contains(x, y))
						versions.TryAdd(terrain.NumberOf(x, y), VersionOf(terrain.NumberOf(x, y)));
				}
			}
			last = (number, signs);
		}
		return ref last.Signs[(spot.Y & Mask) << Terrain.Shift | spot.X & Mask];
	}

	/// <summary>Grows by some places.</summary>
	/// <returns>How many it really looked at.</returns>
	public int Grow(int places)
	{
		int looked = 0;
		while (looked < places && open.TryDequeue(out Spot spot, out int price))
		{
			ref Sign sign = ref At(spot);
			if (sign.IsDone || price != sign.Price)
				continue; // A shorter way was found in the meantime.
			sign.IsDone = true;
			(looked, Count) = (looked + 1, Count + 1);
			steps.To(spot, sign.How, found);
			foreach ((Step step, int more) in found)
			{
				ref Sign other = ref At(step.Spot);
				if (other.IsDone || other.Price != 0 && other.Price <= price + more)
					continue;
				other = new Sign { Price = price + more, X = (sbyte)(spot.X - step.Spot.X), Y = (sbyte)(spot.Y - step.Spot.Y), How = step.How };
				open.Enqueue(step.Spot, other.Price);
			}
		}
		return looked;
	}

	/// <summary>The price of the way from here, or null when it is not known yet.</summary>
	public int? PriceFrom(Spot spot) => terrain.Contains(spot.X, spot.Y) && squares.ContainsKey(terrain.NumberOf(spot.X, spot.Y)) && At(spot) is { IsDone: true } sign ? sign.Price - 1 : null;

	/// <summary>Where to go from here, for somebody who walks right behind the field, such as a crowd.</summary>
	/// <param name="price">Of the whole way.</param>
	public bool TryNext(Spot spot, out Step next, out int price)
	{
		(next, price) = (default, 0);
		if (!terrain.Contains(spot.X, spot.Y) || !squares.ContainsKey(terrain.NumberOf(spot.X, spot.Y)))
			return false;
		Sign sign = At(spot);
		if (!sign.IsDone)
			return false;
		(next, price) = (new Step(new Spot(spot.X + sign.X, spot.Y + sign.Y), sign.How), sign.Price - 1);
		return true;
	}

	/// <summary>The next steps from here to the goal, without the place itself.</summary>
	public void Read(Spot from, int count, List<Step> way)
	{
		way.Clear();
		for (Spot spot = from; way.Count < count && spot != Goal && PriceFrom(spot) != null;)
		{
			Sign sign = At(spot);
			spot = new Spot(spot.X + sign.X, spot.Y + sign.Y);
			way.Add(new Step(spot, sign.How));
		}
	}

	/// <summary>False as soon as the ground has changed anywhere on it.</summary>
	public bool IsUpToDate()
	{
		foreach ((int number, int version) in versions)
		{
			if (VersionOf(number) != version)
				return false;
		}
		return true;
	}
}
