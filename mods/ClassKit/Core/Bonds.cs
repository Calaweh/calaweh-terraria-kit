using System;
using System.Collections.Generic;

namespace ClassKit.Core;

/// <summary>Which bonds connect two classes. Worked out once, because it is needed for every pair of players all the time.</summary>
public sealed class BondTable
{
	private readonly int[,][] bonds;

	public BondTable(int classCount, int bondCount, Func<int, int, int, bool> connects)
	{
		bonds = new int[classCount, classCount][];
		var found = new List<int>();
		for (int giver = 0; giver < classCount; giver++)
		{
			for (int receiver = 0; receiver < classCount; receiver++)
			{
				found.Clear();
				for (int bond = 0; bond < bondCount; bond++)
				{
					if (connects(bond, giver, receiver))
						found.Add(bond);
				}
				bonds[giver, receiver] = found.ToArray();
			}
		}
	}

	public ReadOnlySpan<int> Between(int giver, int receiver) => bonds[giver, receiver];
}

/// <summary>Collects the bonds that reach one player. The same bond from several players counts once, with the greatest strength.</summary>
public sealed class BondCollector(int bondCount)
{
	private readonly float[] strengths = new float[bondCount];

	public void Clear() => Array.Clear(strengths);

	public void Offer(int bond, float strength) => strengths[bond] = Math.Max(strengths[bond], strength);

	/// <summary>Moves the strongest ones to the list. With equal strength the lower number wins, so all computers agree.</summary>
	public void TakeStrongest(int count, List<(int Bond, float Strength)> result)
	{
		result.Clear();
		while (result.Count < count)
		{
			int best = -1;
			for (int i = 0; i < strengths.Length; i++)
			{
				if (strengths[i] > (best < 0 ? 0 : strengths[best]))
					best = i;
			}
			if (best < 0)
				return;
			result.Add((best, strengths[best]));
			strengths[best] = 0;
		}
	}
}
