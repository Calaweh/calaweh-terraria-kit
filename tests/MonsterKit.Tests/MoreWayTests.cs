using System;
using System.Collections.Generic;
using System.Linq;
using PathKit.Core;

namespace MonsterKit.Tests;

/// <summary>The parts of PathKit that need no game, seen by somebody who did not write it. Written by Freecode.</summary>
public static class MoreWayTests
{
	// Maps start on a square edge and at least 40 tiles from the walled border.
	private const int Pad = 64;

	private sealed class Board
	{
		private readonly Cell[,] cells;
		private readonly int left = Pad, top = Pad, width, height;
		public readonly Terrain Terrain;
		public readonly Spot A, B;

		/// <summary>Letters A and B mark a body; the place to stand is the tile below them.</summary>
		public Board(params string[] rows)
		{
			height = rows.Length;
			width = rows.Max(row => row.Length);
			cells = new Cell[width, height];
			var marks = new Dictionary<char, Spot>();
			for (int y = 0; y < height; y++)
			{
				Check.Equal(width, rows[y].Length, "map row width");
				for (int x = 0; x < width; x++)
				{
					char c = rows[y][x];
					if (c is 'A' or 'B')
						marks[c] = new Spot(left + x, top + y + 1);
					cells[x, y] = CellOf(c);
				}
			}
			A = marks['A'];
			B = marks['B'];
			Terrain = new Terrain(width + Pad * 2, height + Pad * 2, Read);
		}

		private Cell Read(int x, int y)
		{
			int column = x - left, row = y - top;
			return (uint)column < (uint)width && (uint)row < (uint)height ? cells[column, row] : Cell.Air;
		}

		/// <summary>A copy that reads the tiles as they are now, not as the planner remembers them.</summary>
		public Terrain Fresh() => new(width + Pad * 2, height + Pad * 2, Read);

		public Spot P(int col, int row) => new(left + col, top + row);

		public void Put(int col, int row, char c) => cells[col, row] = CellOf(c);

		public void Put(Spot spot, Cell cell) => cells[spot.X - left, spot.Y - top] = cell;

		private static Cell CellOf(char c) => c switch
		{
			'#' => Cell.Wall,
			'=' => Cell.Platform,
			'|' => Cell.Rope,
			'D' => Cell.Wall | Cell.Door,
			_ => Cell.Air,
		};
	}

	/// <summary>A flat hall with A at the left end and B at the right end.</summary>
	private static Board Hall(int width) => new(
		new string('.', width),
		"A" + new string('.', width - 2) + "B",
		new string('#', width));

	/// <summary>Rough ground with hills, posts, platforms, ropes and doors. The same seed gives the same map.</summary>
	private static Terrain RandomGround(int seed, int width = 96, int height = 72)
	{
		var random = new Random(seed);
		var cells = new Cell[width, height];
		int left = 10, right = width - 10, floor = height - 10;
		int top = height / 2;
		var ground = new int[width];
		for (int x = left; x < right; x++)
		{
			top = Math.Clamp(top + random.Next(7) switch { 0 => -3, 1 => -1, 2 => 1, 3 => 3, _ => 0 }, height / 4, floor - 10);
			ground[x] = top;
			for (int y = top; y < floor; y++)
				cells[x, y] = Cell.Wall;
		}
		for (int i = 0; i < 16; i++)
		{
			int x = random.Next(left + 2, right - 8), length = random.Next(3, 8), high = random.Next(8, 26);
			for (int k = 0; k < length && x + k < right; k++)
			{
				int y = ground[x + k] - high;
				if (y > 12 && cells[x + k, y] == Cell.Air)
					cells[x + k, y] = Cell.Platform;
			}
		}
		for (int i = 0; i < 18; i++)
		{
			int x = random.Next(left + 2, right - 2);
			int from = Math.Max(12, ground[x] - random.Next(5, 34)), length = random.Next(3, 16);
			for (int y = from; y < from + length && y < ground[x] - 1; y++)
				cells[x, y] |= Cell.Rope;
		}
		for (int i = 0; i < 14; i++)
		{
			int x = random.Next(left + 1, right - 1);
			bool door = random.Next(3) == 0;
			for (int y = ground[x] - 3; y < ground[x]; y++)
				cells[x, y] = door ? Cell.Wall | Cell.Door : Cell.Wall;
		}
		return new Terrain(width, height, (x, y) => cells[x, y]);
	}

