using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace PlaceKit.People;

/// <summary>
/// Finds the way for somebody on the ground, as big as a player: over steps and through doors, up and down ropes, and down through platforms.
/// One for each NPC. Every computer finds the same way by itself, so nothing is sent.
/// </summary>
public sealed class Route
{
	private enum How : byte { Walk, Climb, Drop }

	private readonly record struct Step(Point Tile, How How);

	private const int Largest = 6000; // Places to look at before giving up.
	private const int Hop = 3, Fall = 6, DropDown = 9; // Rows.
	private const int Again = 60, LostAfter = 120; // Updates.

	private static readonly PriorityQueue<Point, int> open = new();
	private static readonly Dictionary<Point, (Point From, How How, int Cost)> known = new();

	private readonly List<Step> steps = new();
	private Point goal;
	private int next, age = Again, lost;

	/// <summary>Hangs on a rope now.</summary>
	public bool IsClimbing { get; private set; }

	/// <summary>Wants to go down through a platform. An NPC has to say so in CanFallThroughPlatforms.</summary>
	public bool IsGoingDown { get; private set; }

	/// <summary>Steps until the end of the way.</summary>
	public int Left => steps.Count - next;

	public void Stop()
	{
		steps.Clear();
		(next, age, lost, IsClimbing, IsGoingDown) = (0, Again, 0, false, false);
	}

	/// <summary>Climbs by itself. Walking is left to the caller, who knows the speed.</summary>
	/// <param name="to">The ground somebody wants to stand on, or something above it.</param>
	/// <param name="direction">Where to walk: -1, 1, or 0 to stay in this column.</param>
	/// <returns>False when no way is known, or at its end.</returns>
	public bool Follow(NPC npc, Point to, out int direction)
	{
		direction = 0;
		age++;
		bool isElsewhere = Math.Abs(to.X - goal.X) > 1 || Math.Abs(to.Y - goal.Y) > 1;
		if (age > Again && (isElsewhere || Left <= 0 || lost > LostAfter))
			Find(npc, to);
		IsGoingDown = false;
		Advance(npc);
		if (Left <= 0)
			return IsClimbing = false;

		lost++;
		Step step = steps[next];
		float away = step.Tile.X * 16 + 8 - npc.Center.X;
		if (step.How == How.Walk)
		{
			IsClimbing = false;
			bool isOverEdge = step.Tile.Y * 16 - npc.Bottom.Y > 8; // Still on the last block with a heel: a bit further, and they come down.
			direction = Math.Abs(away) >= 4 ? Math.Sign(away) : isOverEdge ? npc.direction : 0;
			return true;
		}
		if (Math.Abs(away) > 5 && !IsClimbing)
		{
			direction = Math.Sign(away);
			return true;
		}
		if (step.How == How.Drop)
		{
			(IsClimbing, IsGoingDown) = (false, true);
			npc.velocity.X = away * 0.2f;
			return true;
		}
		int last = next;
		while (last + 1 < steps.Count && steps[last + 1].How == How.Climb)
			last++;
		float up = npc.Bottom.Y - steps[last].Tile.Y * 16;
		(IsClimbing, IsGoingDown) = (true, up < 0);
		npc.velocity = new Vector2(away * 0.2f, up > 0 ? -Math.Min(2, up) - 0.3f : Math.Min(2, -up)); // A little more against the weight.
		return true;
	}

	/// <summary>Leaves out all steps that are done. They may be more than one, after a push or a jump.</summary>
	private void Advance(NPC npc)
	{
		for (int i = Math.Min(next + 6, steps.Count - 1); i >= next; i--)
		{
			(Point tile, How how) = steps[i];
			bool isEndOfRope = how == How.Climb && (i == steps.Count - 1 || steps[i + 1].How != How.Climb);
			if (Math.Abs(tile.X * 16 + 8 - npc.Center.X) > 9 || Math.Abs(tile.Y * 16 - npc.Bottom.Y) > (isEndOfRope ? 1 : 12))
				continue;
			(next, lost) = (i + 1, 0);
			return;
		}
	}

	// Finding.

	private void Find(NPC npc, Point to)
	{
		(goal, age, lost, next) = (to, 0, 0, 0);
		steps.Clear();
		Point end = to;
		for (int i = 0; i < 20 && !CanStandOn(end.X, end.Y); i++)
			end.Y++;
		if (!TryStart(npc, out Point start))
			return;

		known.Clear();
		open.Clear();
		known[start] = (start, How.Walk, 0);
		open.Enqueue(start, 0);
		Point best = start; // The nearest place, when the goal cannot be reached or its surroundings are not loaded.
		int nearest = int.MaxValue;
		for (int looked = 0; looked < Largest && open.TryDequeue(out Point at, out _); looked++)
		{
			int far = Distance(at, end);
			if (far < nearest && CanStandOn(at.X, at.Y))
				(best, nearest) = (at, far);
			if (Math.Abs(at.X - end.X) <= 1 && at.Y == end.Y)
				break;
			LookAround(at, end);
		}
		for (Point at = best; at != start; at = known[at].From)
			steps.Add(new Step(at, known[at].How));
		steps.Reverse();
	}

