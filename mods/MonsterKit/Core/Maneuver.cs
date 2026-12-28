using System;
using System.Collections.Generic;

namespace MonsterKit.Core;

/// <summary>How long the parts of a joint attack take, in updates (60 per second).</summary>
/// <param name="GatherLimit">After this long, those who are ready attack without waiting for the others.</param>
/// <param name="Windup">Warning for the players.</param>
/// <param name="GiveUp">After this long without anyone being ready, the group goes for another player, if there is one.</param>
// A class, because `new Timing()` of a struct would ignore these defaults and make everything 0.
public sealed record Timing(int GatherLimit = 150, int Windup = 45, int Strike = 60, int Rest = 120, int GiveUp = 420);

/// <summary>
/// Lets a group attack at the same moment: everyone gathers, and as soon as all are ready or the time is up, they wind up and
/// strike together. Those who come a little later still join the round, with a whole warning of their own.
/// Runs on the server.
/// </summary>
public sealed class Maneuver(Timing timing)
{
	private Timing timing = timing;
	// With the time at which each began its warning, so the first ones have 0.
	private readonly List<(MonsterKey Key, int Start)> attackers = new();
	private int time;

	/// <summary>What the first attackers do.</summary>
	public Role Phase { get; private set; } = Role.Gather;

	private int Length => timing.Windup + timing.Strike;

	/// <summary>Takes effect only between two attacks, so that a warning never becomes shorter.</summary>
	public void Use(Timing next)
	{
		if (Phase is Role.Gather or Role.Rest)
			timing = next;
	}

	/// <summary>For a long time nobody could reach the player.</summary>
	public bool IsStuck(ReadOnlySpan<(MonsterKey Key, bool Ready)> members)
	{
		if (Phase != Role.Gather || time < timing.GiveUp)
			return false;
		foreach ((_, bool ready) in members)
		{
			if (ready)
				return false;
		}
		return true;
	}

	/// <summary>Breaks off and gathers again.</summary>
	public void Restart() => Start(Role.Gather);

	/// <summary>Call once per update with all living members.</summary>
	public void Update(ReadOnlySpan<(MonsterKey Key, bool Ready)> members)
	{
		time++;
		switch (Phase)
		{
			case Role.Gather:
				time = Math.Min(time, Math.Max(timing.GatherLimit, timing.GiveUp)); // A group may wait for a very long time.
				int ready = 0;
				foreach ((_, bool isReady) in members)
					ready += isReady ? 1 : 0;
				if (ready == 0 || ready < members.Length && time < timing.GatherLimit)
					return;
				Start(Role.Windup);
				AddReady(members);
				break;
			case Role.Windup or Role.Strike:
				if (time < Length)
					AddReady(members);
				if (time >= attackers[^1].Start + Length)
					Start(Role.Rest);
				else if (time >= timing.Windup)
					Phase = Role.Strike;
				break;
			case Role.Rest when time >= timing.Rest:
				Start(Role.Gather);
				break;
		}
	}

	public Role RoleOf(MonsterKey monster)
	{
		if (Phase is Role.Gather or Role.Rest)
			return Phase;
		int i = Find(monster);
		if (i < 0)
			return Role.Gather; // Keeps trying to get into a good place.
		int age = time - attackers[i].Start;
		return age < timing.Windup ? Role.Windup : age < Length ? Role.Strike : Role.Rest;
	}

	private void AddReady(ReadOnlySpan<(MonsterKey Key, bool Ready)> members)
	{
		foreach ((MonsterKey key, bool ready) in members)
		{
			if (ready && Find(key) < 0)
				attackers.Add((key, time));
		}
	}

	private int Find(MonsterKey monster)
	{
		for (int i = 0; i < attackers.Count; i++)
		{
			if (attackers[i].Key == monster)
				return i;
		}
		return -1;
	}

	private void Start(Role phase)
	{
		Phase = phase;
		time = 0;
		attackers.Clear();
	}
}
