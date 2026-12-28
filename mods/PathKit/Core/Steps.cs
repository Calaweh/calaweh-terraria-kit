using System;
using System.Collections.Generic;

namespace PathKit.Core;

/// <summary>A place to stand or hang: the column of the middle of the body, and the row under the feet.</summary>
public readonly record struct Spot(int X, int Y);

/// <summary>Dig: walk, but something may be in the way that has to be removed first.</summary>
public enum How : byte { Walk, Climb, Drop, Dig }

/// <param name="How">How to get there from the step before.</param>
public readonly record struct Step(Spot Spot, How How);

/// <summary>What somebody can do. Everybody with the same body shares the same ways.</summary>
/// <param name="Side">Columns on each side of the middle one. 0 for a player.</param>
/// <param name="Height">In rows.</param>
/// <param name="Jump">The highest wall in rows that they jump on. One row is a step.</param>
/// <param name="Fall">The deepest edge in rows that they walk over.</param>
/// <param name="Digs">The price of digging through one soft tile; one tile of walking costs 2. So they walk around a hill when that is shorter. 0 for never.</param>
/// <param name="DigsIn">Which walls it may remove: <see cref="Cell.Soft"/> or <see cref="Cell.Weak"/>.</param>
/// <param name="DigsWide">Makes holes of two columns on the way down, and falls into them at once. Faster, but no steps are left for the way back.</param>
public readonly record struct Body(int Side, int Height, int Jump = 3, int Fall = 6, bool Climbs = true, bool OpensDoors = true, int Digs = 0, Cell DigsIn = Cell.Soft, bool DigsWide = false)
{
	public static readonly Body Player = new(0, 3);
}

