using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>One squad that carries out a tactic against one player at a time. Exists on the server only.</summary>
public sealed class JointAttack(Timing timing)
{
	private readonly Maneuver maneuver = new(timing);
	private readonly List<(MonsterKey, bool)> members = new();
	private Vector2 position;
	private int target = -1;
	private bool roundOver;

	/// <summary>Call for every living member, then <see cref="Update"/>.</summary>
	public void Report(in MonsterState monster, bool ready)
	{
		if (members.Count == 0)
			position = monster.Position;
		members.Add((monster.Key, ready));
	}

	public void Update(ReadOnlySpan<PlayerState> players)
	{
		// A round that has begun stays with its player. Another one must first get a warning of their own.
		bool lost = !Contains(players, target);
		int next = lost || roundOver ? Nearest(players, except: -1)
			: maneuver.IsStuck(CollectionsMarshal.AsSpan(members)) && Nearest(players, except: target) is >= 0 and int other ? other
			: target;
		roundOver = false;
		if (next != target)
		{
			target = next;
			maneuver.Restart(); // Those who were ready stood next to the other player.
		}
		else if (target >= 0)
		{
			Role before = maneuver.Phase;
			maneuver.Update(CollectionsMarshal.AsSpan(members));
			roundOver = before == Role.Rest && maneuver.Phase == Role.Gather;
		}
		members.Clear();
	}

	public Order OrderFor(MonsterKey monster, int station) => target < 0 ? default : new Order(maneuver.RoleOf(monster), target, station);

	private static bool Contains(ReadOnlySpan<PlayerState> players, int index)
	{
		foreach (PlayerState player in players)
		{
			if (player.Index == index)
				return true;
		}
		return false;
	}

	private int Nearest(ReadOnlySpan<PlayerState> players, int except)
	{
		int nearest = -1;
		float best = float.MaxValue;
		foreach (PlayerState player in players)
		{
			float distance = Vector2.DistanceSquared(player.Position, position);
			if (player.Index != except && distance < best)
			{
				best = distance;
				nearest = player.Index;
			}
		}
		return nearest;
	}
}
