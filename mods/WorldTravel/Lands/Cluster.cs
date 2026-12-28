using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Settling;
using Terraria;
using Terraria.ID;
using WorldTravel.Villages;

namespace WorldTravel.Lands;

/// <summary>How the rooms of a building may lie.</summary>
/// <param name="Up">The most storeys above the first one.</param>
/// <param name="Down">The most cellars below it.</param>
/// <param name="Lift">Rows between the ground and the first storey, when it stands on trunks.</param>
public readonly record struct Shape(int Up, int Down, int Lift = 0);

/// <summary>
/// Many rooms joined to one building, like the deep town: they share walls and floors, and each bay stands as high as the ground below it, so that the building climbs a slope and reaches into the earth.
/// Nothing is quite above anything else.
/// </summary>
public sealed class Cluster
{
	public const int Beside = 3; // Level columns before the doors.
	private const int Storey = Carpenter.Storey, MostBays = 7;

	private readonly Settlement town;
	private readonly Style style;
	private readonly Shape shape;
	private const int Cover = 3; // Rows of earth above a room outside.

	private readonly int[] walls, level, low, high, ropes; // For each bay. Levels count storeys from the ground of the first bay; low and high are its lowest and highest room.
	private readonly Dictionary<(int Bay, int Level), Piece> rooms = new();
	private readonly Dictionary<int, int> sway = new();
	private readonly int first, last; // The bays with rooms above the ground. One more at each side can lie completely under it.
	private int ground; // The floor of level 0.

	/// <param name="free">The first column under the ground that no other building uses.</param>
	/// <param name="mayReach">Whether it may reach under what comes after it.</param>
	public Cluster(Settlement town, List<Piece> pieces, Shape shape, int left, Earth earth, int free, bool mayReach)
	{
		(this.town, this.shape, style) = (town, shape, Lots.StyleOf(town));
		var random = town.Random;
		int count = pieces.Count, bays = Math.Clamp((int)Math.Round(Math.Sqrt(count)) + random.Next(2), Math.Min(2, count), Math.Min(count, MostBays)), left0 = left + Beside + 1;
		(level, low, high, ropes, walls) = (new int[bays], new int[bays], new int[bays], new int[bays], new int[bays + 1]);
		int rest = count - bays, middle = pieces.Sum(piece => piece.Width) / count + 2;

		// Each bay follows the ground, one storey up or down at most. Then a room must join it to the one before.
		int start = earth.MiddleOf(left0, middle);
		for (int i = 1; i < bays; i++)
		{
			int x = Math.Min(left0 + i * middle, earth.Right - middle), wanted = (int)Math.Round((start - earth.MiddleOf(x, middle)) / (float)Storey);
			int step = rest > 0 ? Math.Sign(wanted - level[i - 1]) : 0;
			level[i] = level[i - 1] + step;
			(low[i], high[i]) = (level[i], level[i]);
			if (step == 0 || Math.Max(low[i], low[i - 1]) <= Math.Min(high[i], high[i - 1]))
				continue;
			(int upper, int lower) = step > 0 ? (i, i - 1) : (i - 1, i);
			if (shape.Down > 0)
				low[upper] = Math.Min(low[upper], level[lower]);
			else
				high[lower] = Math.Max(high[lower], level[upper]);
			rest--;
		}
		int tower = random.Next(bays); // One of them is higher than all others.
		// Rooms outside under the earth, beside a cellar that is deep enough.
		bool[] wing = { false, false };
		foreach (int side in new[] { 0, 1 })
		{
			int bay = side == 0 ? 0 : bays - 1, deeper = Math.Max(0, low[bay] - level[bay] + 2);
			bool hasRoom = side == 0 ? left0 - 20 > free : mayReach;
			if (shape.Down < 2 || !hasRoom || rest < deeper + 1 || random.Next(4) == 0)
				continue;
			wing[side] = true;
			low[bay] -= deeper;
			rest -= deeper + 1;
		}
		for (int tries = 0; rest > 0; tries++)
		{
			int bay = random.Next(3) == 0 ? tower : random.Next(bays);
			if (random.Next(5) < 2 && level[bay] - low[bay] < shape.Down)
				low[bay]--;
			else if (high[bay] - level[bay] < (bay == tower ? shape.Up : shape.Up - 1) + tries / 60) // Rather too high than without a home.
				high[bay]++;
			else
				continue;
			rest--;
		}

		void Add<T>(ref T[] list, T value, bool atEnd) => list = (atEnd ? list.Append(value) : list.Prepend(value)).ToArray();
		foreach (int side in new[] { 0, 1 })
		{
			if (!wing[side])
				continue;
			int beside = side == 0 ? 0 : level.Length - 1, at = level[beside];
			Add(ref level, at, side == 1);
			Add(ref low, at - 2, side == 1);
			Add(ref high, at - 2, side == 1);
		}
		(first, last) = (wing[0] ? 1 : 0, level.Length - (wing[1] ? 2 : 1));
		(bays, ropes, walls) = (level.Length, new int[level.Length], new int[level.Length + 1]);

		// Who gets which room. Work and goods are close to the ground.
		var cells = Enumerable.Range(0, bays).SelectMany(bay => Enumerable.Range(low[bay], high[bay] - low[bay] + 1).Select(at => (bay, at))).OrderBy(cell => Math.Abs(cell.at - level[cell.bay])).ThenBy(_ => random.Next()).ToList();
		foreach (Piece piece in pieces.OrderBy(piece => piece.Kind.Purpose == "store" ? 0 : piece.Kind.Purpose == "home" ? 2 : 1).ThenBy(_ => random.Next()))
		{
			rooms[cells[0]] = piece;
			cells.RemoveAt(0);
		}
		int WidthOf(int bay) => rooms.Where(room => room.Key.Bay == bay).Max(room => room.Value.Width) + 1;
		walls[0] = left0 - (wing[0] ? WidthOf(0) : 0);
		for (int bay = 0; bay < bays; bay++)
		{
			int wide = WidthOf(bay);
			walls[bay + 1] = walls[bay] + wide;
			ropes[bay] = low[bay] == high[bay] ? -1 : walls[bay] + (random.NextBool() ? random.Next(4, 6) : wide - random.Next(4, 6));
		}
		for (int at = low.Min(); at <= high.Max(); at++)
			sway[at] = random.Next(-1, 2);
		Right = walls[last + 1] + Beside + 1;
		Left = left;
	}