/// <summary>The rules of moving: which places are next to each other, and how long it takes to get there.</summary>
public readonly struct Steps(Terrain terrain, Body body)
{
	private const int Walking = 2, Jumping = 10, FirstOnRope = 8, OnRope = 2, Dropping = 10; // Prices. One tile of walking is 2.
	private const int DropDepth = 9; // Rows.

	private bool IsWall(int x, int y)
	{
		Cell cell = terrain[x, y];
		return (cell & Cell.Wall) != 0 && !(body.OpensDoors && (cell & Cell.Door) != 0);
	}

	private bool IsRope(int x, int y) => body.Climbs && (terrain[x, y] & Cell.Rope) != 0;

	private bool IsGround(int x, int y) => IsWall(x, y) || (terrain[x, y] & Cell.Platform) != 0;

	private bool IsFree(int x, int feet) => IsFree(x, feet, body.Side);

	private bool IsFree(int x, int feet, int side)
	{
		for (int column = x - side; column <= x + side; column++)
		{
			for (int y = feet - body.Height; y < feet; y++)
			{
				if (IsWall(column, y))
					return false;
			}
		}
		return true;
	}

	/// <summary>Also where a rope hangs through a floor, because the feet are wider than the rope.</summary>
	private bool HasGround(int x, int y)
	{
		for (int column = x - body.Side; column <= x + body.Side; column++)
		{
			if (IsGround(column, y))
				return true;
		}
		return IsRope(x, y) && (IsGround(x - 1, y) || IsGround(x + 1, y));
	}

	public bool CanStand(Spot spot) => HasGround(spot.X, spot.Y) && IsFree(spot.X, spot.Y);

	/// <summary>Also inside of soft ground, for somebody who digs.</summary>
	public bool CanBe(Spot spot) => CanStand(spot) || body.Digs > 0 && HasGround(spot.X, spot.Y) && CountSoft(spot.X, spot.Y - body.Height, spot.Y - 1) >= 0;

	/// <returns>How many tiles have to be removed, or -1 when something is in the way that must stay.</returns>
	private int CountSoft(int x, int top, int bottom)
	{
		int count = 0;
		for (int column = x - body.Side; column <= x + body.Side; column++)
		{
			for (int y = top; y <= bottom; y++)
			{
				if (!IsWall(column, y))
					continue;
				if ((terrain[column, y] & body.DigsIn) == 0)
					return -1;
				count++;
			}
		}
		return count;
	}

	/// <summary>Whether the body fits all the way to a place beside this one, up first and then to the side, or to the side and then down.</summary>
	public bool IsOpen(Spot from, Spot to)
	{
		for (int row = from.Y; row > to.Y; row--)
		{
			if (!IsFree(from.X, row - 1))
				return false;
		}
		for (int row = Math.Min(from.Y, to.Y); row <= to.Y; row++)
		{
			if (!IsFree(to.X, row))
				return false;
		}
		return true;
	}

	/// <summary>One column to the side and at most one row up or down, through soft ground.</summary>
	private bool TryDig(Spot from, Spot to, out int price)
	{
		price = 0;
		if (!CanBe(to))
			return false;
		int top = Math.Min(from.Y, to.Y) - body.Height; // Whoever goes up needs room over the head first, and whoever goes down takes the head along.
		int there = CountSoft(to.X, top, to.Y - 1), above = to.Y < from.Y ? CountSoft(from.X, top, top) : 0;
		int below = body.DigsWide && to.Y > from.Y ? CountSoft(from.X, from.Y, to.Y - 1) : 0; // A body is wider than one block, so it only sinks into a hole of two.
		if (there < 0 || above < 0 || below < 0)
			return false;
		price = Walking + 1 + (there + above + below) * body.Digs;
		return true;
	}

	public bool CanHang(Spot spot) => body.Climbs && (IsRope(spot.X, spot.Y) || IsRope(spot.X, spot.Y - 1) || IsRope(spot.X, spot.Y - 2)) && IsFree(spot.X, spot.Y, Math.Max(1, body.Side));

	/// <summary>Where a step to the side ends: on the same row, higher after a jump, or lower after a fall.</summary>
	private bool TryWalk(Spot from, int direction, out Spot to, out int price)
	{
		int x = from.X + direction;
		for (int up = 0; up <= body.Jump && (up == 0 || IsFree(from.X, from.Y - up)); up++)
		{
			to = new Spot(x, from.Y - up);
			if (!CanStand(to) || up > 1 && !IsWall(x + direction * body.Side, from.Y - 1)) // They jump when they walk into something.
				continue;
			price = up <= 1 ? Walking : Jumping;
			return true;
		}
		return TryFall(new Spot(x, from.Y), body.Fall, false, Walking, out to, out price) && IsFree(x, from.Y);
	}

	/// <summary>Down through the platform on which they stand.</summary>
	private bool TryDrop(Spot from, out Spot to, out int price)
	{
		(to, price) = (from, 0);
		return (terrain[from.X, from.Y] & Cell.Platform) != 0 && !IsRope(from.X, from.Y) && TryFall(from, DropDepth, true, Dropping, out to, out price);
	}

	private bool TryFall(Spot from, int rows, bool isNarrow, int start, out Spot to, out int price)
	{
		for (int down = 1; down <= rows; down++)
		{
			to = new Spot(from.X, from.Y + down);
			if (!IsFree(to.X, to.Y) || isNarrow && (IsWall(to.X - body.Side - 1, to.Y - 1) || IsWall(to.X + body.Side + 1, to.Y - 1))) // The body is a little wider than its columns.
				break;
			if (!HasGround(to.X, to.Y))
				continue;
			price = start + (down > 1 ? down * 2 : 0);
			return true;
		}
		(to, price) = (from, 0);
		return false;
	}

	/// <summary>All places that can be reached from here in one step.</summary>
	public void From(Spot spot, How came, List<(Step Step, int Price)> found)
	{
		found.Clear();
		if (!terrain.Contains(spot.X, spot.Y))
			return;
		if (CanStand(spot))
		{
			for (int direction = -1; direction <= 1; direction += 2)
			{
				if (TryWalk(spot, direction, out Spot to, out int price))
					found.Add((new Step(to, How.Walk), price));
			}
			if (TryDrop(spot, out Spot below, out int fall))
				found.Add((new Step(below, How.Drop), fall));
		}
		for (int i = 0; i < 6 && body.Digs > 0 && CanBe(spot); i++)
		{
			var to = new Spot(spot.X + i % 2 * 2 - 1, spot.Y + i / 2 - 1);
			if (TryDig(spot, to, out int price))
				found.Add((new Step(to, How.Dig), price));
		}
		if (!CanHang(spot))
			return;
		for (int row = spot.Y - 1; row <= spot.Y + 1; row += 2)
		{
			if (CanHang(spot with { Y = row }))
				found.Add((new Step(spot with { Y = row }, How.Climb), came == How.Climb ? OnRope : FirstOnRope));
		}
	}

	/// <summary>The other way round: all places from which this one can be reached in one step.</summary>
	/// <param name="next">What they do after they have come here.</param>
	public void To(Spot spot, How next, List<(Step Step, int Price)> found)
	{
		found.Clear();
		if (!terrain.Contains(spot.X, spot.Y))
			return;
		if (CanStand(spot))
		{
			for (int direction = -1; direction <= 1; direction += 2)
			{
				for (int row = spot.Y - body.Fall; row <= spot.Y + body.Jump; row++)
				{
					var from = new Spot(spot.X - direction, row);
					if (HasGround(from.X, row) && IsFree(from.X, row) && TryWalk(from, direction, out Spot to, out int price) && to == spot)
						found.Add((new Step(from, How.Walk), price));
				}
			}
			for (int row = spot.Y - 1; row >= spot.Y - DropDepth && !IsWall(spot.X, row); row--)
			{
				var from = new Spot(spot.X, row);
				if ((terrain[from.X, row] & Cell.Platform) != 0 && CanStand(from) && TryDrop(from, out Spot to, out int price) && to == spot)
					found.Add((new Step(from, How.Drop), price));
			}
		}
		for (int i = 0; i < 6 && body.Digs > 0 && CanBe(spot); i++)
		{
			var from = new Spot(spot.X + i % 2 * 2 - 1, spot.Y + i / 2 - 1);
			if (CanBe(from) && TryDig(from, spot, out int price))
				found.Add((new Step(from, How.Dig), price));
		}
		if (!CanHang(spot))
			return;
		for (int row = spot.Y - 1; row <= spot.Y + 1; row += 2)
		{
			if (CanHang(spot with { Y = row }))
				found.Add((new Step(spot with { Y = row }, How.Climb), next == How.Climb ? OnRope : FirstOnRope));
		}
	}

	/// <summary>The place where somebody is, or will land. The middle column first, then those beside it, because the feet are a little wider than one.</summary>
	public Spot? Below(Spot spot, int rows)
	{
		for (int y = spot.Y; y < spot.Y + rows; y++)
		{
			for (int i = 0; i < 3; i++)
			{
				var place = new Spot(spot.X + (i == 0 ? 0 : i * 2 - 3), y);
				if (terrain.Contains(place.X, y) && (CanBe(place) || i == 0 && y == spot.Y && CanHang(place)))
					return place;
			}
		}
		return null;
	}
}
