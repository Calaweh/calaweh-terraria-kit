using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

/// <summary>Monsters that appear separately find each other, and their logic changes with their company. No real monster is needed for this.</summary>
public static class GroupTests
{
	private const int A = 0, B = 1, C = 2;
	private static readonly Timing Partly = new(Rest: 180), Complete = new(Strike: 70, Rest: 150);

	private sealed class Field
	{
		public readonly Commander Commander = new(3);
		public readonly Groups Groups;
		public readonly GroupRules Rules = new();
		public readonly Band Band = new(new[] { A, A, B, C, C }, Partly, Complete);
		public MonsterState[] Monsters;
		public Member[] Members;
		public Order[] Orders;
		public PlayerState[] Players = { new(0, Vector2.Zero) };

		public Field(params (int Kind, float X)[] monsters)
		{
			Groups = new Groups(Commander, Rules);
			for (int i = 0; i < Band.Stations.Length; i++)
				Band.Stations[i] = 10 + i;
			Monsters = monsters.Select((m, i) => new MonsterState(new MonsterKey(i, 1), new Vector2(m.X, -100), Vector2.Zero)).ToArray();
			Members = monsters.Select(m => new Member { Band = Band, Kind = m.Kind, CanFlock = m.Kind == C, CanLearn = m.Kind == C, OwnAttack = new JointAttack(new Timing()), OwnStation = m.Kind }).ToArray();
			foreach (Member member in Members)
				member.ActAlone(Strategy.Own);
			Orders = new Order[monsters.Length];
		}

		public Field Run(int updates, bool ready = false)
		{
			for (int n = 0; n < updates; n++)
			{
				Groups.Update(Monsters, Members, Players);
				Commander.Update(Monsters, Members, Players, Orders);
				for (int i = 0; i < Members.Length; i++)
					Members[i].Ready = Orders[i].Role is Role.Gather or Role.Windup or Role.Strike && ready;
			}
			return this;
		}

		public void Kill(params int[] slots)
		{
			bool[] stays = Monsters.Select(m => !slots.Contains(m.Key.Slot)).ToArray();
			Monsters = Monsters.Where((_, i) => stays[i]).ToArray();
			Members = Members.Where((_, i) => stays[i]).ToArray();
			Orders = Orders.Where((_, i) => stays[i]).ToArray();
		}

		public void Place(int i, float x) => Monsters[i] = Monsters[i] with { Position = new Vector2(x, -100) };

		public string Logic => string.Join(" ", Members.Select(m => m.Strategy));
	}

	private static Field Five() => new((A, -100), (A, 100), (B, 0), (C, 50), (C, -50));

	[Test("F15")]
	public static void Five_that_fit_become_one_complete_team()
	{
		Field field = Five().Run(1);
		Check.True(field.Members.All(m => m.Strategy == Strategy.Team && m.Group == field.Members[0].Group), "teams: " + field.Logic);
		Check.Equal("10 11 12 13 14", string.Join(" ", field.Members.Select(m => m.Station).Order()), "stations");
		field.Run(3, ready: true);
		Check.True(field.Orders.All(o => o.Role == Role.Windup), "not all begin the special attack together");
	}

	[Test("F15")]
	public static void Alone_or_far_away_it_keeps_its_own_logic()
		=> Check.Equal("Own Own", new Field((A, 0), (B, 700)).Run(100).Logic, "logic");

	[Test("F15")]
	public static void Those_without_a_seat_stay_out()
	{
		Field field = new Field((B, 0), (B, 10), (B, 20)).Run(100);
		Check.Equal("Own Own Own", field.Logic, "three of a kind for which there is one seat");
	}

	[Test("F15")]
	public static void Who_joins_while_attacking_finishes_that_attack_first()
	{
		Field field = new Field((A, 0), (B, 5000));
		field.Members[1].ActAlone(Strategy.Team); // So the second has no attack of its own.
		field.Members[1].Strategy = Strategy.Own;
		field.Run(20, ready: true);
		Check.Equal(Role.Windup, field.Orders[0].Role, "the first attacks alone");
		field.Place(1, 50);
		field.Run(30, ready: true);
		Check.Equal("Team Team", field.Logic, "logic");
		Check.Equal(Role.Strike, field.Run(5, ready: true).Orders[0].Role, "its own attack goes on");
		Check.Equal(field.Members[0].Group.Attack.Target, field.Run(80).Orders[0].Target, "then it obeys the team");
	}

	[Test("F15")]
	public static void Two_small_teams_become_a_large_one()
	{
		Field field = new Field((A, 0), (A, 50), (B, 900), (C, 950)).Run(200);
		Check.True(field.Members[0].Group != field.Members[2].Group, "teams far apart are one");
		field.Place(2, 100);
		field.Place(3, 150);
		field.Run(260);
		Check.True(field.Members.All(m => m.Group == field.Members[0].Group && m.Group.Size == 4), "teams: " + string.Join(" ", field.Members.Select(m => m.Group?.Size ?? 1)));
	}

	[Test("F15")]
	public static void A_death_changes_the_logic_of_the_others_at_once()
	{
		Field field = Five().Run(1);
		field.Kill(0, 1);
		field.Run(2);
		Check.Equal("Team Team Team", field.Logic, "three left");
		field.Kill(2, 3);
		field.Run(3);
		Check.Equal("Brain", field.Logic, "the last one, which can fly by brain");

		field = Five().Run(1);
		field.Kill(1, 2, 3, 4);
		field.Run(3);
		Check.Equal("Own", field.Logic, "the last one, which has no brain");
	}