	public int Left { get; }
	public int Right { get; }

	/// <summary>The last column that it uses under the ground.</summary>
	public int Reach => walls[^1] + 1;
	private int Bays => level.Length;

	private int Floor(int at) => ground - at * Storey;
	private int WallAt(int index, int at) => walls[index] + sway.GetValueOrDefault(at);
	private bool IsOutside(int bay) => bay < first || bay > last;
	private bool IsRoom(int bay, int at) => rooms.ContainsKey((bay, at));

	/// <summary>Makes the ground before its doors level, and the ground below it as high as its floors.</summary>
	public void Lay(Earth earth, int fixedUntil)
	{
		if (shape.Lift > 0)
		{
			ground = Math.Min(earth.MiddleOf(Left, Right - Left + 1) - shape.Lift, Enumerable.Range(Left, Right - Left + 1).Min(x => earth[x]) - 4);
			return;
		}
		int row = earth.Level(Left, walls[first + 1] - Left + 1, earth.MiddleOf(walls[first], walls[first + 1] - walls[first]), fixedUntil);
		ground = row + level[first] * Storey;
		for (int bay = first + 1; bay <= last; bay++)
			earth.Level(walls[bay] + 1, walls[bay + 1] - walls[bay], Floor(level[bay]), walls[bay], isWall: true);
		earth.Level(walls[last + 1] + 1, Right - walls[last + 1], Floor(level[last]), walls[last + 1], isWall: true);
		foreach (int bay in new[] { 0, Bays - 1 })
		{
			if (IsOutside(bay))
				earth.Cover(walls[bay] - 2, walls[bay + 1] - walls[bay] + 5, Floor(high[bay] + 1) - Cover);
		}
	}

	public void Build(Earth earth)
	{
		town.Note($"[{string.Join(" ", Enumerable.Range(0, Bays).Select(bay => $"{walls[bay + 1] - walls[bay]}:{level[bay]}:{low[bay]}:{high[bay]}"))}]");
		Support(earth);
		Roofs();
		foreach ((int bay, int at) in rooms.Keys.OrderBy(room => room))
			BuildRoom(bay, at);
		for (int bay = 0; bay < Bays; bay++)
			HangRope(bay);
		Doors(earth);
		foreach (((int bay, int at), Piece piece) in rooms.OrderBy(room => room.Key))
		{
			int left = WallAt(bay, at) + 1, right = WallAt(bay + 1, at) - 1;
			town.Build(piece, new Lot(town, left, right - left + 1, Floor(at)) { Rope = ropes[bay] });
			int lantern = (left + right) / 2;
			if (Math.Abs(lantern - ropes[bay]) < 2)
				lantern = ropes[bay] + (ropes[bay] - left > right - ropes[bay] ? -3 : 3);
			Carpenter.HangLantern(lantern, Floor(at) - Storey + 1, left, right, style.Lantern);
		}
	}

	/// <summary>Timber above the ground, stone below it.</summary>
	private Style StyleAt(int bay, int at) => at >= level[bay] ? style : style with { Frame = Style.Cave.Frame, Wall = Style.Cave.Wall };

