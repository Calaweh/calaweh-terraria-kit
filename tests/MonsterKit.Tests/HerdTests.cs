using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CrowdKit.Core;
using PathKit.Core;

namespace MonsterKit.Tests;

/// <summary>The part of CrowdKit that needs no game.</summary>
public static class HerdTests
{
	private const int Width = 1200, Height = 240, Floor = 120;

	/// <summary>Hills, and a cliff of 14 rows with a rope at column 600. The right side is higher.</summary>
	private static Terrain Land(Func<int, int, Cell> also = null)
	{
		int Ground(int x) => Floor + (int)(Math.Sin(x / 17.0) * 4) - (x >= 600 ? 14 : 0);
		return new Terrain(Width, Height, (x, y) =>
		{
			Cell cell = y >= Ground(x) ? Cell.Wall : Cell.Air;
			if (x == 598 && y >= Ground(600) - 2 && y < Ground(598))
				cell = Cell.Rope;
			if (x is 597 or 599 or 598 && y == Ground(600))
				cell |= y < Ground(598) ? Cell.Platform : Cell.Air;
			return also?.Invoke(x, y) ?? cell;
		});
	}

	private static Spot GroundAt(Terrain terrain, int x) => new Steps(terrain, Body.Player).Below(new Spot(x, 20), 200) ?? throw new Exception("no ground at " + x);

	private static Band Fill(Herd herd, Terrain terrain, int count, int left, int right, int goal, int seed = 1)
	{
		var random = new Random(seed);
		Band band = herd.AddBand(1, Body.Player, 1.6f, GroundAt(terrain, goal));
		for (int i = 0; i < count; i++)
		{
			Spot at = GroundAt(terrain, random.Next(left, right));
			herd.Add(band, at.X * 16 + random.Next(16), at.Y * 16, 100);
		}
		return band;
	}

	private static void Run(Herd herd, int updates)
	{
		for (int i = 0; i < updates; i++)
			herd.Update(() => false);
	}

	private static IEnumerable<int> Living(Herd herd) => Enumerable.Range(0, herd.End).Where(herd.IsAlive);