	private static (Step Step, int Price)? StepFrom(Steps steps, Spot from, How came, Spot to)
	{
		var found = new List<(Step Step, int Price)>();
		steps.From(from, came, found);
		foreach ((Step step, int price) in found)
			if (step.Spot == to)
				return (step, price);
		return null;
	}

	private static (Step Step, int Price)? Back(Steps steps, Spot to, How next, Spot from)
	{
		var found = new List<(Step Step, int Price)>();
		steps.To(to, next, found);
		foreach ((Step step, int price) in found)
			if (step.Spot == from)
				return (step, price);
		return null;
	}

	/// <summary>The cheapest way by plain Dijkstra over Steps.From. Rope price depends on how one arrived, so OnRope is part of the state.</summary>
	private static (int Price, List<Step> Way)? Shortest(Steps steps, Spot start, Spot goal)
	{
		var price = new Dictionary<(Spot, bool), int>();
		var before = new Dictionary<(Spot, bool), (Spot Spot, bool OnRope, How How)>();
		var open = new PriorityQueue<(Spot Spot, bool OnRope), int>();
		(Spot, bool) first = (start, false);
		price[first] = 0;
		open.Enqueue(first, 0);
		var found = new List<(Step Step, int Price)>();
		while (open.TryDequeue(out (Spot Spot, bool OnRope) state, out int here))
		{
			if (here != price[state])
				continue;
			if (state.Spot == goal)
			{
				var way = new List<Step>();
				for (var at = state; at.Spot != start;)
				{
					var prev = before[at];
					way.Add(new Step(at.Spot, prev.How));
					at = (prev.Spot, prev.OnRope);
				}
				way.Reverse();
				return (here, way);
			}
			steps.From(state.Spot, state.OnRope ? How.Climb : How.Walk, found);
			foreach ((Step step, int more) in found)
			{
				(Spot, bool) next = (step.Spot, step.How == How.Climb);
				int total = here + more;
				if (price.TryGetValue(next, out int old) && old <= total)
					continue;
				price[next] = total;
				before[next] = (state.Spot, state.OnRope, step.How);
				open.Enqueue(next, total);
			}
		}
		return null;
	}

	/// <summary>Walks a list of steps on the given ground; returns the price, or null if a step does not fit or the goal is not reached.</summary>
	private static int? Follow(Steps steps, Spot from, List<Step> way, Spot goal)
	{
		var found = new List<(Step Step, int Price)>();
		int price = 0;
		Spot at = from;
		How came = How.Walk;
		foreach (Step step in way)
		{
			steps.From(at, came, found);
			int? best = null;
			foreach ((Step other, int more) in found)
				if (other == step && (best is null || more < best))
					best = more;
			if (best is null)
				return null;
			price += best.Value;
			(at, came) = (step.Spot, step.How);
		}
		return at == goal ? price : null;
	}

	private static Question Ask(Planner planner, Spot from, Spot to, int tolerance = 0)
	{
		var question = new Question();
		planner.Ask(question, Body.Player, from, to, tolerance);
		return question;
	}

	private static void Run(Planner planner, IEnumerable<Question> people, int mostUpdates)
	{
		for (int i = 0; i < mostUpdates && people.Any(person => person.Answer == Answer.Waiting); i++)
			planner.Update(0.2);
	}

	private static Question Solve(Planner planner, Body body, Spot from, Spot to, int mostUpdates = 4000)
	{
		var question = new Question();
		planner.Ask(question, body, from, to);
		for (int i = 0; i < mostUpdates && question.Answer == Answer.Waiting; i++)
			planner.Update(0.2);
		return question;
	}

	private static void Pump(Planner planner, int updates)
	{
		for (int i = 0; i < updates; i++)
			planner.Update(0.2);
	}

