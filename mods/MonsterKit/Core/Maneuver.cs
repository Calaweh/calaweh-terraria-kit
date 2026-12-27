using System;
using System.Collections.Generic;

namespace MonsterKit.Core;

/// <summary>How long the parts of a joint attack take, in updates (60 per second).</summary>
/// <param name="GatherLimit">After this long, those who are ready attack without the others.</param>
/// <param name="Windup">Warning for the players.</param>
// A class, because `new Timing()` of a struct would ignore these defaults and make everything 0.
public sealed record Timing(int GatherLimit = 420, int Windup = 45, int Strike = 60, int Rest = 120);

/// <summary>
/// Lets a group attack at the same moment: everyone gathers, and only when all are ready they wind up and strike together.
/// Runs on the server. Everyone's order changes in the same update.
/// </summary>
public sealed class Maneuver(Timing timing)
{
	private readonly HashSet<MonsterKey> attackers = new();
	private int time;

	public Role Phase { get; private set; } = Role.Gather;

	/// <summary>The time to gather is over and nobody has reached their place.</summary>
	public bool IsStuck(ReadOnlySpan<(MonsterKey Key, bool Ready)> members)
	{
		if (Phase != Role.Gather || time < timing.GatherLimit)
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
				int ready = 0;
				foreach ((_, bool isReady) in members)
					ready += isReady ? 1 : 0;
				if (ready == 0 || ready < members.Length && time < timing.GatherLimit)
					return;
				foreach ((MonsterKey key, bool isReady) in members)
				{
					if (isReady)
						attackers.Add(key);
				}
				Start(Role.Windup);
				break;
			case Role.Windup when time >= timing.Windup:
				Start(Role.Strike);
				break;
			case Role.Strike when time >= timing.Strike:
				Start(Role.Rest);
				break;
			case Role.Rest when time >= timing.Rest:
				Start(Role.Gather);
				break;
		}
	}

	/// <summary>Those who were not ready in time keep trying to reach their place.</summary>
	public Role RoleOf(MonsterKey monster)
		=> Phase is Role.Windup or Role.Strike && !attackers.Contains(monster) ? Role.Gather : Phase;

	private void Start(Role phase)
	{
		Phase = phase;
		time = 0;
		if (phase is Role.Rest or Role.Gather)
			attackers.Clear();
	}
}
