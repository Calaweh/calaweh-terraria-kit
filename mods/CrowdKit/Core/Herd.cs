using System;
using System.Collections.Generic;
using PathKit.Core;

namespace CrowdKit.Core;

/// <summary>Those who are of the same kind and want to go to the same place. They share one map of signposts.</summary>
public sealed class Band(int id, int kind, Body body, float speed)
{
	private const int Largest = 150_000, AtOnce = 256, LookEvery = 30; // Places in the field; places between two looks at the clock; updates.

	private Field now, coming;
	private int time;

	public int Id => id;

	/// <summary>A number that only the user of the herd understands.</summary>
	public int Kind => kind;
	public Body Body => body;

	/// <summary>Pixels per update.</summary>
	public float Speed => speed;

	/// <summary>The ground they want to stand on.</summary>
	public Spot Goal { get; private set; }

	public int Alive { get; internal set; }

	public void GoTo(Spot goal) => Goal = goal;

	/// <summary>Makes the signposts longer, or new ones when the goal or the ground has changed. Until those are ready, the old ones are good enough.</summary>
	/// <returns>False when there is nothing to do.</returns>
	internal bool Grow(Terrain terrain)
	{
		if (now == null && coming == null || coming == null && now.Goal != Goal || coming != null && coming.Goal != Goal && coming.Count > 2000)
			coming = new Field(terrain, body, Goal);
		if (++time % LookEvery == 0 && coming == null && !now.IsUpToDate())
			coming = new Field(terrain, body, Goal);
		Field field = coming ?? now;
		if (!field.IsComplete && field.Count < Largest)
		{
			field.Grow(AtOnce);
			if (coming == null || now != null && coming.Count < now.Count && !coming.IsComplete)
				return true;
		}
		if (coming != null)
			(now, coming) = (coming, null);
		return !now.IsComplete && now.Count < Largest;
	}

	internal bool TryNext(Spot spot, out Step next, out int price)
	{
		(next, price) = (default, 0);
		return now != null && now.TryNext(spot, out next, out price);
	}
}

/// <summary>
/// Thousands of light walkers in plain lists: only place, life and band. Every computer moves them by itself with the same rules, and the server corrects those that a player can see.
/// </summary>
public sealed class Herd
{
	private const int CellSize = 48; // Pixels.
	private const int LookAt = 14, Full = 2, LookEvery = 4; // Neighbours that are looked at; so many right in front mean: wait; updates.
	private const float Weight = 0.3f, FastestFall = 10, ClimbSpeed = 2, StepSpeed = 5, Push = 0.15f, MostPush = 0.6f;
	private const float Far = 12, VeryFar = 160; // Pixels: a correction that is worth it, and one that is a jump.

	private readonly Terrain terrain;
	private readonly int columns, rows;
	private readonly int[] first, link; // The grid: the first walker of each cell, and the next in the same cell.
	private readonly Band[] bands = new Band[256];
	private readonly Band[] bandOf;
	private readonly Step[] step;
	private readonly bool[] hasStep;
	private readonly float[] fall, knock, wrongX, wrongY;
	private readonly (float Push, bool Waits)[] crowded; // From the last look at the neighbours.
	private readonly List<int> filled = new(); // Cells of the grid.
	private readonly Stack<int> free = new();

	public readonly float[] X, Y; // In pixels: the middle, and the feet.
	public readonly int[] Life;
	public readonly sbyte[] Direction;
	public readonly float[] Walked; // For the pictures.
	public readonly bool[] IsClimbing;
	public readonly uint[] SafeUntil; // The next hit counts after this update.

	/// <summary>Every walker has a smaller number.</summary>
	public int End { get; private set; }
	public int Capacity { get; }
	public int Alive { get; private set; }
	public uint Now { get; private set; }
	public IEnumerable<Band> Bands => Array.FindAll(bands, band => band != null);

