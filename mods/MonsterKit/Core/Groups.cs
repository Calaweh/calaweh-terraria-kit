using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>Which of the five kinds of logic a monster uses now. It can change at any time, see <see cref="Groups"/>.</summary>
public enum Strategy : byte
{
	/// <summary>What the author of the monster chose.</summary>
	Own,
	/// <summary>One leads, and all attack together.</summary>
	Team,
	/// <summary>The director lets a few attack at a time, in turns.</summary>
	Directed,
	/// <summary>Moves as a flock.</summary>
	Flock,
	/// <summary>Uses its trained brain.</summary>
	Brain,
}

/// <summary>Distances in pixels, times in updates.</summary>
/// <param name="Join">Monsters this close find each other.</param>
/// <param name="Leave">Farther away than this from all others and from their player, a monster is on its own again. More than Join, or they would keep changing.</param>
/// <param name="Hold">After a change a monster keeps its logic for at least this long, unless its group is gone.</param>
/// <param name="CrowdRange">Monsters this close to a player count for the crowd around them.</param>
public sealed record GroupRules(float Join = 400, float Leave = 640, int Interval = 30, int Hold = 180, float CrowdRange = 1000);

/// <summary>Monsters that work together when they meet.</summary>
/// <param name="kinds">The kind of monster for each seat, for example 0, 0, 1 for two mages and an archer.</param>
/// <param name="partly">For a team with empty seats.</param>
/// <param name="complete">For a team in which every seat is taken.</param>
/// <param name="swarm">So many of one kind form a flock.</param>
/// <param name="crowd">With more than this around one player, they take turns.</param>
public sealed class Band(int[] kinds, Timing partly, Timing complete, int swarm = 8, int crowd = 10)
{
	public int[] Kinds => kinds;
	public Timing Partly => partly;
	public Timing Complete => complete;
	public int Swarm => swarm;
	public int Crowd => crowd;

	/// <summary>The number of the station of each seat.</summary>
	public int[] Stations { get; } = new int[kinds.Length];
}

/// <summary>A team that came together by itself.</summary>
public sealed class Group(Band band)
{
	private readonly MonsterKey[] seats = new MonsterKey[band.Kinds.Length];

	public Band Band => band;
	public Squad Squad { get; } = new(LeaderLost.Promote);
	public JointAttack Attack { get; } = new(band.Partly);
	public int Size { get; private set; }

	/// <summary>An empty seat for this kind, or -1.</summary>
	public int FreeSeat(int kind)
	{
		for (int i = 0; i < seats.Length; i++)
		{
			if (seats[i] == default && band.Kinds[i] == kind)
				return i;
		}
		return -1;
	}

	public void Take(int seat, MonsterKey monster)
	{
		seats[seat] = monster;
		Squad.Join(monster);
		Size++;
		Attack.Use(Size == seats.Length ? band.Complete : band.Partly);
	}

	public void Leave(MonsterKey monster)
	{
		Squad.Leave(monster);
		RemoveMissing();
	}

	/// <summary>Empties the seats of those whom the squad no longer has.</summary>
	public void RemoveMissing()
	{
		Size = 0;
		for (int i = 0; i < seats.Length; i++)
		{
			if (seats[i] != default && !Squad.Has(seats[i]))
				seats[i] = default;
			Size += seats[i] == default ? 0 : 1;
		}
		Attack.Use(Size == seats.Length ? band.Complete : band.Partly);
	}
}

/// <summary>
/// Watches which monsters are near each other and changes their logic to fit. Runs on the server, twice per second.
/// It only decides who belongs together; the orders still come from the <see cref="Commander"/>.
/// The first of these that is true decides:
/// <list type="number">
/// <item>many of one kind are together: <see cref="Strategy.Flock"/>, for those that can;</item>
/// <item>too many are around one player: <see cref="Strategy.Directed"/>;</item>
/// <item>a team has room for it: <see cref="Strategy.Team"/>, with a special attack once the team is complete;</item>
/// <item>its company is gone: <see cref="Strategy.Brain"/>, for those that have one;</item>
/// <item>otherwise <see cref="Strategy.Own"/>.</item>
/// </list>
/// </summary>
public sealed class Groups(Commander commander, GroupRules rules)
{
	private readonly List<Group> groups = new();
	private readonly int[] crowds = new int[256];
	private int untilCheck;

	public void Update(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players)
	{
		foreach (Member member in members)
			member.Held = Math.Max(0, member.Held - 1);
		if (untilCheck-- > 0 && !SomeoneDied())
			return;
		untilCheck = rules.Interval - 1;

		foreach (Group group in groups)
			group.RemoveMissing();
		CountCrowds(monsters, members, players);
		for (int i = 0; i < monsters.Length; i++)
		{
			Member member = members[i];
			if (member.Band == null || member.Busy) // Nobody breaks off an attack that players have been warned of.
				continue;
			if (member.ReadyMade && !IsLast(member, monsters[i].Key))
				continue;
			if (member.ReadyMade)
				BeAlone(member);
			if (member.Held == 0)
				Choose(i, monsters, members, players);
		}
		for (int i = 0; i < monsters.Length; i++)
		{
			if (members[i].Group is { Size: 1 } && !members[i].Busy)
			{
				members[i].Group.Leave(monsters[i].Key);
				BeAlone(members[i]);
			}
		}
		groups.RemoveAll(static group => group.Size == 0);
	}

