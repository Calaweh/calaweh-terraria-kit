using System;
using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>Commands all monsters: a few attack each player, the rest surround their nearest player.</summary>
/// <param name="interval">Updates between decisions.</param>
public sealed class Director(int attackersPerPlayer, int interval = 30)
{
	public const int MaxMonsters = 200;
	private const int MaxPlayers = 256;

	// Indexed by monster slot.
	private readonly MonsterKey[] keys = new MonsterKey[MaxMonsters];
	private readonly Order[] orders = new Order[MaxMonsters];
	private readonly bool[] alive = new bool[MaxMonsters];

	// Indexed by player.
	private readonly bool[] online = new bool[MaxPlayers];
	private readonly int[] attackers = new int[MaxPlayers];

	private int untilDecision;

	public Order OrderFor(MonsterKey monster) => keys[monster.Slot] == monster ? orders[monster.Slot] : default;

	/// <summary>Call every update; it decides only once per interval.</summary>
	public void Update(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<PlayerState> players)
	{
		// A monster without an order hunts on its own, which would be one attacker too many. So these do not wait.
		CancelOrdersAgainstAbsentPlayers(players);
		bool urgent = players.Length > 0 && AnyoneWithoutOrder(monsters);

		if (untilDecision-- > 0 && !urgent)
			return;

		untilDecision = interval - 1;
		ForgetDead(monsters);
		KeepAttackersAndSurround(monsters, players);
		foreach (PlayerState player in players)
			FillAttackers(monsters, player);
	}

	private void CancelOrdersAgainstAbsentPlayers(ReadOnlySpan<PlayerState> players)
	{
		Array.Clear(online);
		foreach (PlayerState player in players)
			online[player.Index] = true;

		for (int i = 0; i < MaxMonsters; i++)
		{
			if (!online[orders[i].Target])
				orders[i] = default;
		}
	}

	private bool AnyoneWithoutOrder(ReadOnlySpan<MonsterState> monsters)
	{
		foreach (ref readonly MonsterState monster in monsters)
		{
			if (OrderFor(monster.Key).Role == Role.Free)
				return true;
		}
		return false;
	}

	private void ForgetDead(ReadOnlySpan<MonsterState> monsters)
	{
		Array.Clear(alive);
		foreach (ref readonly MonsterState monster in monsters)
		{
			int slot = monster.Key.Slot;
			alive[slot] = true;
			if (keys[slot] != monster.Key)
			{
				keys[slot] = monster.Key;
				orders[slot] = default;
			}
		}

		for (int i = 0; i < MaxMonsters; i++)
		{
			if (!alive[i])
			{
				keys[i] = default;
				orders[i] = default;
			}
		}
	}

	private void KeepAttackersAndSurround(ReadOnlySpan<MonsterState> monsters, ReadOnlySpan<PlayerState> players)
	{
		Array.Clear(attackers);
		if (players.Length == 0)
			return;

		foreach (ref readonly MonsterState monster in monsters)
		{
			int slot = monster.Key.Slot;
			int nearest = Nearest(players, monster.Position);
			bool attacksNearest = orders[slot].Role == Role.Attack && orders[slot].Target == nearest;
			if (attacksNearest && attackers[nearest] < attackersPerPlayer)
				attackers[nearest]++;
			else
				orders[slot] = new Order(Role.Surround, nearest, slot);
		}
	}

	private void FillAttackers(ReadOnlySpan<MonsterState> monsters, PlayerState player)
	{
		while (attackers[player.Index] < attackersPerPlayer)
		{
			int closest = -1;
			float best = float.MaxValue;
			foreach (ref readonly MonsterState monster in monsters)
			{
				Order order = orders[monster.Key.Slot];
				float distance = Vector2.DistanceSquared(player.Position, monster.Position);
				if (order.Role == Role.Surround && order.Target == player.Index && distance < best)
				{
					best = distance;
					closest = monster.Key.Slot;
				}
			}

			if (closest < 0)
				return;

			orders[closest] = new Order(Role.Attack, player.Index);
			attackers[player.Index]++;
		}
	}

	private static int Nearest(ReadOnlySpan<PlayerState> players, Vector2 position)
	{
		int nearest = players[0].Index;
		float best = float.MaxValue;
		foreach (PlayerState player in players)
		{
			float distance = Vector2.DistanceSquared(player.Position, position);
			if (distance < best)
			{
				best = distance;
				nearest = player.Index;
			}
		}
		return nearest;
	}
}
