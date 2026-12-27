using System;
using System.Collections.Generic;

namespace MonsterKit.Core;

public enum LeaderLost : byte
{
	/// <summary>The member that joined first takes over.</summary>
	Promote,
	/// <summary>Everyone acts on their own from then on.</summary>
	Disband,
}

/// <summary>One monster leads the others. The first to join is the leader.</summary>
public sealed class Squad(LeaderLost whenLeaderLost)
{
	// In order of joining. Everyone keeps their place, so a death does not move the other members.
	private readonly List<(MonsterKey Key, int Place)> members = new();

	public int Count => members.Count;
	public MonsterKey? Leader => members.Count > 0 ? members[0].Key : null;

	public void Join(MonsterKey monster)
	{
		if (Find(monster) < 0)
			members.Add((monster, FreePlace()));
	}

	/// <summary>Goes its own way. If it was the leader, the next one takes over.</summary>
	public void Leave(MonsterKey monster)
	{
		int i = Find(monster);
		if (i >= 0)
			members.RemoveAt(i);
	}

	/// <summary>Removes the dead and replaces a lost leader. Call once per update.</summary>
	public void Update(ReadOnlySpan<MonsterState> alive)
	{
		for (int i = members.Count - 1; i >= 0; i--)
		{
			if (Contains(alive, members[i].Key))
				continue;

			members.RemoveAt(i);
			if (i == 0 && whenLeaderLost == LeaderLost.Disband)
				members.Clear();
		}
	}

	/// <summary><see cref="Role.Free"/> for the leader and for monsters outside the squad.</summary>
	public Order OrderFor(MonsterKey monster)
	{
		int i = Find(monster);
		return i <= 0 ? default : new Order(Role.Follow, members[0].Key.Slot, members[i].Place);
	}

	public bool Has(MonsterKey monster) => Find(monster) >= 0;

	private int FreePlace()
	{
		int place = 0;
		while (members.Exists(member => member.Place == place))
			place++;
		return place;
	}

	private int Find(MonsterKey monster)
	{
		for (int i = 0; i < members.Count; i++)
		{
			if (members[i].Key == monster)
				return i;
		}
		return -1;
	}

	private static bool Contains(ReadOnlySpan<MonsterState> alive, MonsterKey key)
	{
		foreach (ref readonly MonsterState monster in alive)
		{
			if (monster.Key == key)
				return true;
		}
		return false;
	}
}
