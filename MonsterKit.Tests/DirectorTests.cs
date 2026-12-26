using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class DirectorTests
{
	private const int Interval = 30;

	private static readonly PlayerState Left = new(0, new Vector2(0, 0));
	private static readonly PlayerState Right = new(1, new Vector2(10000, 0));

	private static MonsterState[] Crowd(int count, float x, int firstSlot = 0) => Enumerable.Range(firstSlot, count)
		.Select(i => new MonsterState(new MonsterKey(i, 1), new Vector2(x + i * 20, 0), Vector2.Zero)).ToArray();

	private static void Decide(Director director, MonsterState[] monsters, params PlayerState[] players)
	{
		for (int i = 0; i < Interval; i++)
			director.Update(monsters, players);
	}

	private static MonsterKey[] Attackers(Director director, IEnumerable<MonsterState> monsters, int player) => monsters
		.Where(m => director.OrderFor(m.Key) is { Role: Role.Attack } order && order.Target == player).Select(m => m.Key).ToArray();

	[Test("F3")]
	public static void Limits_attackers_and_the_rest_surround()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(20, 100);
		Decide(director, monsters, Left);
		Check.Equal(3, Attackers(director, monsters, 0).Length, "attackers");
		Check.Equal(17, monsters.Count(m => director.OrderFor(m.Key).Role == Role.Surround), "surrounding");
	}

	[Test("F3")]
	public static void Fewer_monsters_than_the_limit_all_attack()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(2, 100);
		Decide(director, monsters, Left);
		Check.Equal(2, Attackers(director, monsters, 0).Length, "attackers");
	}

	[Test("F3")]
	public static void Each_player_is_handled_by_the_nearest_monsters()
	{
		var director = new Director(3, Interval);
		var near = Crowd(10, 100);
		var far = Crowd(10, 9000, firstSlot: 10);
		var all = near.Concat(far).ToArray();
		Decide(director, all, Left, Right);
		Check.Equal(3, Attackers(director, near, 0).Length, "attackers of the left player");
		Check.Equal(3, Attackers(director, far, 1).Length, "attackers of the right player");
	}

	[Test("F3")]
	public static void Dead_attacker_is_replaced_within_one_interval()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(10, 100);
		Decide(director, monsters, Left);
		MonsterKey dead = Attackers(director, monsters, 0)[0];
		monsters = monsters.Where(m => m.Key != dead).ToArray();
		Decide(director, monsters, Left);
		Check.Equal(3, Attackers(director, monsters, 0).Length, "attackers");
		Check.Equal(Role.Free, director.OrderFor(dead).Role, "the dead monster's order");
	}

	[Test("F3")]
	public static void Orders_against_a_player_who_left_end_at_once()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(10, 100);
		Decide(director, monsters, Left, Right);
		director.Update(monsters, new[] { Left, Right }); // Now the next decision is still far away.
		director.Update(monsters, new[] { Right });
		Check.True(monsters.All(m => director.OrderFor(m.Key) is var o && (o.Role == Role.Free || o.Target == Right.Index)), "a monster still targets the player who left");
	}

	[Test("F3")]
	public static void New_monster_in_a_dead_attackers_slot_gets_no_old_order()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(10, 100);
		Decide(director, monsters, Left);
		MonsterKey dead = Attackers(director, monsters, 0)[0];
		Check.Equal(Role.Free, director.OrderFor(dead with { Spawn = 2 }).Role, "the new monster's order");
	}

	[Test("F3")]
	public static void No_players_means_no_orders()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(10, 100);
		Decide(director, monsters, Left);
		director.Update(monsters, new[] { Left });
		director.Update(monsters, Array.Empty<PlayerState>());
		Check.True(monsters.All(m => director.OrderFor(m.Key).Role == Role.Free), "a monster still has an order");
	}

	[Test("N3")]
	public static void Attackers_do_not_swap_when_monsters_pass_each_other()
	{
		var director = new Director(3, Interval);
		var monsters = Crowd(20, 100);
		Decide(director, monsters, Left);
		var before = Attackers(director, monsters, 0);
		var reversed = monsters.Select((m, i) => m with { Position = monsters[^(i + 1)].Position }).ToArray();
		Decide(director, reversed, Left);
		Check.True(before.ToHashSet().SetEquals(Attackers(director, reversed, 0)), "attackers changed although all are alive");
	}
}
