using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using WindowKit.Core;

namespace MonsterKit.Tests;

/// <summary>Going from button to button with a gamepad.</summary>
public static class WindowTests
{
	private static readonly Vector2 Up = new(0, -1), Down = new(0, 1), Left = new(-1, 0), Right = new(1, 0);

	[Test("GA11")]
	public static void The_stick_goes_to_the_next_button_and_stops_at_the_end()
	{
		Vector2[] list = { new(100, 200), new(100, 100), new(100, 150) };
		Check.Equal(1, Steps.First(list), "it begins at the top");
		Check.Equal(2, Steps.Next(list, 1, Down), "one down");
		Check.Equal(0, Steps.Next(list, 2, Down), "two down");
		Check.Equal(0, Steps.Next(list, 0, Down), "at the end");
		Check.Equal(1, Steps.Next(list, 1, Left), "nothing beside it");
		Vector2[] rows = { new(150, 100), new(50, 100), new(50, 160), new(150, 160) };
		Check.Equal(1, Steps.First(rows), "the first from the left");
		Check.Equal(0, Steps.Next(rows, 1, Right), "to the right");
		Check.Equal(3, Steps.Next(rows, 0, Down), "straight down");
	}

	[Test("GA11")]
	public static void Every_button_of_a_tree_can_be_reached()
	{
		// Rows of different lengths, not one below the other, as in a tree of talents.
		Vector2[] tree = { new(200, 40), new(90, 108), new(310, 108), new(52, 176), new(128, 176), new(272, 176), new(348, 176), new(200, 244) };
		foreach (int start in Enumerable.Range(0, tree.Length))
		{
			var seen = new HashSet<int> { start };
			var next = new Queue<int>(seen);
			while (next.TryDequeue(out int at))
			{
				foreach (Vector2 way in new[] { Up, Down, Left, Right })
				{
					if (seen.Add(Steps.Next(tree, at, way)))
						next.Enqueue(Steps.Next(tree, at, way));
				}
			}
			Check.Equal(tree.Length, seen.Count, $"buttons that can be reached from {start}");
		}
	}
}