	[Test("Y1")]
	public static void Steps_go_both_ways_on_random_ground()
	{
		Body[] bodies = { Body.Player, new(1, 2), new(0, 2, Climbs: false, OpensDoors: false) };
		foreach (int seed in new[] { 3, 11 })
		{
			Terrain terrain = RandomGround(seed);
			foreach (Body body in bodies)
			{
				var steps = new Steps(terrain, body);
				var forward = new List<(Step Step, int Price)>();
				var backward = new List<(Step Step, int Price)>();
				int moves = 0;
				for (int x = 10; x < terrain.Width - 10; x++)
				{
					for (int y = 10; y < terrain.Height - 10; y++)
					{
						var spot = new Spot(x, y);
						// The rope price looks at came in From and at next in To; compare them with the same value.
						foreach (How how in new[] { How.Walk, How.Climb, How.Drop })
						{
							steps.From(spot, how, forward);
							foreach ((Step step, int price) in forward)
							{
								moves++;
								var back = Back(steps, step.Spot, how, spot);
								Check.True(back != null, $"From {spot} {how} to {step.Spot} {step.How} has no way back");
								// To gives the way as seen from the place before: same place, same how, same price.
								Check.Equal(new Step(spot, step.How), back!.Value.Step, "backward way");
								Check.Equal(price, back.Value.Price, "backward price");
							}
							steps.To(spot, how, backward);
							foreach ((Step step, int price) in backward)
							{
								moves++;
								var there = StepFrom(steps, step.Spot, how, spot);
								Check.True(there != null, $"To {spot} {how} from {step.Spot} {step.How} has no way forward");
								Check.Equal(new Step(spot, step.How), there!.Value.Step, "forward way");
								Check.Equal(price, there.Value.Price, "forward price");
							}
						}
					}
				}
				Check.True(moves > 100, $"random ground has moves to check ({moves})");
			}
		}
	}

	[Test("Y1")]
	public static void One_tile_step_is_walking()
	{
		var map = new Board(
			".....A",
			"B...##",
			"######",
			"######");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		var up = StepFrom(steps, map.P(3, 2), How.Walk, map.P(4, 1));
		Check.True(up != null, "can step up one tile");
		Check.Equal(new Step(map.P(4, 1), How.Walk), up!.Value.Step, "a one tile step up is a walk");
		Check.Equal(2, up.Value.Price, "price of stepping up");
		Check.Equal((new Step(map.P(3, 2), How.Walk), 2), Back(steps, map.P(4, 1), How.Walk, map.P(3, 2)).Value, "the step back down");
		var down = StepFrom(steps, map.P(5, 1), How.Walk, map.P(4, 1));
		Check.True(down != null, "can walk down one tile");
		Check.Equal(new Step(map.P(4, 1), How.Walk), down!.Value.Step, "a one tile step down is a walk");
		Check.Equal(2, down.Value.Price, "price of stepping down");
		var path = Shortest(steps, map.B, map.A);
		Check.True(path != null && path.Value.Price == 10, "A and B are joined by five walks");
	}

	[Test("Y1")]
	public static void Three_tile_wall_needs_a_jump()
	{
		var map = new Board(
			".....#.....",
			".....#.....",
			"A....#....B",
			"###########");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		var jump = StepFrom(steps, map.P(4, 3), How.Walk, map.P(5, 0));
		Check.True(jump != null, "the top of a three tile wall can be reached");
		Check.Equal(new Step(map.P(5, 0), How.Walk), jump!.Value.Step, "jumping over is a walk step");
		Check.Equal(10, jump.Value.Price, "price of a jump");
		Check.Equal((new Step(map.P(4, 3), How.Walk), 10), Back(steps, map.P(5, 0), How.Walk, map.P(4, 3)).Value, "jumping is found backwards too");
		var path = Shortest(steps, map.A, map.B);
		Check.True(path != null, "the wall can be crossed");
		Check.Equal(34, path!.Value.Price, "jump over and drop down");
	}

	[Test("Y1")]
	public static void Four_tile_wall_blocks_the_way()
	{
		var map = new Board(
			".....#.....",
			".....#.....",
			".....#.....",
			"A....#....B",
			"###########");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		Check.True(StepFrom(steps, map.P(4, 4), How.Walk, map.P(5, 1)) == null, "a four tile wall is too high to jump");
		Check.True(Shortest(steps, map.A, map.B) == null, "the wall cannot be crossed");
	}