	[Test("F15")]
	public static void Who_is_led_away_leaves_the_team()
	{
		Field field = new Field((A, 0), (B, 50), (C, 100)).Run(1);
		field.Place(0, 5000);
		field.Run(220);
		Check.Equal("Own Team Team", field.Logic, "logic");
	}

	[Test("F15")]
	public static void On_the_way_around_the_player_it_still_belongs_to_the_team()
	{
		Field field = new Field((A, -300), (B, 0)).Run(1);
		field.Place(1, 420); // 720 from the other, but near the player.
		field.Run(300);
		Check.Equal("Team Team", field.Logic, "logic");
	}

	[Test("F15")]
	public static void Many_of_one_kind_flock_if_they_can()
	{
		Field field = new Field(Enumerable.Range(0, 8).Select(i => (C, i * 10f)).ToArray()).Run(1);
		Check.True(field.Members.All(m => m.Strategy == Strategy.Flock), "logic: " + field.Logic);
		Check.True(field.Orders.All(o => o.Role == Role.Free), "a flock takes no orders");
		field.Kill(0, 1, 2, 3);
		field.Run(220);
		Check.True(field.Members.All(m => m.Strategy != Strategy.Flock), "four are no flock: " + field.Logic);
	}

	[Test("F15")]
	public static void A_crowd_attacks_in_turns()
	{
		Field field = new Field(Enumerable.Range(0, 11).Select(i => (i % 2, i * 10f)).ToArray());
		var struck = new int[11];
		for (int n = 0; n < 1500; n++)
		{
			field.Run(1, ready: true);
			Check.True(field.Orders.Count(o => o.Role is Role.Gather or Role.Windup or Role.Strike) <= 3, "more than 3 attack at once");
			for (int i = 0; i < struck.Length; i++)
				struck[i] += field.Orders[i].Role == Role.Strike ? 1 : 0;
		}
		Check.True(field.Members.All(m => m.Strategy == Strategy.Directed), "logic: " + field.Logic);
		Check.True(struck.All(n => n > 0), "updates of striking: " + string.Join(" ", struck));
	}

	[Test("F15")]
	public static void A_team_that_appeared_together_stays_together()
	{
		Field field = Five();
		var squad = new Squad(LeaderLost.Promote);
		for (int i = 0; i < 2; i++)
		{
			squad.Join(field.Monsters[i].Key);
			field.Members[i].Squad = squad;
			field.Members[i].ReadyMade = true;
		}
		field.Commander.Add(squad);
		field.Run(100);
		Check.True(field.Members[0].Squad == squad && field.Members[1].Squad == squad, "it was split");
		field.Kill(0);
		field.Run(220);
		Check.True(field.Members.All(m => m.Strategy == Strategy.Team && m.Group.Size == 4), "the last one does not join the others: " + field.Logic);
	}

	[Test("N3")]
	public static void Logic_does_not_flicker_when_monsters_wander_about()
	{
		var random = new Random(5);
		Field field = new(Enumerable.Range(0, 24).Select(i => (random.Next(3), (float)random.Next(-1500, 1500))).ToArray());
		int changes = 0;
		Strategy[] before = field.Members.Select(m => m.Strategy).ToArray();
		const int Seconds = 120;
		for (int n = 0; n < Seconds * 60; n++)
		{
			for (int i = 0; i < field.Monsters.Length; i++)
				field.Place(i, Math.Clamp(field.Monsters[i].Position.X + random.Next(-20, 21), -1500, 1500));
			field.Run(1, ready: random.Next(3) > 0);
			for (int i = 0; i < before.Length; i++)
			{
				changes += before[i] != field.Members[i].Strategy ? 1 : 0;
				before[i] = field.Members[i].Strategy;
			}
		}
		double perMinute = changes / (before.Length * Seconds / 60.0);
		Console.WriteLine($"     {perMinute:F1} changes of logic per monster and minute");
		Check.True(perMinute <= 6, $"{perMinute:F1} changes per minute");
	}

	private static Field Horde()
	{
		var random = new Random(7);
		return new Field(Enumerable.Range(0, 200).Select(i => (random.Next(3), (float)random.Next(-6000, 6000))).ToArray())
		{
			Players = Enumerable.Range(0, 8).Select(i => new PlayerState(i, new Vector2(i * 1500 - 5000, 0))).ToArray(),
		};
	}

	[Test("N1")]
	public static void Grouping_200_monsters_takes_at_most_1_ms_per_update()
	{
		Field field = Horde().Run(1500, ready: true);
		var times = new double[1200];
		for (int i = 0; i < times.Length; i++)
		{
			long start = Stopwatch.GetTimestamp();
			field.Run(1, ready: true);
			times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
		}
		Array.Sort(times);
		Console.WriteLine($"     grouping and orders for 200 monsters: median {times[600]:F3} ms, p99 {times[1188]:F3} ms");
		Check.True(times[1188] <= 1, $"p99 is {times[1188]:F2} ms");
	}

	[Test("N2")]
	public static void Settled_groups_create_no_garbage()
	{
		Field field = Horde().Run(1500);
		long before = GC.GetAllocatedBytesForCurrentThread();
		field.Run(300);
		Check.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "bytes allocated in 300 updates");
	}
}
