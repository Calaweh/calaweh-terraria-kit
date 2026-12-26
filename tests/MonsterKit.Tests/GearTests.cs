using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using WorldTravel.Machines;

namespace MonsterKit.Tests;

/// <summary>The gears of the World Travel mod.</summary>
public static class GearTests
{
	private static readonly Point Source = new(14, 1), First = new(10, 4), Second = new(7, 0), Third = new(3, 0), Winch = new(0, 0);

	private static Func<Point, int> Machine(int first, int second, int third)
	{
		var sizes = new Dictionary<Point, int> { [Source] = 3, [First] = first, [Second] = second, [Third] = third, [Winch] = 2 };
		return place => sizes.GetValueOrDefault(place);
	}

	[Test("L1")]
	public static void Temple_machine_has_exactly_one_solution()
	{
		var solutions = new List<string>();
		for (int code = 0; code < 64; code++)
		{
			var machine = Machine(code / 16, code / 4 % 4, code % 4);
			bool possible = new[] { First, Second, Third }.All(p => machine(p) == 0 || GearTrain.Fits(p, machine(p), machine));
			if (possible && GearTrain.Solve(Source, 1, machine).ContainsKey(Winch))
				solutions.Add($"{code / 16}{code / 4 % 4}{code % 4}");
		}
		Check.Equal("231", string.Join(" ", solutions), "sizes that drive the winch");
	}

	[Test("L1")]
	public static void Every_solution_can_be_reached_by_clicking()
	{
		int[] sizes = { 1, 2, 0 };
		Point[] places = { First, Second, Third };
		int[] wanted = { 2, 3, 1 };
		for (int i = 0; i < 3; i++)
		{
			for (int clicks = 0; sizes[i] != wanted[i]; clicks++)
			{
				Check.True(clicks < 4, $"axle {i} never gets size {wanted[i]}");
				sizes[i] = GearTrain.NextSize(places[i], Machine(sizes[0], sizes[1], sizes[2]));
			}
		}
	}

	[Test("L2")]
	public static void Neighbours_turn_the_other_way_and_small_ones_faster()
	{
		var motions = GearTrain.Solve(Source, 1, Machine(2, 3, 1));
		Check.Equal("-1.5 1 -3 1.5", string.Join(" ", new[] { First, Second, Third, Winch }.Select(p => Math.Round(motions[p].Speed, 6))), "speeds");
	}

	[Test("L2")]
	public static void Teeth_always_meet_gaps()
	{
		var machine = Machine(2, 3, 1);
		var motions = GearTrain.Solve(Source, 0.012, machine);
		Point[] row = { Source, First, Second, Third, Winch };
		foreach (double time in new[] { 0, 7, 1234, 5e7 })
		{
			for (int i = 0; i + 1 < row.Length; i++)
			{
				double direction = Math.Atan2(row[i + 1].Y - row[i].Y, row[i + 1].X - row[i].X);
				// 0 is the middle of a tooth and 0.5 the middle of a gap. Along the contact line the two run in opposite directions.
				double a = Tooth(row[i], direction), b = Tooth(row[i + 1], direction + Math.PI), sum = a + b - 0.5;
				Check.True(Math.Abs(sum - Math.Round(sum)) < 1e-3, $"gears {i} and {i + 1} collide at {time}");
			}
			double Tooth(Point place, double direction) => (direction - motions[place].AngleAt(time)) / Math.Tau * machine(place) * GearTrain.TeethPerSize;
		}
	}
}