	private void Choose(int self, ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players)
	{
		Member me = members[self];
		MonsterKey key = monsters[self].Key;
		bool flocks = me.Strategy == Strategy.Flock, directed = me.Strategy == Strategy.Directed;
		// What has begun ends only when clearly fewer are left.
		if (me.CanFlock && SameKindNear(self, monsters, members, flocks ? rules.Leave : rules.Join) >= (flocks ? me.Band.Swarm * 2 / 3 : me.Band.Swarm))
		{
			Follow(me, key, Strategy.Flock);
			return;
		}
		int player = NearestPlayer(monsters[self].Position, players, rules.CrowdRange);
		if (player >= 0 && crowds[player] > (directed ? me.Band.Crowd * 2 / 3 : me.Band.Crowd))
		{
			Follow(me, key, Strategy.Directed);
			return;
		}
		if (flocks || directed)
			BeAlone(me);
		if (me.Group != null && IsLost(self, monsters, members, players))
		{
			me.Group.Leave(key);
			BeAlone(me);
			me.Held = rules.Hold;
		}
		else
			FindTeam(self, monsters, members);
	}

	/// <summary>
	/// Moves to the largest team in reach with a seat for this monster. Only to one at least as large as its own team, so the
	/// teams can only grow by this and nobody goes back and forth.
	/// </summary>
	private void FindTeam(int self, ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members)
	{
		Member me = members[self];
		int mine = me.Group?.Size ?? 1, best = -1, bestSize = mine - 1;
		for (int i = 0; i < monsters.Length; i++)
		{
			Member other = members[i];
			if (i == self || other.Band != me.Band || Vector2.DistanceSquared(monsters[i].Position, monsters[self].Position) > rules.Join * rules.Join)
				continue;
			int size = other.Group?.Size ?? 1;
			bool open = other.Group != null
				? other.Group != me.Group && other.Group.FreeSeat(me.Kind) >= 0
				: me.Group == null && !other.ReadyMade && other.Held == 0 && other.Strategy is Strategy.Own or Strategy.Brain && other.Group == null && FitTogether(me, other);
			if (open && size > bestSize)
			{
				best = i;
				bestSize = size;
			}
		}
		if (best < 0)
			return;

		Group team = members[best].Group;
		if (team == null)
		{
			team = new Group(me.Band);
			groups.Add(team);
			commander.Add(team.Squad);
			Join(team, members[best], monsters[best].Key);
		}
		me.Group?.Leave(monsters[self].Key);
		Join(team, me, monsters[self].Key);
	}

	private void Join(Group team, Member member, MonsterKey key)
	{
		int seat = team.FreeSeat(member.Kind);
		team.Take(seat, key);
		member.Group = team;
		member.Squad = team.Squad;
		member.JointAttack = team.Attack;
		member.Station = member.Band.Stations[seat];
		member.Finishing = member.Busy;
		if (!member.Busy)
			member.OwnAttack?.Restart();
		member.Strategy = Strategy.Team;
		member.Held = rules.Hold;
	}

	private void Follow(Member member, MonsterKey key, Strategy strategy)
	{
		if (member.Strategy == strategy)
			return;
		member.Group?.Leave(key);
		member.ActAlone(strategy);
		member.Held = rules.Hold;
	}

	// Not held: whoever has just lost its company may join another at once.
	private static void BeAlone(Member member) => member.ActAlone(member.CanLearn ? Strategy.Brain : Strategy.Own);

	private bool SomeoneDied()
	{
		foreach (Group group in groups)
		{
			if (group.Squad.Count < group.Size)
				return true;
		}
		return false;
	}

	private static bool IsLast(Member member, MonsterKey key) => member.Squad == null || !member.Squad.Has(key) || member.Squad.Count == 1;

	private static bool FitTogether(Member a, Member b)
	{
		int seatsA = 0, seatsB = 0;
		foreach (int kind in a.Band.Kinds)
		{
			seatsA += kind == a.Kind ? 1 : 0;
			seatsB += kind == b.Kind ? 1 : 0;
		}
		return seatsA > 0 && seatsB > (a.Kind == b.Kind ? 1 : 0);
	}

	/// <summary>Far from all the others, and not on its way around their player either.</summary>
	private bool IsLost(int self, ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players)
	{
		float limit = rules.Leave * rules.Leave;
		Vector2 position = monsters[self].Position;
		for (int i = 0; i < monsters.Length; i++)
		{
			if (i != self && members[i].Group == members[self].Group && Vector2.DistanceSquared(monsters[i].Position, position) <= limit)
				return false;
		}
		foreach (PlayerState player in players)
		{
			if (player.Index == members[self].Group.Attack.Target && Vector2.DistanceSquared(player.Position, position) <= limit)
				return false;
		}
		return true;
	}

	private static int SameKindNear(int self, ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, float distance)
	{
		int near = 0;
		for (int i = 0; i < monsters.Length; i++)
		{
			if (members[i].Band == members[self].Band && members[i].Kind == members[self].Kind && !members[i].ReadyMade
				&& Vector2.DistanceSquared(monsters[i].Position, monsters[self].Position) <= distance * distance)
				near++;
		}
		return near;
	}

	private void CountCrowds(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<Member> members, ReadOnlySpan<PlayerState> players)
	{
		Array.Clear(crowds);
		for (int i = 0; i < monsters.Length; i++)
		{
			if (members[i].Band != null && !members[i].ReadyMade && members[i].Strategy != Strategy.Flock
				&& NearestPlayer(monsters[i].Position, players, rules.CrowdRange) is >= 0 and int player)
				crowds[player]++;
		}
	}

	private static int NearestPlayer(Vector2 position, ReadOnlySpan<PlayerState> players, float range)
	{
		int nearest = -1;
		float best = range * range;
		foreach (PlayerState player in players)
		{
			float distance = Vector2.DistanceSquared(player.Position, position);
			if (distance <= best)
			{
				best = distance;
				nearest = player.Index;
			}
		}
		return nearest;
	}
}
