using System;
using System.Collections.Generic;

namespace ActionKit.Core;

/// <summary>What one rule says. A single No is stronger than every Yes, and without a Yes it is a No.</summary>
public enum Verdict : byte { None, Yes, No }

/// <summary>Asks many rules, which do not know each other.</summary>
public static class Verdicts
{
	public static bool Decide<TRule, TQuestion>(IReadOnlyList<TRule> rules, in TQuestion question, Func<TRule, TQuestion, Verdict> ask)
	{
		bool isAllowed = false;
		for (int i = 0; i < rules.Count; i++)
		{
			Verdict verdict = ask(rules[i], question);
			if (verdict == Verdict.No)
				return false;
			isAllowed |= verdict == Verdict.Yes;
		}
		return isAllowed;
	}
}

/// <summary>Work that is done a few at a time, so that a lot at once does not stop the game or fill the network. The same work is not taken twice.</summary>
/// <param name="most">More than this many are refused.</param>
public sealed class Backlog<TKey, TWork>(int most) where TKey : notnull
{
	private readonly Queue<(TKey Key, TWork Work)> queue = new();
	private readonly HashSet<TKey> known = new();

	public int Count => queue.Count;

	public bool Add(TKey key, TWork work)
	{
		if (queue.Count >= most || !known.Add(key))
			return false;
		queue.Enqueue((key, work));
		return true;
	}

	/// <param name="count">How many that really did something. Those that were in vain are free, up to ten times as many.</param>
	public void Do(int count, Func<TKey, TWork, bool> action)
	{
		for (int looks = count * 10; count > 0 && looks > 0 && queue.TryDequeue(out var next); looks--)
		{
			known.Remove(next.Key);
			if (action(next.Key, next.Work))
				count--;
		}
	}

	public void Clear()
	{
		queue.Clear();
		known.Clear();
	}
}
