using System;
using System.Collections.Generic;

namespace MonsterKit.Core;

/// <summary>What the commander has to know about one monster.</summary>
public sealed class Member
{
	/// <summary>The pool shares its monsters out over the players.</summary>
	public bool InPool;

	public Squad Squad;
	public JointAttack JointAttack;

	/// <summary>The place in the joint attack, or -1 for a monster that only comes along.</summary>
	public int Station = -1;

	/// <summary>In place for a joint attack. The movement decides this, on the server.</summary>
	public bool Ready;
}

/// <summary>
/// The only place that gives orders. Every monster has exactly one superior at a time, in this order:
/// its squad's joint attack, the pool when it says attack, its squad's leader, the pool. Without any it acts alone.
/// </summary>
public sealed class Commander(int attackersPerPlayer, int interval = 30)
{
	private readonly Director director = new(attackersPerPlayer, interval);
	private readonly List<Squad> squads = new();
	private readonly List<JointAttack> attacks = new();
	private readonly MonsterState[] pool = new MonsterState[Director.MaxMonsters];

	public bool HasSquads => squads.Count > 0;

	public void Add(Squad squad) => squads.Add(squad);

	/// <summary>Call once per update. All lists except <paramref name="players"/> have the same order.</summary>
	public void Update(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players, Span<Order> orders)
	{
		for (int i = squads.Count - 1; i >= 0; i--)
		{
			squads[i].Update(monsters);
			if (squads[i].Leader == null)
				squads.RemoveAt(i);
		}

		int pooled = 0;
		attacks.Clear();
		for (int i = 0; i < monsters.Length; i++)
		{
			Member member = members[i];
			if (InJointAttack(member, monsters[i].Key))
			{
				member.JointAttack.Report(monsters[i], member.Ready);
				if (!attacks.Contains(member.JointAttack))
					attacks.Add(member.JointAttack);
			}
			else if (member.InPool) // Otherwise the pool would wait for the attack of a monster that listens to someone else.
				pool[pooled++] = monsters[i];
		}
		foreach (JointAttack attack in attacks)
			attack.Update(players);
		director.Update(pool.AsSpan(0, pooled), players);

		for (int i = 0; i < monsters.Length; i++)
		{
			MonsterKey key = monsters[i].Key;
			Order joint = InJointAttack(members[i], key) ? members[i].JointAttack.OrderFor(key, members[i].Station) : default;
			orders[i] = joint.Role != Role.Free ? joint : Order.Combine(director.OrderFor(key), members[i].Squad?.OrderFor(key) ?? default);
		}
	}

	// A squad that broke up no longer attacks together.
	private static bool InJointAttack(Member member, MonsterKey key) => member.JointAttack != null && member.Station >= 0 && member.Squad.Has(key);
}