	private void Support(Earth earth)
	{
		for (int bay = 0; bay < Bays; bay++)
		{
			int floor = Floor(low[bay]);
			if (shape.Lift > 0)
			{
				foreach (int x in new[] { walls[bay] + 3, walls[bay + 1] - 3 }) // Trunks behind everything, so nobody has to walk around them.
				{
					Carpenter.Wall(x - 1, x + 1, floor + 1, earth[x], ItemID.LivingWoodWall);
					Carpenter.Post(x, floor + 1, style.Beam);
				}
				continue;
			}
			for (int x = walls[bay] - 1; x <= walls[bay + 1] + 1; x++)
			{
				for (int y = floor + 1; y < floor + 9 && (y < floor + 4 || !WorldGen.SolidTile(x, y)); y++)
					Earth.Fill(x, y, earth.SoilAt(x));
			}
		}
	}

	private void Roofs()
	{
		for (int bay = first; bay <= last; bay++)
		{
			int end = bay;
			while (end < last && high[end + 1] == high[bay] && walls[end + 2] - walls[bay] < 30 && town.Random.NextBool()) // One roof for two.
				end++;
			int at = high[bay], width = walls[end + 1] - walls[bay] + 1;
			RoofShape roof = width > 18 ? town.Random.NextBool() ? RoofShape.Hip : RoofShape.Gambrel : town.Random.Next(style.Shapes);
			Carpenter.Roof(style, roof, WallAt(bay, at), width, Floor(at) - Storey, chimney: !town.Is("cave") && roof != RoofShape.Steep && town.Random.Next(3) > 0);
			bay = end;
		}
	}

	private void BuildRoom(int bay, int at)
	{
		Style here = StyleAt(bay, at);
		int left = WallAt(bay, at), right = WallAt(bay + 1, at), floor = Floor(at), ceiling = floor - Storey;
		Carpenter.ClearArea(left + 1, right - 1, ceiling + 1, floor - 1);
		Carpenter.Fill(left, right, ceiling, ceiling, StyleAt(bay, at + 1).Frame);
		Carpenter.Fill(left, right, floor, floor, here.Frame);
		Carpenter.Fill(left, left, ceiling, floor, here.Frame);
		Carpenter.Fill(right, right, ceiling, floor, here.Frame);
		Carpenter.Wall(left + 1, right - 1, ceiling, floor, here.Wall);
		if (at < level[bay])
			return;
		int count = right - left >= 14 && town.Random.Next(3) > 0 ? 2 : 1;
		for (int i = 0; i < count; i++)
		{
			int x = Math.Clamp(left + (int)((right - left) * (i + 0.5) / count) + town.Random.Next(-2, 3), left + 2, right - 3);
			Carpenter.Wall(x, x + 1, ceiling + 2, ceiling + 3, here.Window);
		}
	}

	private void HangRope(int bay)
	{
		int x = ropes[bay];
		for (int at = high[bay]; at > low[bay]; at--)
		{
			int floor = Floor(at);
			Carpenter.ClearArea(x - 1, x + 1, floor, floor);
			Carpenter.Platform(x - 1, x + 1, floor, style.Platform);
			for (int y = floor - Storey + 1; y < floor + Storey; y++)
				Carpenter.Block(x, y, TileID.Rope);
		}
	}

	private void Doors(Earth earth)
	{
		foreach ((int bay, int at) in rooms.Keys.OrderBy(room => room))
		{
			if (IsRoom(bay + 1, at))
				Carpenter.Door(WallAt(bay + 1, at), Floor(at) - 1, StyleAt(bay, at).Door);
		}
		foreach (int side in new[] { -1, 1 })
		{
			int bay = side < 0 ? first : last;
			if (shape.Lift > 0)
				Balcony(bay, level[bay], side, earth, withRope: true);
			else
				Carpenter.Door(WallAt(side < 0 ? first : last + 1, level[bay]), Floor(level[bay]) - 1, style.Door);
			if (high[bay] > level[bay] && !town.Is("cave") && town.Random.NextBool())
				Balcony(bay, high[bay], side, earth, withRope: false);
		}
	}

	/// <summary>Some boards outside with a fence.</summary>
	private void Balcony(int bay, int at, int side, Earth earth, bool withRope)
	{
		int wall = WallAt(side < 0 ? first : last + 1, at), floor = Floor(at), end = wall + side * 5;
		(int left, int right) = (Math.Min(wall + side, end), Math.Max(wall + side, end));
		Carpenter.ClearArea(left, right, floor - 3, floor);
		Carpenter.Door(wall, floor - 1, style.Door);
		Carpenter.Platform(left, right, floor, style.Platform);
		Carpenter.Wall(left, right, floor - 2, floor - 1, ItemID.WoodenFence);
		if (!withRope)
			return;
		int x = wall + side * 3;
		for (int y = floor; y < earth[Math.Clamp(x, earth.Left, earth.Right)]; y++)
			Carpenter.Block(x, y, TileID.Rope);
	}
}
