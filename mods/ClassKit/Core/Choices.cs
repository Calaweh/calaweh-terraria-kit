using System;
using System.Collections.Generic;

namespace ClassKit.Core;

/// <summary>
/// What a player has chosen, in order, by name. A choice that has no room, or whose mod is not loaded, is kept but has no effect.
/// So nothing is lost when the rules change or a mod is missing for a while.
/// </summary>
public sealed class Choices
{
	private readonly List<string> names = new();

	public IReadOnlyList<string> Names => names;

	/// <summary>Adds the name if there is room for it.</summary>
	/// <param name="cost">The room that a choice takes, or null when it is unknown at the moment.</param>
	public bool Add(string name, int capacity, Func<string, int?> cost)
	{
		if (names.Contains(name))
			return false;
		names.Add(name);
		if (InEffect(capacity, cost).Contains(name))
			return true;
		names.Remove(name);
		return false;
	}

	public bool Remove(string name) => names.Remove(name);

	/// <summary>The order matters for classes: the first has the greatest strength.</summary>
	public bool MoveToFront(string name)
	{
		if (!names.Remove(name))
			return false;
		names.Insert(0, name);
		return true;
	}

	public void Replace(IEnumerable<string> saved)
	{
		names.Clear();
		foreach (string name in saved)
		{
			if (!names.Contains(name))
				names.Add(name);
		}
	}

	public List<string> InEffect(int capacity, Func<string, int?> cost)
	{
		var result = new List<string>();
		foreach (string name in names)
		{
			if (cost(name) is not int room || room > capacity)
				continue;
			capacity -= room;
			result.Add(name);
		}
		return result;
	}
}
