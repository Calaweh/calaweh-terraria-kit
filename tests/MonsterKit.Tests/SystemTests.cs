using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class SystemTests
{
	private static readonly Order Free = default, Follow = new(Role.Follow, 7, 2), Attack = new(Role.Attack, 1), Surround = new(Role.Surround, 1, 3);

	[Test("F1")]
	public static void No_orders_means_acting_alone() => Check.Equal(Free, Order.Combine(Free, Free), "order");

	[Test("F5")]
	public static void Attack_order_beats_the_squad() => Check.Equal(Attack, Order.Combine(Attack, Follow), "order");

	[Test("F5")]
	public static void Squad_beats_surrounding() => Check.Equal(Follow, Order.Combine(Surround, Follow), "order");

	[Test("F5")]
	public static void Without_a_squad_the_director_decides() => Check.Equal(Surround, Order.Combine(Surround, Free), "order");

	[Test("F6")]
	public static void Result_does_not_depend_on_the_order_of_monsters()
	{
		var monsters = Horde(60);
		var shuffled = monsters.Reverse().ToArray();
		for (int i = 0; i < monsters.Length; i++)
		{
			Vector2 a = Flock.Steer(monsters, i, new FlockRules()), b = Flock.Steer(shuffled, monsters.Length - 1 - i, new FlockRules());
			Check.True(Vector2.Distance(a, b) < 0.0001f, $"monster {i} is steered differently");
		}
	}

	// Everything at once: 200 monsters, the game's maximum, in squads of 10, one flock, 8 players.
	private sealed class Battle
	{
		public MonsterState[] Monsters = Horde(200);
		public readonly PlayerState[] Players = Enumerable.Range(0, 8).Select(i => new PlayerState(i, new Vector2(i * 300, 0))).ToArray();
		private readonly Squad[] squads = Enumerable.Range(0, 20).Select(_ => new Squad(LeaderLost.Promote)).ToArray();
		private readonly Director director = new(3);
		private readonly Order[] orders = new Order[200];
		public int OrderChanges;
		public Vector2 Sum;

		public Battle()
		{
			for (int i = 0; i < Monsters.Length; i++)
				squads[i / 10].Join(Monsters[i].Key);
		}

		public void Update()
		{
			director.Update(Monsters, Players);
			foreach (Squad squad in squads)
				squad.Update(Monsters);

			var rules = new FlockRules();
			for (int i = 0; i < Monsters.Length; i++)
			{
				Order order = Order.Combine(director.OrderFor(Monsters[i].Key), squads[i / 10].OrderFor(Monsters[i].Key));
				if (order != orders[i])
				{
					orders[i] = order;
					OrderChanges++;
				}
				Sum += Flock.Steer(Monsters, i, rules);
			}
		}
	}

	private static MonsterState[] Horde(int count)
	{
		var random = new Random(7);
		return Enumerable.Range(0, count).Select(i => new MonsterState(new MonsterKey(i, 1),
			new Vector2(random.Next(2400), random.Next(600)), new Vector2(random.NextSingle() * 4 - 2, random.NextSingle() * 4 - 2), 1)).ToArray();
	}

	[Test("N1")]
	public static void Full_battle_takes_at_most_1_ms_per_update()
	{
		var battle = new Battle();
		for (int i = 0; i < 2000; i++)
			battle.Update();

		var times = new double[600];
		for (int i = 0; i < times.Length; i++)
		{
			long start = Stopwatch.GetTimestamp();
			battle.Update();
			times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		}
		Array.Sort(times);
		double p99 = times[times.Length * 99 / 100];
		Console.WriteLine($"     coordination of 200 monsters: median {times[300]:F3} ms, p99 {p99:F3} ms");
		Check.True(p99 <= 1, $"p99 is {p99:F2} ms");
	}

	[Test("N2")]
	public static void Full_battle_creates_no_garbage()
	{
		var battle = new Battle();
		for (int i = 0; i < 120; i++)
			battle.Update();

		long before = GC.GetAllocatedBytesForCurrentThread();
		for (int i = 0; i < 120; i++)
			battle.Update();
		Check.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "bytes allocated in 120 updates");
	}

	[Test("N3")]
	public static void Walking_along_with_the_players_changes_no_orders()
	{
		var battle = new Battle();
		for (int i = 0; i < 60; i++)
			battle.Update();

		battle.OrderChanges = 0;
		for (int i = 0; i < 600; i++)
		{
			for (int m = 0; m < battle.Monsters.Length; m++)
				battle.Monsters[m] = battle.Monsters[m] with { Position = battle.Monsters[m].Position + new Vector2(0.5f, 0) };
			for (int p = 0; p < battle.Players.Length; p++)
				battle.Players[p] = battle.Players[p] with { Position = battle.Players[p].Position + new Vector2(0.5f, 0) };
			battle.Update();
		}
		Check.Equal(0, battle.OrderChanges, "order changes in 10 seconds");
	}
}
