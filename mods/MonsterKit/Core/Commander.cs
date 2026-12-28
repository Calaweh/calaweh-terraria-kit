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

	/// <summary>False for a monster that has just appeared.</summary>
	public bool Welcomed;

	/// <summary>How it attacks when no squad tells it to, if it has a tactic of its own.</summary>
	public JointAttack OwnAttack;
	public int OwnStation = -1;

	/// <summary>The logic it uses now. <see cref="Groups"/> changes it.</summary>
	public Strategy Strategy;

	/// <summary>The monsters it works with when it meets them, or null.</summary>
	public Band Band;
	public int Kind;
	public bool CanFlock, CanLearn;

	/// <summary>The team it has joined, or null.</summary>
	public Group Group;

	/// <summary>It appeared together with its squad and stays with it until it is the last one.</summary>
	public bool ReadyMade;

	/// <summary>It has joined a team in the middle of its own attack, which it carries out first.</summary>
	public bool Finishing;

	/// <summary>Warns or attacks at the moment.</summary>
	public bool Busy;

	/// <summary>Updates until it may change its logic again.</summary>
	public int Held;

	/// <summary>Leaves squad and team behind.</summary>
	public void ActAlone(Strategy strategy)
	{
		bool attacks = strategy is Strategy.Own or Strategy.Directed;
		Strategy = strategy;
		Group = null;
		Squad = null;
		ReadyMade = Finishing = false;
		JointAttack = attacks ? OwnAttack : null;
		Station = attacks ? OwnStation : -1;
		OwnAttack?.Restart(); // It may have stopped in the middle, and players need the whole warning.
	}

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
			bool turns = member.Strategy == Strategy.Directed;
			if (member.Finishing)
			{
				member.OwnAttack.Report(monsters[i], member.Ready);
				member.OwnAttack.Update(players);
				if (member.OwnAttack.OrderFor(monsters[i].Key, 0).Role is Role.Windup or Role.Strike)
					continue;
				member.Finishing = false;
				member.OwnAttack.Restart();
			}
			if (!turns && InJointAttack(member, monsters[i].Key))
			{
				member.JointAttack.Report(monsters[i], member.Ready);
				if (!attacks.Contains(member.JointAttack))
					attacks.Add(member.JointAttack);
			}
			else if (member.InPool || turns) // Otherwise the pool would wait for the attack of a monster that listens to someone else.
				pool[pooled++] = monsters[i];
		}
		foreach (JointAttack attack in attacks)
			attack.Update(players);
		director.Update(pool.AsSpan(0, pooled), players);
		TakeTurns(monsters, members, players);

		for (int i = 0; i < monsters.Length; i++)
		{
			MonsterKey key = monsters[i].Key;
			if (members[i].Finishing)
			{
				orders[i] = members[i].OwnAttack.OrderFor(key, members[i].OwnStation);
				members[i].Busy = true;
				continue;
			}
			Order joint = InJointAttack(members[i], key) ? members[i].JointAttack.OrderFor(key, members[i].Station) : default;
			orders[i] = joint.Role != Role.Free ? joint : Order.Combine(director.OrderFor(key), members[i].Squad?.OrderFor(key) ?? default);
			members[i].Busy = orders[i].Role is Role.Windup or Role.Strike;
		}
	}

	/// <summary>Whom the director tells to attack carries out its own tactic once. Then it is the turn of another.</summary>
	private void TakeTurns(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players)
	{
		for (int i = 0; i < monsters.Length; i++)
		{
			JointAttack attack = members[i].JointAttack;
			if (members[i].Strategy != Strategy.Directed || attack == null)
				continue;

			Order order = director.OrderFor(monsters[i].Key);
			if (order.Role == Role.Attack)
			{
				attack.Report(monsters[i], members[i].Ready);
				attack.Update(Only(players, order.Target));
				if (!attack.IsResting)
					continue;
				director.EndTurn(monsters[i].Key);
			}
			attack.Restart();
		}
	}

	private static ReadOnlySpan<PlayerState> Only(ReadOnlySpan<PlayerState> players, int index)
	{
		for (int i = 0; i < players.Length; i++)
		{
			if (players[i].Index == index)
				return players.Slice(i, 1);
		}
		return default;
	}

	// A squad that broke up no longer attacks together.
	private static bool InJointAttack(Member member, MonsterKey key) => member.JointAttack != null && member.Station >= 0 && (member.Squad == null || member.Squad.Has(key));
}
