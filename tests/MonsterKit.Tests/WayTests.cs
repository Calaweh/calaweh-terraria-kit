using System;
using System.Collections.Generic;
using System.Linq;
using PathKit.Core;

namespace MonsterKit.Tests;

/// <summary>The parts of PathKit that need no game. Maps are drawn: # wall, = platform, | rope, D door, + rope through a platform, S soft ground, A start, B goal.</summary>
public static class WayTests
{
	private const int Edge = 40;

	private sealed class Map
	{
		public readonly Cell[,] Cells;
		public readonly Terrain Terrain;
		public Spot A, B;

		public Map(int width, int height)
		{
			Cells = new Cell[width, height];
			Terrain = new Terrain(width, height, (x, y) => Cells[x, y]);
		}

		public Map(params string[] rows) : this(rows.Max(row => row.Length) + 2 * Edge, rows.Length + 2 * Edge)
		{
			for (int y = 0; y < rows.Length; y++)
			{
				for (int x = 0; x < rows[y].Length; x++)
				{
					var spot = new Spot(x + Edge, y + Edge);
					Cells[spot.X, spot.Y] = rows[y][x] switch { '#' => Cell.Wall, '=' => Cell.Platform, '|' => Cell.Rope, '+' => Cell.Rope | Cell.Platform, 'D' => Cell.Wall | Cell.Door, 'S' => Cell.Wall | Cell.Soft, _ => Cell.Air };
					if (rows[y][x] == 'A')
						A = spot with { Y = spot.Y + 1 }; // The letter stands on the ground.
					if (rows[y][x] == 'B')
						B = spot with { Y = spot.Y + 1 };
				}
			}
		}

		public Question Ask(Body? body = null)
		{
			var question = new Question();
			Wait(new Planner(Terrain), question, body ?? Body.Player, A, B);
			return question;
		}
	}

	/// <summary>Enough updates for any answer on a small map.</summary>
	private static void Wait(Planner planner, Question question, Body body, Spot from, Spot to, int tolerance = 0)
	{
		planner.Ask(question, body, from, to, tolerance);
		for (int i = 0; i < 2000 && question.Answer == Answer.Waiting; i++)
			planner.Update(1);
	}

	/// <summary>Hills, cliffs, floors, ropes, doors and holes, everywhere different.</summary>
	private static Map Random(int seed, int width = 200, int height = 120)
	{
		var random = new Random(seed);
		var map = new Map(width, height);
		int ground = height / 2;
		for (int x = 0; x < width; x++)
		{
			ground = Math.Clamp(ground + (random.Next(12) == 0 ? random.Next(-9, 10) : random.Next(-1, 2)), 30, height - 20);
			for (int y = ground; y < height; y++)
				map.Cells[x, y] = Cell.Wall;
		}
		for (int i = 0; i < width / 4; i++)
		{
			(int x, int y, int length) = (random.Next(15, width - 40), random.Next(25, height - 25), random.Next(3, 16));
			Cell kind = new[] { Cell.Wall, Cell.Platform, Cell.Air }[random.Next(3)];
			for (int n = 0; n < length; n++)
				map.Cells[x + n, y] = kind;
			if (random.Next(2) == 0)
			{
				for (int n = 0; n < length; n++)
					map.Cells[x + 1, y + n] = map.Cells[x + 1, y + n] == Cell.Platform ? Cell.Platform | Cell.Rope : Cell.Rope;
			}
			else if (random.Next(3) == 0)
				map.Cells[x, y - 1] = map.Cells[x, y - 2] = map.Cells[x, y - 3] = Cell.Wall | Cell.Door;
		}
		return map;
	}

	private static readonly Body[] Bodies = { Body.Player, new(1, 3), new(0, 2, Jump: 5), new(1, 4, Climbs: false), new(0, 3, OpensDoors: false) };

	[Test("Y1")]
	public static void Steps_are_the_same_from_both_ends()
	{
		var found = new List<(Step Step, int Price)>();
		int count = 0;
		for (int seed = 0; seed < 15; seed++)
		{
			Map map = Random(seed);
			var steps = new Steps(map.Terrain, Bodies[seed % Bodies.Length]);
			var forward = new HashSet<(Spot, Spot, How, int)>();
			var backward = new HashSet<(Spot, Spot, How, int)>();
			for (int x = 11; x < 189; x++)
			{
				for (int y = 11; y < 109; y++)
				{
					var spot = new Spot(x, y);
					steps.From(spot, How.Climb, found);
					found.ForEach(step => forward.Add((spot, step.Step.Spot, step.Step.How, step.Price)));
					steps.To(spot, How.Climb, found);
					found.ForEach(step => backward.Add((step.Step.Spot, spot, step.Step.How, step.Price)));
				}
			}
			// At the edge, a step may begin or end where nobody can be.
			bool IsInside((Spot From, Spot To, How, int) step) => new[] { step.From, step.To }.All(spot => spot.X is > 20 and < 180 && spot.Y is > 25 and < 95);
			var different = forward.Except(backward).Concat(backward.Except(forward)).Where(IsInside).ToList();
			Check.True(different.Count == 0, $"seed {seed}: {different.Count} steps in one direction only, such as {different.FirstOrDefault()}");
			count += forward.Count;
		}
		Check.True(count > 10_000, $"only {count} steps");
	}