	[Test("Y1")]
	public static void Rope_goes_up_and_down()
	{
		// A rope from an upper floor to a floor seven rows lower: too deep to drop, so both ways use the rope.
		// The last tile of the upper floor is a platform so the body is not blocked beside the rope.
		var map = new Board(
			"..............",
			"..............",
			"......|.......",
			"B.....|.......",
			"#####=|.......",
			"......|.......",
			"......|.......",
			"......|.......",
			"......|.......",
			"......|.......",
			"......|.....A.",
			"......########");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		Check.True(steps.CanHang(map.P(6, 6)), "the middle of the rope is a hanging place");
		var onto = StepFrom(steps, map.P(6, 11), How.Walk, map.P(6, 10));
		Check.True(onto != null, "can climb onto the rope");
		Check.Equal(new Step(map.P(6, 10), How.Climb), onto!.Value.Step, "going up is climbing");
		Check.Equal(8, onto.Value.Price, "first step onto a rope");
		var on = StepFrom(steps, map.P(6, 10), How.Climb, map.P(6, 9));
		Check.True(on != null, "can go on climbing");
		Check.Equal(2, on!.Value.Price, "continuing on a rope is cheaper");
		Check.Equal((new Step(map.P(6, 10), How.Climb), 2), Back(steps, map.P(6, 9), How.Climb, map.P(6, 10)).Value, "climbing is found backwards");
		var off = StepFrom(steps, map.P(6, 4), How.Walk, map.P(6, 5));
		Check.True(off != null, "can climb down from the top");
		Check.Equal(new Step(map.P(6, 5), How.Climb), off!.Value.Step, "going down is climbing");
		Check.Equal(8, off.Value.Price, "first step down onto a rope");
		var up = Shortest(steps, map.A, map.B);
		var down = Shortest(steps, map.B, map.A);
		Check.True(up != null && up.Value.Way.Any(step => step.How == How.Climb), "A reaches B by climbing up");
		Check.True(down != null && down.Value.Way.Any(step => step.How == How.Climb), "B reaches A by climbing down");
		Check.Equal(44, up!.Value.Price, "price of the way up");
		Check.Equal(44, down!.Value.Price, "price of the way down");
	}

	[Test("Y1")]
	public static void Platform_can_be_dropped_through()
	{
		// Walls on both sides leave dropping through the platform as the only way down.
		var map = new Board(
			"#...#",
			"#A..#",
			".===.",
			".....",
			"...B.",
			"#####");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		var floor = map.P(1, 5);
		var drop = StepFrom(steps, map.A, How.Walk, floor);
		Check.True(drop != null, "can drop through the platform");
		Check.Equal(new Step(floor, How.Drop), drop!.Value.Step, "going down through a platform is a drop");
		Check.Equal(16, drop.Value.Price, "price of dropping three rows through a platform");
		Check.Equal((new Step(map.A, How.Drop), 16), Back(steps, floor, How.Walk, map.A).Value, "dropping is found backwards too");
		var path = Shortest(steps, map.A, map.B);
		Check.True(path != null && path.Value.Way.Any(step => step.How == How.Drop), "the way goes down through the platform");
		Check.Equal(20, path!.Value.Price, "price of the way down through the platform");
	}