	public Herd(Terrain terrain, int capacity)
	{
		(this.terrain, Capacity) = (terrain, capacity);
		(columns, rows) = (terrain.Width * 16 / CellSize + 1, terrain.Height * 16 / CellSize + 1);
		(first, link) = (new int[columns * rows], new int[capacity]);
		(X, Y, Walked, fall, knock, wrongX, wrongY) = (new float[capacity], new float[capacity], new float[capacity], new float[capacity], new float[capacity], new float[capacity], new float[capacity]);
		(Life, Direction, IsClimbing, SafeUntil, bandOf, step, crowded, hasStep) = (new int[capacity], new sbyte[capacity], new bool[capacity], new uint[capacity], new Band[capacity], new Step[capacity], new (float, bool)[capacity], new bool[capacity]);
		Array.Fill(first, -1);
	}

	public Band BandOf(int walker) => bandOf[walker];
	public Band BandById(int id) => id >= 0 && id < bands.Length ? bands[id] : null;
	public bool IsAlive(int walker) => walker >= 0 && walker < End && Life[walker] > 0;

	/// <returns>Null when there are already too many.</returns>
	public Band AddBand(int kind, Body body, float speed, Spot goal, int? id = null)
	{
		int number = id ?? Array.FindIndex(bands, band => band == null || band.Alive == 0);
		if (number < 0 || number >= bands.Length)
			return null;
		var added = new Band(number, kind, body, speed);
		added.GoTo(goal);
		for (int i = 0; i < End; i++)
		{
			if (Life[i] > 0 && bandOf[i]?.Id == number) // Only on a computer that missed something.
				Remove(i);
		}
		return bands[number] = added;
	}

	/// <returns>The number of the new one, or -1 when there is no room.</returns>
	public int Add(Band band, float x, float y, int life)
	{
		int walker = free.Count > 0 ? free.Pop() : End < Capacity ? End : -1;
		if (walker >= 0)
			Put(walker, band, x, y, life);
		return walker;
	}

	/// <summary>Puts one with a certain number there. For computers that copy the server.</summary>
	public void Put(int walker, Band band, float x, float y, int life)
	{
		if (walker < 0 || walker >= Capacity || band == null || life <= 0)
			return;
		if (IsAlive(walker))
			Remove(walker);
		while (End <= walker)
			End++;
		(X[walker], Y[walker], Life[walker], bandOf[walker], hasStep[walker], fall[walker], knock[walker], wrongX[walker], wrongY[walker]) = (Math.Clamp(x, 200, terrain.Width * 16 - 200), Math.Clamp(y, 200, terrain.Height * 16 - 200), life, band, false, 0, 0, 0, 0);
		(Direction[walker], IsClimbing[walker], SafeUntil[walker], Walked[walker]) = (1, false, 0, walker * 7 % 40);
		(band.Alive, Alive) = (band.Alive + 1, Alive + 1);
	}

	/// <summary>The server says where one is. Small mistakes are walked off, so nobody jumps.</summary>
	public void Correct(int walker, Band band, float x, float y, int life)
	{
		if (!IsAlive(walker) || bandOf[walker] != band)
		{
			Put(walker, band, x, y, life);
			return;
		}
		Life[walker] = life;
		(float dx, float dy) = (x - X[walker], y - Y[walker]);
		if (Math.Abs(dx) + Math.Abs(dy) > VeryFar)
			(X[walker], Y[walker], hasStep[walker], wrongX[walker], wrongY[walker]) = (x, y, false, 0, 0);
		else
			(wrongX[walker], wrongY[walker]) = Math.Abs(dx) + Math.Abs(dy) > Far ? (dx, dy) : (0, 0);
	}

	public void Remove(int walker)
	{
		if (!IsAlive(walker))
			return;
		Life[walker] = 0;
		bandOf[walker].Alive--;
		Alive--;
		free.Push(walker);
	}

	public void Clear()
	{
		Array.Clear(Life);
		Array.Clear(bands);
		Array.Fill(first, -1);
		free.Clear();
		filled.Clear();
		(End, Alive) = (0, 0);
	}

