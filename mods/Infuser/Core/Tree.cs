using System;

namespace Infuser.Core;

/// <summary>Finds a place for every talent, so that new ones from any mod need no coordinates.</summary>
public static class Tree
{
	/// <param name="parents">For each talent the number of the one it needs, or -1. Circles are cut.</param>
	/// <returns>Column and row of each. Everything stands in the middle above what needs it, and nothing overlaps.</returns>
	public static (float Column, int Row)[] Place(int[] parents)
	{
		var places = new (float, int)[parents.Length];
		var done = new bool[parents.Length];
		int next = 0;
		for (int i = 0; i < parents.Length; i++)
		{
			if (parents[i] < 0)
				Put(i, 0);
		}
		for (int i = 0; i < parents.Length; i++)
		{
			if (!done[i])
				Put(i, 0);
		}
		return places;

		float Put(int i, int row)
		{
			done[i] = true;
			float first = -1, last = -1;
			for (int child = 0; child < parents.Length; child++)
			{
				if (parents[child] != i || done[child])
					continue;
				last = Put(child, row + 1);
				first = first < 0 ? last : first;
			}
			float column = first < 0 ? next++ : (first + last) / 2;
			places[i] = (column, row);
			return column;
		}
	}
}