	private static int Distance(Point a, Point b) => 2 * Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

	private static bool TryStart(NPC npc, out Point start)
	{
		int x = (int)(npc.Center.X / 16), feet = (int)Math.Round(npc.Bottom.Y / 16);
		for (int y = feet; y < feet + 12; y++)
		{
			foreach (int column in new[] { x, x + 1, x - 1 }) // The feet are a little wider than one block.
			{
				if (WorldGen.InWorld(column, y, 10) && IsFree(column, y) && (CanStandOn(column, y) || column == x && y == feet && CanHang(column, y)))
				{
					start = new Point(column, y);
					return true;
				}
			}
		}
		start = default;
		return false;
	}

	private static void LookAround(Point at, Point end)
	{
		(Point _, How came, int cost) = known[at];
		(int x, int y) = (at.X, at.Y);
		if (!WorldGen.InWorld(x, y, 12))
			return;
		if (CanStandOn(x, y))
		{
			WalkTo(x - 1);
			WalkTo(x + 1);
			if (IsPlatform(x, y) && !IsRope(x, y))
				DropFrom(x, How.Drop, 10, DropDown);
		}
		foreach (int row in new[] { y - 1, y + 1 })
		{
			if (CanHang(x, y) && CanHang(x, row))
				Add(new Point(x, row), How.Climb, came == How.Climb ? 2 : 8);
		}

		void WalkTo(int column)
		{
			for (int up = 0; up <= Hop && (up == 0 || IsFree(x, y - up)); up++)
			{
				if (!CanStandOn(column, y - up) || !IsFree(column, y - up) || up > 1 && !IsWall(column, y - 1)) // They jump when they walk into something.
					continue;
				Add(new Point(column, y - up), How.Walk, up <= 1 ? 2 : 10);
				return;
			}
			if (IsFree(column, y))
				DropFrom(column, How.Walk, 2, Fall);
		}

		void DropFrom(int column, How how, int price, int rows)
		{
			for (int down = 1; down <= rows && IsFree(column, y + down); down++)
			{
				if (how == How.Drop && (IsWall(column - 1, y + down - 1) || IsWall(column + 1, y + down - 1))) // The body is a little wider than one block.
					return;
				if (!CanStandOn(column, y + down))
					continue;
				Add(new Point(column, y + down), how, price + (down > 1 ? down * 2 : 0));
				return;
			}
		}

		void Add(Point there, How how, int price)
		{
			price += cost;
			if (known.TryGetValue(there, out var before) && before.Cost <= price)
				return;
			known[there] = (at, how, price);
			open.Enqueue(there, price + Distance(there, end));
		}
	}

	// The world, seen by somebody three blocks high with the feet on the upper edge of a row.

	private static bool IsDoor(Tile tile) => TileLoader.OpenDoorID(tile) >= 0;

	private static bool IsWall(int x, int y) => Main.tile[x, y] is { HasUnactuatedTile: true } tile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] && !IsDoor(tile);

	private static bool IsPlatform(int x, int y) => Main.tile[x, y] is { HasUnactuatedTile: true } tile && Main.tileSolid[tile.TileType] && Main.tileSolidTop[tile.TileType];

	private static bool IsRope(int x, int y) => Main.tile[x, y] is { HasUnactuatedTile: true } tile && Main.tileRope[tile.TileType];

	private static bool IsFree(int x, int feet) => !IsWall(x, feet - 1) && !IsWall(x, feet - 2) && !IsWall(x, feet - 3);

	private static bool IsGround(int x, int y) => IsWall(x, y) || IsPlatform(x, y);

	/// <summary>Also where a rope hangs through a floor, because the feet are wider than the rope.</summary>
	private static bool CanStandOn(int x, int y) => IsGround(x, y) || IsRope(x, y) && (IsGround(x - 1, y) || IsGround(x + 1, y));

	private static bool CanHang(int x, int feet) => (IsRope(x, feet) || IsRope(x, feet - 1) || IsRope(x, feet - 2)) && IsFree(x, feet) && IsFree(x - 1, feet) && IsFree(x + 1, feet);
}