	[Test("X1")]
	public static void Five_thousand_are_fast()
	{
		Terrain terrain = Land();
		var herd = new Herd(terrain, 6000);
		for (int i = 0; i < 5; i++)
			Fill(herd, terrain, 1000, 50, 1150, 100 + i * 220, i);
		Run(herd, 400);
		var best = double.MaxValue;
		for (int round = 0; round < 4; round++) // The computer may be busy with something else.
		{
			long start = Stopwatch.GetTimestamp();
			Run(herd, 200);
			best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds / 200);
		}
		Console.WriteLine($"      5000 in the crowd: {best:F2} ms for each update");
		Check.True(best < 4, $"{best:F2} ms");
	}

	[Test("X2")]
	public static void They_climb_the_rope_to_the_goal()
	{
		Terrain terrain = Land();
		var herd = new Herd(terrain, 300);
		Fill(herd, terrain, 60, 480, 560, 660);
		Run(herd, 4000);
		int there = Living(herd).Count(i => herd.X[i] > 602 * 16);
		Check.True(there == 60, $"only {there} of 60 are on the cliff");
	}

	[Test("X3")]
	public static void They_do_not_stand_inside_each_other()
	{
		Terrain terrain = Land();
		var herd = new Herd(terrain, 300);
		Fill(herd, terrain, 100, 200, 210, 400);
		Run(herd, 3000);
		int columns = Living(herd).Select(i => (int)herd.X[i] / 16).Distinct().Count();
		Check.True(columns > 12, $"100 of them stand in {columns} columns");
	}

	[Test("X4")]
	public static void Nobody_is_ever_in_a_wall()
	{
		Terrain terrain = Land();
		var herd = new Herd(terrain, 1000);
		Fill(herd, terrain, 400, 300, 590, 700);
		Fill(herd, terrain, 400, 610, 900, 250, 2);
		var random = new Random(3);
		for (int i = 0; i < 1500; i++)
		{
			herd.Hit(random.Next(herd.End), 0, random.Next(-8, 9));
			herd.Update(() => false);
			foreach (int one in Living(herd))
			{
				(int x, int y) = ((int)herd.X[one] / 16, (int)(herd.Y[one] - 17) / 16); // Not the feet: on a step they are a little lower.
				Check.True((terrain[x, y] & Cell.Wall) == 0, $"{one} is in the wall at {x},{y} after {i} updates");
			}
		}
	}

	[Test("X5")]
	public static void A_copy_stays_close_with_few_corrections()
	{
		Terrain terrain = Land();
		Herd server = new(terrain, 1000), copy = new(terrain, 1000);
		Band band = Fill(server, terrain, 500, 300, 560, 700), same = copy.AddBand(1, Body.Player, 1.6f, band.Goal, band.Id);
		foreach (int i in Living(server))
			copy.Put(i, same, server.X[i], server.Y[i], server.Life[i]);
		var random = new Random(4);
		int next = 0;
		for (int i = 0; i < 1800; i++)
		{
			int hit = random.Next(500);
			server.Hit(hit, 1, random.Next(-8, 9)); // The copy does not see this.
			server.Update(() => false);
			copy.Update(() => false);
			for (int n = 0; i % Corrections.Every == 0 && n < Corrections.AtOnce; n++, next = (next + 1) % 500)
				copy.Correct(next, same, server.X[next], server.Y[next], server.Life[next]);
		}
		float[] wrong = Living(server).Select(i => Math.Abs(server.X[i] - copy.X[i]) + Math.Abs(server.Y[i] - copy.Y[i])).Order().ToArray();
		Check.True(wrong[wrong.Length * 9 / 10] < 48, $"one of ten is more than {wrong[wrong.Length * 9 / 10]:F0} pixels away");
	}

	[Test("X6")]
	public static void Corrections_are_small()
	{
		double perSecond = 60.0 / Corrections.Every * (Corrections.AtOnce * Corrections.Bytes + 10) / 1000;
		Check.True(perSecond < 8, $"{perSecond:F1} KB/s for each player");
		(float x, float y) = Corrections.Read(Corrections.Write(134_000, 38_000));
		Check.True(Math.Abs(x - 134_000) <= 4 && Math.Abs(y - 38_000) <= 4, $"the largest world does not fit: {x}, {y}");
	}

	[Test("X7")]
	public static void They_can_be_hit_and_found()
	{
		Terrain terrain = Land();
		var herd = new Herd(terrain, 10);
		Band band = Fill(herd, terrain, 10, 300, 301, 300);
		Run(herd, 5);
		var found = new List<int>();
		herd.Find(299 * 16, 0, 302 * 16, Height * 16, found);
		Check.Equal(10, found.Count, "found");
		Check.True(!herd.Hit(0, 60, 4) && herd.Life[0] == 40, "60 of 100 was wrong");
		Check.True(herd.Hit(0, 60, 4), "it should die");
		herd.Remove(0);
		Check.True(!herd.IsAlive(0) && band.Alive == 9 && herd.Alive == 9, "the dead still count");
		Check.Equal(0, herd.Add(band, 300 * 16, 1600, 5), "a free number");
		Check.Equal(-1, herd.Add(band, 300 * 16, 1600, 5), "no room");
	}

	[Test("X10")]
	public static void A_new_wall_is_noticed()
	{
		bool isClosed = false;
		// Two ways to the goal: along the ground, or over a platform when a wall of 12 rows stands there.
		Terrain terrain = new(400, 200, (x, y) => y >= 100 || isClosed && x == 200 && y >= 88 ? Cell.Wall : x == 195 && y >= 84 ? Cell.Rope : y == 86 && x is > 190 and < 212 ? Cell.Platform : x == 208 && y >= 84 ? Cell.Rope : Cell.Air);
		var herd = new Herd(terrain, 50);
		Fill(herd, terrain, 1, 100, 101, 300);
		for (int i = 0; i < 60; i++)
		{
			terrain.Refresh(20, 600);
			herd.Update(() => false);
		}
		isClosed = true;
		for (int i = 0; i < 3500; i++)
		{
			terrain.Refresh(20, 600);
			herd.Update(() => false);
		}
		Check.True(herd.X[0] > 290 * 16, $"it stands at {herd.X[0] / 16:F0},{herd.Y[0] / 16:F0}");
	}
}