	[Test("Y1")]
	public static void Small_places()
	{
		void Expect(bool isPossible, string what, Body body, params string[] rows)
			=> Check.Equal(isPossible ? Answer.Found : Answer.Nearest, new Map(rows).Ask(body).Answer, what);
		Body player = Body.Player;
		Expect(true, "a step", player, "......B", "...####", "A..####", "#######");
		Expect(true, "a jump over three blocks", player, ".......", "......B", "...####", "...####", "A..####", "#######");
		Expect(false, "a wall of four blocks", player, ".......", "......B", "...####", "...####", "...####", "A..####", "#######");
		Expect(true, "down six blocks", player, "A.....", "###...", "###...", "###...", "###...", "###...", "###..B", "######");
		Expect(false, "down seven blocks", player, "A.....", "###...", "###...", "###...", "###...", "###...", "###...", "###..B", "######");
		string[] rope = { "........B", "......|..", ".....=+==", "......|.#", "......|.#", "......|.#", "......|.#", "......|.#", "......|.#", "A.....|.#", "#########" };
		Expect(true, "up a rope", player, rope);
		Expect(false, "a rope for somebody who does not climb", player with { Climbs = false }, rope);
		string[] floors = { "A.....", "======", "......", "......", "......", "B.....", "######" };
		Expect(true, "down through a platform", player, floors);
		string[] door = { "...#...", "...#...", "...D...", "...D...", "A..D..B", "#######" };
		Expect(true, "a door", player, door);
		Expect(false, "a door for somebody who cannot open it", player with { OpensDoors = false }, door);
	}

	[Test("Y2")]
	public static void Nobody_finds_a_shorter_way()
	{
		var found = new List<(Step Step, int Price)>();
		int compared = 0;
		for (int seed = 0; seed < 20; seed++)
		{
			Map map = Random(seed);
			Body body = Bodies[seed % Bodies.Length];
			var steps = new Steps(map.Terrain, body);
			Spot goal = steps.Below(new Spot(100, 25), 80) ?? default;
			var field = new Field(map.Terrain, body, goal);
			while (!field.IsComplete)
				field.Grow(1000);
			for (int x = 20; x < 180; x += 10)
			{
				if (steps.Below(new Spot(x, 25), 80) is not Spot start || !steps.CanStand(start))
					continue;
				// The simplest search there is, from the other end. The first step on a rope costs more, so how somebody came belongs to the place.
				var best = new Dictionary<(Spot, bool), int> { [(start, false)] = 0 };
				var open = new PriorityQueue<(Spot Spot, bool Climbs), int>();
				open.Enqueue((start, false), 0);
				int? shortest = null;
				while (open.TryDequeue(out var at, out int price))
				{
					if (price > best[at])
						continue;
					if (at.Spot == goal)
					{
						shortest = price;
						break;
					}
					steps.From(at.Spot, at.Climbs ? How.Climb : How.Walk, found);
					foreach ((Step step, int more) in found)
					{
						var next = (step.Spot, step.How == How.Climb);
						if (best.TryGetValue(next, out int before) && before <= price + more)
							continue;
						best[next] = price + more;
						open.Enqueue(next, price + more);
					}
				}
				int? mine = field.PriceFrom(start);
				Check.Equal(shortest == null, mine == null, $"seed {seed}, from {start}: no way");
				if (shortest == null)
					continue;
				Check.True(Math.Abs(mine.Value - shortest.Value) <= 6, $"seed {seed}, from {start}: {mine} instead of {shortest}"); // Six for the choice at a rope.
				compared++;

				// The steps really lead there.
				var way = new List<Step>();
				field.Read(start, 10_000, way);
				Check.True(way.Count == 0 && start == goal || way[^1].Spot == goal, "the way does not end at the goal");
				Spot last = start;
				foreach (Step step in way)
				{
					steps.From(last, How.Climb, found);
					Check.True(found.Any(next => next.Step == step), $"no step from {last} to {step}");
					last = step.Spot;
				}
			}
		}
		Check.True(compared > 40, $"only {compared} ways");
	}

