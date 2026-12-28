using System;
using System.Collections.Generic;

namespace PlaceKit.Core;

/// <summary>
/// Draws at most one of many things that rarely happen. It adds up their chances only now and then, so that each draw costs the same for ten as for ten thousand of them.
/// </summary>
public sealed class Lottery<T>
{
	private readonly List<(T What, double Until)> tickets = new();
	private double all;

	public int Count => tickets.Count;

	public void Clear()
	{
		tickets.Clear();
		all = 0;
	}

	/// <param name="chance">In each draw, from 0 to 1. What has none is left out.</param>
	public void Add(T what, double chance)
	{
		if (!(chance > 0))
			return;
		all += Math.Min(chance, 1);
		tickets.Add((what, all));
	}

	/// <param name="random">From 0 to 1.</param>
	/// <param name="what">What was drawn.</param>
	/// <returns>False when nothing happens, which is usual.</returns>
	public bool Draw(double random, out T what)
	{
		what = default;
		double number = random * Math.Max(all, 1); // When the sum is more than certain, something happens every time.
		if (number >= all)
			return false;
		int first = 0, last = tickets.Count - 1;
		while (first < last)
		{
			int middle = (first + last) / 2;
			if (number < tickets[middle].Until)
				last = middle;
			else
				first = middle + 1;
		}
		what = tickets[first].What;
		return true;
	}
}