	/// <summary>Takes life away and pushes it.</summary>
	/// <returns>True when it dies of it. It is still there until <see cref="Remove"/>.</returns>
	public bool Hit(int walker, int damage, float push)
	{
		if (!IsAlive(walker))
			return false;
		knock[walker] = Math.Clamp(push, -8, 8);
		if (Life[walker] <= damage)
			return true;
		Life[walker] -= damage;
		return false;
	}

	/// <summary>All whose middle is in this rectangle, in pixels.</summary>
	public void Find(float left, float top, float right, float bottom, List<int> found)
	{
		found.Clear();
		(int endX, int endY) = (Math.Min(columns - 1, (int)right / CellSize), Math.Min(rows - 1, (int)bottom / CellSize));
		for (int cy = Math.Max(0, (int)top / CellSize); cy <= endY; cy++)
		{
			for (int cx = Math.Max(0, (int)left / CellSize); cx <= endX; cx++)
			{
				for (int i = first[cy * columns + cx]; i >= 0; i = link[i])
				{
					if (Life[i] > 0 && X[i] >= left && X[i] <= right && Y[i] >= top && Y[i] <= bottom)
						found.Add(i);
				}
			}
		}
	}

	private int CellOf(int i) => (int)Y[i] / CellSize * columns + (int)X[i] / CellSize;

	/// <summary>Moves everybody. Once per update.</summary>
	/// <param name="hasTime">Asked again and again while the signposts grow.</param>
	public void Update(Func<bool> hasTime)
	{
		Now++;
		if (Alive == 0)
			return;
		for (bool isBusy = true; isBusy;)
		{
			isBusy = false;
			foreach (Band band in bands)
				isBusy |= band is { Alive: > 0 } && band.Grow(terrain);
			isBusy &= hasTime();
		}
		foreach (int cell in filled)
			first[cell] = -1; // Much faster than the whole map.
		filled.Clear();
		for (int i = 0; i < End; i++)
		{
			if (Life[i] <= 0)
				continue;
			int cell = CellOf(i);
			if (first[cell] < 0)
				filled.Add(cell);
			(link[i], first[cell]) = (first[cell], i);
		}
		for (int i = 0; i < End; i++)
		{
			if (Life[i] > 0)
				Move(i, bandOf[i]);
		}
	}

	private static Spot SpotOf(float x, float y) => new((int)x >> 4, (int)MathF.Round(y / 16));

	private void Move(int i, Band band)
	{
		var steps = new Steps(terrain, band.Body);
		Spot here = SpotOf(X[i], Y[i]);
		if (knock[i] != 0 && !Slide(i, steps, here))
			return;
		if (!hasStep[i])
		{
			IsClimbing[i] = false;
			if (!steps.CanStand(here) && !steps.CanHang(here))
			{
				Fall(i, steps);
				return;
			}
			fall[i] = 0;
			if (band.TryNext(here, out Step next, out int price))
			{
				if (price == 0) // This is the goal.
				{
					Stay(i, here);
					return;
				}
				step[i] = next;
			}
			else if (!TryStraight(steps, here, band.Goal, out step[i]))
			{
				Stay(i, here);
				return;
			}
			hasStep[i] = true;
		}
		(Spot to, How how) = step[i];
		(float aimX, float aimY) = (to.X * 16 + 8, to.Y * 16);
		if (how is How.Climb or How.Drop)
		{
			IsClimbing[i] = how == How.Climb;
			X[i] = Towards(X[i], aimX, 1);
			if (Math.Abs(X[i] - aimX) < 6)
				Y[i] = Towards(Y[i], aimY, how == How.Climb ? ClimbSpeed : StepSpeed);
			Walked[i] += 1;
			hasStep[i] = Y[i] != aimY;
			return;
		}
		IsClimbing[i] = false;
		int direction = aimX > X[i] ? 1 : -1;
		if (to.X != here.X)
			Direction[i] = (sbyte)direction;
		(float push, bool waits) = Neighbours(i, band, Direction[i]);
		float speed = waits ? 0 : band.Speed * (0.9f + i % 5 * 0.05f); // Not all the same, or they look like one block.
		float wrong = Math.Clamp(wrongX[i], -1, 1);
		wrongX[i] -= wrong;
		if (aimY < Y[i])
			Y[i] = Towards(Y[i], aimY, StepSpeed);
		float x = X[i] + (to.X == here.X ? 0 : direction * speed) + push + wrong;
		int column = (int)x >> 4;
		if (column != here.X && (column != to.X || aimY < Y[i] - 8)) // Nobody is pushed into a wall, over an edge, or up before the feet are there.
			x = Math.Clamp(x, here.X * 16 + 0.5f, here.X * 16 + 15.5f);
		Walked[i] += Math.Abs(x - X[i]);
		X[i] = x;
		if ((int)x >> 4 != to.X)
			return;
		Y[i] = Towards(Y[i], aimY, StepSpeed);
		hasStep[i] = Y[i] != aimY;
	}