	[Test("Y3")]
	public static void Many_share_one_way()
	{
		Map map = Flat(300);
		var planner = new Planner(map.Terrain);
		Question[] crowd = Enumerable.Range(0, 100).Select(_ => new Question()).ToArray();
		for (int i = 0; i < crowd.Length; i++)
			Wait(planner, crowd[i], Body.Player, new Spot(20 + i, 60), new Spot(200, 60));
		Check.True(crowd.All(question => question.Answer == Answer.Found) && planner.Fields == 1, $"{planner.Fields} ways for one goal");
		Wait(planner, crowd[0], Body.Player, new Spot(20, 60), new Spot(204, 60), tolerance: 6);
		Check.Equal(1, planner.Fields, "ways when the goal has moved a little");
		Wait(planner, crowd[0], Body.Player, new Spot(20, 60), new Spot(204, 60));
		Check.Equal(2, planner.Fields, "ways for somebody who is exact");
	}

	private static Map Flat(int width)
	{
		var map = new Map(width, 120);
		for (int x = 0; x < width; x++)
		{
			for (int y = 60; y < 120; y++)
				map.Cells[x, y] = Cell.Wall;
		}
		return map;
	}

	[Test("Y4")]
	public static void Changes_are_noticed()
	{
		foreach (int wall in new[] { 95, 96, 97, 127, 128, 110 }) // Also at the edges of the squares.
		{
			Map map = Flat(300);
			var planner = new Planner(map.Terrain);
			var question = new Question();
			Answer Now()
			{
				for (int i = 0; i < 400; i++)
					planner.Update(1);
				Wait(planner, question, Body.Player, new Spot(60, 60), new Spot(200, 60));
				return question.Answer;
			}
			void Fill(Cell cell)
			{
				for (int y = 0; y < 60; y++)
					map.Cells[wall, y] = cell;
			}
			Check.Equal(Answer.Found, Now(), "open ground");
			Fill(Cell.Wall);
			Check.Equal(Answer.Nearest, Now(), $"a wall at {wall}");
			Check.Equal(wall - 1, question.Way[^1].Spot.X, "the place closest to the goal");
			for (int y = 57; y < 60; y++)
				map.Cells[wall, y] = Cell.Air;
			Check.Equal(Answer.Found, Now(), $"a hole in the wall at {wall}");
		}
	}

	[Test("Y5")]
	public static void Everybody_gets_an_answer()
	{
		Map map = Random(3, 600);
		var planner = new Planner(map.Terrain);
		var random = new Random(1);
		var steps = new Steps(map.Terrain, Body.Player);
		Spot Anywhere() => steps.Below(new Spot(random.Next(20, 580), 25), 80) ?? new Spot(300, 60);
		Question[] crowd = Enumerable.Range(0, 200).Select(_ => new Question()).ToArray();
		foreach (Question question in crowd)
			planner.Ask(question, Body.Player, Anywhere(), Anywhere(), urgency: random.Next(1000));
		int updates = 0;
		for (; updates < 20_000 && planner.Waiting > 0; updates++)
		{
			planner.Update(0.2);
			if (updates % 5 == 0) // Others who are always more urgent.
				planner.Ask(crowd[0], Body.Player, Anywhere(), Anywhere(), urgency: -1000);
			if (crowd.Skip(1).All(question => question.Answer != Answer.Waiting))
				break;
		}
		Check.True(crowd.Skip(1).All(question => question.Answer != Answer.Waiting), $"{planner.Waiting} still wait after {updates} updates");
	}

	[Test("Y6")]
	public static void Bodies_need_room()
	{
		string[] Tunnel(int height) => Enumerable.Range(0, 9).Select(y => y == 8 ? "#############" : y >= 8 - height ? (y == 7 ? "A...#####...B" : "....#####....").Replace('#', '.') : "....#####....").ToArray();
		Check.Equal(Answer.Found, new Map(Tunnel(2)).Ask(new Body(0, 2)).Answer, "two blocks high in a tunnel of two");
		Check.Equal(Answer.Nearest, new Map(Tunnel(2)).Ask(new Body(0, 3)).Answer, "three blocks high in a tunnel of two");
		string[] shaft = { "A......", "==...==", "##...##", "##...##", "##...##", "##.B.##", "#######" };
		string[] narrow = { "A......", "###.###", "###.###", "###.###", "###.###", "###B###", "#######" };
		Check.Equal(Answer.Found, new Map(narrow).Ask(new Body(0, 3)).Answer, "one block wide in a shaft of one");
		Check.Equal(Answer.None, new Map(narrow).Ask(new Body(1, 3)).Answer, "three blocks wide in a shaft of one, where it cannot even stand");
		Check.Equal(Answer.Found, new Map(shaft).Ask(new Body(1, 3)).Answer, "three blocks wide in a shaft of three");
	}

