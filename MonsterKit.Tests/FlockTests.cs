using System;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class FlockTests
{
	private static readonly FlockRules Rules = new();

	private static MonsterState At(int slot, float x, float y, float vx = 0, float vy = 0, int flock = 1)
		=> new(new MonsterKey(slot, slot), new Vector2(x, y), new Vector2(vx, vy), flock);

	[Test("F1")]
	public static void Alone_is_not_influenced()
		=> Check.Equal(Vector2.Zero, Flock.Steer(new[] { At(0, 100, 100, 3, 0) }, 0, Rules), "force");

	[Test("F1")]
	public static void Monster_without_flock_is_not_influenced()
		=> Check.Equal(Vector2.Zero, Flock.Steer(new[] { At(0, 0, 0, flock: 0), At(1, 10, 0, flock: 0) }, 0, Rules), "force");

	[Test("F4")]
	public static void Too_close_moves_apart()
		=> Check.True(Flock.Steer(new[] { At(0, 0, 0), At(1, 10, 0) }, 0, Rules).X < 0, "must move away from the neighbour");

	[Test("F4")]
	public static void Far_but_visible_moves_closer()
		=> Check.True(Flock.Steer(new[] { At(0, 0, 0), At(1, 200, 0) }, 0, Rules).X > 0, "must move towards the neighbour");

	[Test("F4")]
	public static void Turns_the_way_the_neighbours_go()
	{
		// Neighbours on both sides, so moving closer cancels out and only the direction is left.
		var force = Flock.Steer(new[] { At(0, 0, 0), At(1, 100, 0, 0, 4), At(2, -100, 0, 0, 4) }, 0, Rules);
		Check.True(force.Y > 0, "must turn towards the neighbours' direction");
	}

	[Test("F4")]
	public static void Ignores_monsters_out_of_view_and_other_flocks()
	{
		var force = Flock.Steer(new[] { At(0, 0, 0), At(1, 241, 0, 5, 5), At(2, 10, 0, 5, 5, flock: 2) }, 0, Rules);
		Check.Equal(Vector2.Zero, force, "force");
	}

	[Test("F4")]
	public static void Same_position_still_separates()
	{
		var monsters = new[] { At(0, 50, 50), At(1, 50, 50) };
		Vector2 a = Flock.Steer(monsters, 0, Rules), b = Flock.Steer(monsters, 1, Rules);
		Check.True(float.IsFinite(a.X + a.Y + b.X + b.Y), "force must be a number");
		Check.True(a != b, "both would move the same way and never separate");
	}

	[Test("F4")]
	public static void Force_is_limited()
	{
		var crowd = Enumerable.Range(0, 100).Select(i => At(i, i * 0.1f, 0, 50, 50)).ToArray();
		crowd[0] = At(0, 0, 0);
		Check.True(Flock.Steer(crowd, 0, Rules).Length() <= Rules.MaxForce + 0.0001f, "force above the maximum");
	}

	[Test("F4")]
	public static void A_random_crowd_becomes_a_flock()
	{
		var random = new Random(1);
		var monsters = Enumerable.Range(0, 40).Select(i => At(i, random.Next(400), random.Next(400),
			random.NextSingle() * 4 - 2, random.NextSingle() * 4 - 2)).ToArray();
		float before = SameDirection(monsters);

		for (int update = 0; update < 1200; update++)
			monsters = Simulation.Move(monsters, Rules, maxSpeed: 4);

		float after = SameDirection(monsters);
		Check.True(monsters.All(m => float.IsFinite(m.Position.X + m.Position.Y)), "a position is not a number");
		Check.True(after > 0.9f && after > before, $"directions do not agree: {before:F2} before, {after:F2} after");

		double closest = monsters.Average(a => monsters.Where(b => b.Key != a.Key).Min(b => Vector2.Distance(a.Position, b.Position)));
		Check.True(closest > 20 && closest < Rules.ViewDistance, $"average distance to the nearest neighbour is {closest:F0} pixels");
	}

	// 1 = everyone moves the same way, 0 = no common direction.
	private static float SameDirection(MonsterState[] monsters)
	{
		Vector2 sum = Vector2.Zero;
		foreach (MonsterState m in monsters)
			sum += m.Velocity / Math.Max(m.Velocity.Length(), 0.001f);
		return sum.Length() / monsters.Length;
	}
}