	[Test("Y1")]
	public static void Door_can_be_walked_through()
	{
		var map = new Board(
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....D......",
			".....D......",
			"A....D.....B",
			"############");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B) && steps.CanStand(map.P(5, 8)), "the open door is free to stand in");
		var through = StepFrom(steps, map.P(4, 8), How.Walk, map.P(5, 8));
		Check.True(through != null, "can walk onto the door");
		Check.Equal(2, through!.Value.Price, "walking through a door");
		var path = Shortest(steps, map.A, map.B);
		Check.True(path != null, "the open door can be walked through");
		Check.Equal(22, path!.Value.Price, "price through the door");
	}

	[Test("Y1")]
	public static void Closed_door_is_a_wall()
	{
		var map = new Board(
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....D......",
			".....D......",
			"A....D.....B",
			"############");
		var steps = new Steps(map.Terrain, new Body(0, 3, OpensDoors: false));
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		Check.True(!steps.CanStand(map.P(5, 8)), "a closed door is not free to stand in");
		Check.True(StepFrom(steps, map.P(4, 8), How.Walk, map.P(5, 8)) == null, "cannot walk into a closed door");
		Check.True(Shortest(steps, map.A, map.B) == null, "a closed door cannot be walked through");
	}

	[Test("Y1")]
	public static void Six_row_drop_is_walked()
	{
		var map = new Board(
			"......",
			"......",
			"......",
			"......",
			".A....",
			"####..",
			"......",
			"......",
			"......",
			"......",
			"....B.",
			"######");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		var down = StepFrom(steps, map.P(3, 5), How.Walk, map.B);
		Check.True(down != null, "can walk over a six row edge");
		Check.Equal(new Step(map.B, How.Walk), down!.Value.Step, "walking over an edge is a walk step");
		Check.Equal(14, down.Value.Price, "price of falling six rows");
		Check.Equal((new Step(map.P(3, 5), How.Walk), 14), Back(steps, map.B, How.Walk, map.P(3, 5)).Value, "the edge is found backwards too");
		var path = Shortest(steps, map.A, map.B);
		Check.True(path != null && path.Value.Price == 18, "A reaches the bottom of the six row drop");
	}

	[Test("Y1")]
	public static void Seven_row_drop_is_refused()
	{
		var map = new Board(
			"......",
			"......",
			"......",
			"......",
			".A....",
			"####..",
			"......",
			"......",
			"......",
			"......",
			"......",
			"....B.",
			"######");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		Check.True(StepFrom(steps, map.P(3, 5), How.Walk, map.B) == null, "a seven row edge is too deep to walk over");
		Check.True(Shortest(steps, map.A, map.B) == null, "A cannot reach the bottom of the seven row drop");
	}

	[Test("Y2")]
	public static void Field_price_matches_plain_dijkstra()
	{
		Body[] bodies = { Body.Player, new(1, 2), new(0, 2, Climbs: false, OpensDoors: false) };
		int worst = 0, compared = 0, missed = 0, byRope = 0;
		string firstMiss = "";
		foreach (int seed in new[] { 3, 11 })
		{
			Terrain terrain = RandomGround(seed);
			for (int b = 0; b < bodies.Length; b++)
			{
				Body body = bodies[b];
				var steps = new Steps(terrain, body);
				var random = new Random(seed * 100 + b);
				Spot? picked = null;
				for (int tries = 0; tries < 2000 && picked == null; tries++)
				{
					var spot = new Spot(random.Next(terrain.Width / 4, terrain.Width * 3 / 4), random.Next(14, terrain.Height - 14));
					if (steps.CanStand(spot))
						picked = spot;
				}
				Check.True(picked != null, "a place to stand for the goal");
				Spot goal = picked!.Value;
				var field = new Field(terrain, body, goal);
				while (!field.IsComplete && field.Count < 40_000)
					field.Grow(512);
				Check.True(field.IsComplete, "the field finished growing");
				int found = 0;
				for (int tries = 0; tries < 4000 && found < 12; tries++)
				{
					var from = new Spot(random.Next(11, terrain.Width - 11), random.Next(11, terrain.Height - 11));
					int? price = field.PriceFrom(from);
					if (price == null)
						continue;
					found++;
					compared++;
					var path = Shortest(steps, from, goal);
					if (path == null)
					{
						missed++;
						if (firstMiss.Length == 0)
							firstMiss = $"seed {seed} body {b} from {from} to {goal}: field says {price}, Dijkstra finds no way";
						continue;
					}
					if (path.Value.Way.Any(step => step.How == How.Climb))
						byRope++;
					int diff = Math.Abs(price.Value - path.Value.Price);
					if (diff > worst)
					{
						worst = diff;
						if (diff > 0)
							Console.WriteLine($"     K2 difference {diff}: seed {seed} body {b} from {from} to {goal}, field {price}, Dijkstra {path.Value.Price}");
					}
				}
				Check.True(found >= 5, $"enough starts compared ({found})");
			}
		}
		Console.WriteLine($"     K2: compared {compared} ways ({byRope} by rope), worst price difference {worst}");
		Check.Equal(0, missed, $"places with a field price must have a way ({firstMiss})");
		Check.Equal(0, worst, $"Field price vs plain Dijkstra (compared {compared}, missed {missed})");
	}

	[Test("Y3")]
	public static void People_with_the_same_goal_share_one_field()
	{
		Board board = Hall(120);
		var planner = new Planner(board.Terrain);
		var people = new List<Question>();
		for (int i = 0; i < 100; i++)
			people.Add(Ask(planner, board.P(i, 2), board.P(115, 2)));
		Run(planner, people, 400);
		Check.True(people.All(person => person.Answer == Answer.Found), "everyone with the same goal is answered");
		Check.Equal(1, planner.Fields, "fields for one goal");
		Check.Equal(0, planner.Waiting, "nobody waiting");

		// A goal 4 tiles away is close enough for tolerance 6.
		board = Hall(110);
		planner = new Planner(board.Terrain);
		people.Clear();
		for (int i = 0; i < 50; i++)
			people.Add(Ask(planner, board.P(i, 2), board.P(70, 2)));
		Run(planner, people, 400);
		Check.True(people.All(person => person.Answer == Answer.Found), "the first people are answered");
		for (int i = 0; i < 50; i++)
			people.Add(Ask(planner, board.P(i, 2), board.P(74, 2), 6));
		Run(planner, people, 400);
		Check.True(people.All(person => person.Answer == Answer.Found), "people with a nearby goal are answered");
		Check.Equal(1, planner.Fields, "fields when the goal is within tolerance");
		Check.Equal(0, planner.Waiting, "nobody waiting with tolerance");
	}

	[Test("O13")]
	public static void An_open_door_is_no_new_map()
	{
		var board = new Board(
			"################",
			"........D.......",
			"........D.......",
			"A.......D......B",
			"################");
		var planner = new Planner(board.Terrain);
		void Door(Cell cell)
		{
			for (int row = 1; row <= 3; row++)
				board.Put(board.P(8, row), cell);
			Pump(planner, 90);
		}
		Solve(planner, Body.Player, board.A, board.B);
		int begun = planner.Begun;
		Cell[] states = { Cell.Door, Cell.Wall | Cell.Door };
		for (int i = 0; i < 6; i++)
		{
			Door(states[i % 2]);
			Check.Equal(Answer.Found, Solve(planner, Body.Player, board.A, board.B).Answer, "the way through the door");
		}
		Check.Equal(begun, planner.Begun, "maps after a door was opened and closed");
		Door(Cell.Wall);
		Check.True(Solve(planner, Body.Player, board.A, board.B).Answer != Answer.Found, "a wall in place of the door is noticed");
	}

	[Test("Y4")]
	public static void Planner_notices_walls_and_holes()
	{
		// A high wall goes up on the answered way: the way must climb the wall and cross the deck above.
		var board = new Board(
			"................",
			"................",
			"................",
			"................",
			"................",
			".........#####..",
			"................",
			"................",
			"A..............B",
			"################");
		var planner = new Planner(board.Terrain);
		Question q = Solve(planner, Body.Player, board.A, board.B);
		Check.Equal(Answer.Found, q.Answer, "answer before the wall");
		var before = Shortest(new Steps(board.Fresh(), Body.Player), board.A, board.B);
		Check.Equal(30, before!.Value.Price, "shortest price before the wall");
		Check.Equal(30, Follow(new Steps(board.Fresh(), Body.Player), board.A, q.Way, board.B) ?? -1, "the first way goes along the ground");
		board.Put(8, 6, '#');
		board.Put(8, 7, '#');
		board.Put(8, 8, '#');
		Pump(planner, 90);
		q = Solve(planner, Body.Player, board.A, board.B);
		Check.Equal(Answer.Found, q.Answer, "answer after the wall");
		var walled = Shortest(new Steps(board.Fresh(), Body.Player), board.A, board.B);
		Check.Equal(46, walled!.Value.Price, "shortest price after the wall");
		Check.Equal(46, Follow(new Steps(board.Fresh(), Body.Player), board.A, q.Way, board.B) ?? -1, "the way goes over the deck");
		Check.Equal(15, q.Way.Count, "steps in the way after the wall");
		Check.Equal(23, q.Length, "length after the wall");
		Check.True(q.Way.Any(step => step.Spot == board.P(8, 6)), "the way climbs the wall");
		Check.True(q.Way.Any(step => step.Spot == board.P(13, 5)), "the way crosses the deck");

		// A hole opens in a wall that had no way through.
		board = new Board(
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			".....#......",
			"A....#.....B",
			"############");
		planner = new Planner(board.Terrain);
		q = Solve(planner, Body.Player, board.A, board.B);
		Check.True(q.Answer is Answer.Nearest or Answer.None, "no way through the wall at first");
		board.Put(5, 5, '.');
		board.Put(5, 6, '.');
		board.Put(5, 7, '.');
		Pump(planner, 90);
		q = Solve(planner, Body.Player, board.A, board.B);
		var opened = Shortest(new Steps(board.Fresh(), Body.Player), board.A, board.B);
		Check.Equal(Answer.Found, q.Answer, "answer after opening the wall");
		Check.Equal(22, opened!.Value.Price, "shortest price through the hole");
		Check.Equal(22, Follow(new Steps(board.Fresh(), Body.Player), board.A, q.Way, board.B) ?? -1, "the way goes through the hole");
		Check.Equal(11, q.Length, "length through the hole");

		// The hole is in the wall right at the edge of a 32 tile square.
		board = new Board(
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"................................#...............",
			"........................A.......#.......B.......",
			"################################################");
		planner = new Planner(board.Terrain);
		q = Solve(planner, Body.Player, board.A, board.B);
		Check.True(q.Answer is Answer.Nearest or Answer.None, "no way through the wall at the square edge at first");
		board.Put(32, 7, '.');
		board.Put(32, 8, '.');
		board.Put(32, 9, '.');
		Pump(planner, 90);
		q = Solve(planner, Body.Player, board.A, board.B);
		var edge = Shortest(new Steps(board.Fresh(), Body.Player), board.A, board.B);
		Check.Equal(Answer.Found, q.Answer, "answer after opening the hole at the square edge");
		Check.Equal(32, edge!.Value.Price, "shortest price through the hole at the square edge");
		Check.Equal(32, Follow(new Steps(board.Fresh(), Body.Player), board.A, q.Way, board.B) ?? -1, "the way goes through the hole at the square edge");
		Check.Equal(16, q.Length, "length through the hole at the square edge");
		Check.True(q.Way.Any(step => step.Spot == board.P(32, 10)), "the way uses the hole column");
	}

	[Test("Y5")]
	public static void Two_hundred_people_all_get_an_answer()
	{
		Board board = Hall(240);
		var planner = new Planner(board.Terrain);
		var people = new List<Question>();
		for (int i = 0; i < 200; i++)
			people.Add(Ask(planner, board.P(i, 2), board.P(220 - i, 2)));
		int updates = 0;
		while (people.Any(person => person.Answer == Answer.Waiting) && updates < 2000)
		{
			planner.Update(0.2);
			updates++;
		}
		Check.True(people.All(person => person.Answer == Answer.Found), $"everyone answered within {updates} updates");
		Check.Equal(0, planner.Waiting, "nobody left waiting");
		Console.WriteLine($"     K5: 200 people with 200 goals answered in {updates} updates of 0.2 ms");
	}

	[Test("Y6")]
	public static void Wide_body_cannot_pass_a_narrow_hole()
	{
		// A one tile wide hole in the upper floor: a narrow body drops through. The feet of a body with Side 1 bridge the hole, so it walks across and never gets down.
		var map = new Board(
			"..............",
			"..............",
			"A.............",
			"#####.########",
			"..............",
			"..............",
			"..............",
			"..........B...",
			"##############");
		var narrow = new Steps(map.Terrain, Body.Player);
		var wide = new Steps(map.Terrain, new Body(1, 3));
		Check.True(narrow.CanStand(map.A) && narrow.CanStand(map.B), "both ends are standing places for a narrow body");
		Check.True(wide.CanStand(map.A) && wide.CanStand(map.B), "both ends are standing places for a wide body");
		var drop = StepFrom(narrow, map.P(4, 3), How.Walk, map.P(5, 8));
		Check.True(drop != null && drop.Value.Step.How == How.Walk, "a narrow body drops through the one tile hole");
		Check.Equal(12, drop!.Value.Price, "price of dropping five rows through the hole");
		Check.True(StepFrom(wide, map.P(4, 3), How.Walk, map.P(5, 8)) == null, "a body with Side 1 cannot drop through the one tile hole");
		var path = Shortest(narrow, map.A, map.B);
		Check.True(path != null && path.Value.Price == 30, "a narrow body passes the one tile hole");
		Check.True(Shortest(wide, map.A, map.B) == null, "a body with Side 1 cannot pass the one tile hole");
	}

	[Test("Y6")]
	public static void Tall_body_cannot_pass_a_low_hole()
	{
		// A wall with a hole two rows high, open two rows above the ground.
		var map = new Board(
			".....#.....",
			".....#.....",
			".....#.....",
			".....#.....",
			".....#.....",
			".....#.....",
			"...........",
			"A.........B",
			"###########");
		var shortBody = new Steps(map.Terrain, new Body(0, 2));
		var tallBody = new Steps(map.Terrain, Body.Player);
		Check.True(shortBody.CanStand(map.A) && shortBody.CanStand(map.B), "both ends are standing places for a short body");
		Check.True(tallBody.CanStand(map.A) && tallBody.CanStand(map.B), "both ends are standing places for a tall body");
		Check.True(shortBody.CanStand(map.P(5, 8)), "the two tile hole fits a body with Height 2");
		Check.True(!tallBody.CanStand(map.P(5, 8)), "the two tile hole does not fit a body with Height 3");
		Check.True(Shortest(shortBody, map.A, map.B) != null, "a body with Height 2 passes the two tile hole");
		Check.True(Shortest(tallBody, map.A, map.B) == null, "a body with Height 3 cannot pass the two tile hole");
	}

	[Test("Y7")]
	public static void Unreachable_goal_goes_to_the_nearest_place()
	{
		var map = new Board(
			".......#........",
			".......#........",
			".......#........",
			".......#........",
			"A......#.......B",
			"################",
			"################");
		var planner = new Planner(map.Terrain);
		var q = new Question();
		planner.Ask(q, Body.Player, map.A, map.B);
		int updates = 0;
		while (q.Answer == Answer.Waiting && updates++ < 500)
			planner.Update(0.2);
		Check.Equal(Answer.Nearest, q.Answer, "an unreachable goal answers with the nearest place");
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(q.Way.Count > 0, "the way to the nearest place is given");
		Check.Equal(map.P(6, 5), q.Way[^1].Spot, "the nearest place to the goal");
		Check.Equal(6, q.Length, "length to the nearest place");
		Check.Equal(q.Way.Count, q.Length, "the length is the number of steps to the nearest place");
		Check.True(Follow(steps, map.A, q.Way, map.P(6, 5)) != null, "the way to the nearest place can be walked");
	}

	[Test("Y7")]
	public static void Enclosed_body_gets_no_way_and_does_not_hang()
	{
		var map = new Board(
			".###.......",
			".#.#.......",
			".#.#.......",
			".#A#......B",
			"###########");
		var planner = new Planner(map.Terrain);
		var steps = new Steps(map.Terrain, Body.Player);
		Check.True(steps.CanStand(map.A) && steps.CanStand(map.B), "both ends are standing places");
		Check.True(Shortest(steps, map.A, map.B) == null, "the walled in body has no step out");
		var q = new Question();
		planner.Ask(q, Body.Player, map.A, map.B);
		int updates = 0;
		while (q.Answer == Answer.Waiting && updates++ < 500)
			planner.Update(0.2);
		Check.True(q.Answer is Answer.None or Answer.Nearest, $"a walled in body gets None or an empty way (got {q.Answer})");
		Check.Equal(0, q.Way.Count, "no steps out of the walled in place");
		Check.Equal(0, planner.Waiting, "not left waiting");
	}
}