	[Test("Y7")]
	public static void Without_a_way_they_go_as_near_as_possible()
	{
		Question question = new Map("...........", ".........B.", "......#####", "......#####", "......#####", "......#####", "A.....#####", "###########").Ask();
		Check.Equal(Answer.Nearest, question.Answer, "answer below a cliff");
		Check.Equal(new Step(new Spot(Edge + 5, Edge + 7), How.Walk), question.Way[^1], "last step");
		question = new Map("#####....", "#...#....", "#...#....", "#.A.#...B", "#########").Ask();
		Check.True(question.Answer == Answer.Nearest && question.Way.Count <= 1, "somebody who is locked in");
		question = new Map("....", "A...", "####", "####", "##B#", "####").Ask();
		Check.True(question.Answer is Answer.Nearest or Answer.None, "a goal inside of the ground");
	}

	private static readonly string[] Hill =
	{
		"....................",
		"......SSSSSSS.......",
		"......SSSSSSS.......",
		"......SSSSSSS.......",
		"......SSSSSSS.......",
		"A.....SSSSSSS......B",
		"####################",
	};

	[Test("Y10")]
	public static void Diggers_go_through_soft_ground_only()
	{
		Body digger = Body.Player with { Digs = 6 };
		Question ask = new Map(Hill).Ask(digger);
		Check.Equal(Answer.Found, ask.Answer, "through the hill");
		Check.True(ask.Way.Any(step => step.How == How.Dig), "they did not dig");
		Check.Equal(Answer.Nearest, new Map(Hill).Ask().Answer, "somebody without a pickaxe");
		Check.Equal(Answer.Nearest, new Map(Hill.Select(row => row.Replace('S', '#')).ToArray()).Ask(digger).Answer, "hard ground");
		string[] low = { ".....................", "......S.............", "A.....S............B", "####################" };
		Check.True(new Map(low).Ask(digger with { Digs = 12 }).Way.All(step => step.How != How.Dig), "they dig although they could jump over it");
	}

	[Test("Y10")]
	public static void Monsters_and_people_have_different_soft_ground()
	{
		Body person = Body.Player with { Digs = 6 }, monster = person with { DigsIn = Cell.Weak };
		Map hill = new(Hill), other = new(Hill);
		for (int x = 0; x < other.Cells.GetLength(0); x++)
		{
			for (int y = 0; y < other.Cells.GetLength(1); y++)
			{
				if ((other.Cells[x, y] & Cell.Soft) != 0)
					other.Cells[x, y] = Cell.Wall | Cell.Weak;
			}
		}
		Check.Equal(Answer.Nearest, hill.Ask(monster).Answer, "a monster digs where only people may");
		Check.Equal(Answer.Nearest, other.Ask(person).Answer, "somebody digs where only monsters may");
		Check.Equal(Answer.Found, other.Ask(monster).Answer, "a monster does not dig");
	}

	[Test("Y10")]
	public static void Digging_is_the_same_from_both_ends()
	{
		var found = new List<(Step Step, int Price)>();
		int count = 0;
		for (int seed = 0; seed < 6; seed++)
		{
			Map map = Random(seed);
			var random = new Random(seed);
			for (int x = 0; x < 200; x++)
			{
				for (int y = 0; y < 120; y++)
				{
					if (map.Cells[x, y] == Cell.Wall && random.Next(10) > 0)
						map.Cells[x, y] |= Cell.Soft;
				}
			}
			var steps = new Steps(map.Terrain, Bodies[seed % Bodies.Length] with { Digs = 5 });
			HashSet<(Spot, Spot, How, int)> forward = new(), backward = new();
			for (int x = 25; x < 175; x++)
			{
				for (int y = 30; y < 90; y++)
				{
					var spot = new Spot(x, y);
					steps.From(spot, How.Walk, found);
					found.Where(step => step.Step.How == How.Dig).ToList().ForEach(step => forward.Add((spot, step.Step.Spot, How.Dig, step.Price)));
					steps.To(spot, How.Walk, found);
					found.Where(step => step.Step.How == How.Dig).ToList().ForEach(step => backward.Add((step.Step.Spot, spot, How.Dig, step.Price)));
				}
			}
			bool IsInside((Spot From, Spot To, How, int) step) => new[] { step.From, step.To }.All(spot => spot.X is > 28 and < 172 && spot.Y is > 33 and < 87);
			var different = forward.Except(backward).Concat(backward.Except(forward)).Where(IsInside).ToList();
			Check.True(different.Count == 0, $"seed {seed}: {different.Count} in one direction only, such as {different.FirstOrDefault()}");
			count += forward.Count;
		}
		Check.True(count > 1000, $"only {count} steps");
	}
}