	/// <summary>Where nobody knows the way: towards the goal, as far as the ground lets them.</summary>
	private static bool TryStraight(Steps steps, Spot here, Spot goal, out Step next)
	{
		int direction = Math.Sign(goal.X - here.X);
		for (int up = 3; up >= -6 && direction != 0; up--)
		{
			next = new Step(new Spot(here.X + direction, here.Y - up), How.Walk);
			if (steps.CanStand(next.Spot) && steps.IsOpen(here, next.Spot))
				return true;
		}
		next = default;
		return false;
	}

	private void Stay(int i, Spot here)
	{
		(float push, _) = Neighbours(i, bandOf[i], 0);
		X[i] = Math.Clamp(X[i] + push, here.X * 16 + 0.5f, here.X * 16 + 15.5f);
		Y[i] = Towards(Y[i], here.Y * 16, StepSpeed);
	}

	private void Fall(int i, Steps steps)
	{
		fall[i] = Math.Min(FastestFall, fall[i] + Weight);
		int before = (int)MathF.Ceiling(Y[i] / 16);
		Y[i] = Math.Min(Y[i] + fall[i], terrain.Height * 16 - 200);
		for (int row = before; row * 16 <= Y[i]; row++)
		{
			if (!steps.CanStand(new Spot((int)X[i] >> 4, row)))
				continue;
			(Y[i], fall[i]) = (row * 16, 0);
			return;
		}
		if (Y[i] >= terrain.Height * 16 - 200)
			fall[i] = 0;
	}

	/// <summary>After a hit.</summary>
	/// <returns>True when it is over.</returns>
	private bool Slide(int i, Steps steps, Spot here)
	{
		float x = Math.Clamp(X[i] + knock[i], 200, terrain.Width * 16 - 200);
		knock[i] = Math.Abs(knock[i]) < 0.6f ? 0 : knock[i] * 0.85f;
		var there = new Spot((int)x >> 4, here.Y);
		if (there.X == here.X || !IsClimbing[i] && steps.IsOpen(here, there))
			(X[i], hasStep[i]) = (x, false);
		else
			knock[i] = 0;
		return knock[i] == 0;
	}

	private (float Push, bool Waits) Neighbours(int i, Band band, int direction)
	{
		if ((i + Now) % LookEvery != 0)
			return crowded[i];
		(int cx, int cy) = ((int)X[i] / CellSize, (int)Y[i] / CellSize);
		(float push, int looked, int inFront) = (0, 0, 0);
		for (int x = Math.Max(0, cx - 1); x <= Math.Min(columns - 1, cx + 1); x++)
		{
			for (int j = first[cy * columns + x]; j >= 0 && looked < LookAt * (x - cx + 2); j = link[j])
			{
				if (j == i)
					continue;
				looked++;
				float away = X[i] - X[j];
				if (Math.Abs(away) >= 14 || Math.Abs(Y[i] - Y[j]) >= 20)
					continue;
				push += away > 0 || away == 0 && i > j ? Push : -Push;
				if (away * direction < -1 && bandOf[j] == band)
					inFront++;
			}
		}
		return crowded[i] = (Math.Clamp(push, -MostPush, MostPush), inFront >= Full);
	}

	private static float Towards(float from, float to, float most) => from + Math.Clamp(to - from, -most, most);
}
