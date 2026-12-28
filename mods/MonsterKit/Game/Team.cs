using System;
using System.Collections.Generic;
using System.Linq;
using MonsterKit.Core;

namespace MonsterKit.Game;

/// <summary>
/// Monsters that work together when they meet, wherever they come from. Knows roles, not monsters: any monster of any mod can take
/// a role through <see cref="MonsterTraits.Together"/>.
/// <code>
/// public static readonly Team Hunt = new(new Tactic(new Timing(), new Station(-300, 0), new Station(300, 0)), "wolf", "archer");
/// </code>
/// </summary>
public sealed class Team
{
	private readonly string[] roles;

	/// <param name="tactic">The special attack of the complete team.</param>
	/// <param name="seats">The role of the monster at each station of the tactic. A role may appear several times.</param>
	/// <param name="partly">How a team with empty seats attacks, from the same stations.</param>
	/// <param name="swarm">So many of one role form a flock, if they can.</param>
	/// <param name="crowd">With more than this around one player, they attack in turns.</param>
	public Team(Tactic tactic, string[] seats, Timing partly = null, int swarm = 8, int crowd = 10)
	{
		if (seats.Length != tactic.Stations.Count)
			throw new ArgumentException($"A team needs one role for each of its {tactic.Stations.Count} stations, not {seats.Length}.", nameof(seats));
		Tactic = tactic;
		roles = seats.Distinct().ToArray();
		Band = new Band(seats.Select(KindOf).ToArray(), partly ?? new Timing(Rest: 180), tactic.Timing, swarm, crowd);
	}

	public Team(Tactic tactic, params string[] seats) : this(tactic, seats, null)
	{
	}

	public Tactic Tactic { get; }
	public IReadOnlyList<string> Roles => roles;
	internal Band Band { get; }

	/// <summary>The number of a role, or -1.</summary>
	internal int KindOf(string role) => Array.IndexOf(roles, role);

	internal void UpdateStations()
	{
		for (int i = 0; i < Band.Stations.Length; i++)
			Band.Stations[i] = Tactic.Stations[i].Number;
	}
}

/// <summary>How a monster behaves when it meets others of its team. Leave out what it cannot do.</summary>
/// <param name="Role">One of the roles of the team.</param>
public sealed record Together(Team Team, string Role)
{
	/// <summary>How it moves when many of its role are together.</summary>
	public FlockRules? Flock { get; init; }

	/// <summary>How it goes on when it is the last one left.</summary>
	public Func<Brain> Brain { get; init; }
}
