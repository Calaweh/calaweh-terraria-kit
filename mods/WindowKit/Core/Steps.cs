using System;
using System.Collections.Generic;
using System.Numerics;

namespace WindowKit.Core;

/// <summary>From one button to the next with a gamepad, whatever their arrangement.</summary>
public static class Steps
{
	private const float Sideways = 2.5f; // So much worse than ahead.

	/// <summary>The best button in this direction, or the same one when there is none.</summary>
	/// <param name="way">One of the four directions, with a length of 1. Y grows downwards.</param>
	public static int Next(IReadOnlyList<Vector2> buttons, int from, Vector2 way)
	{
		int best = from;
		float least = float.MaxValue;
		for (int i = 0; i < buttons.Count; i++)
		{
			Vector2 there = buttons[i] - buttons[from];
			float ahead = Vector2.Dot(there, way), aside = Math.Abs(Vector2.Dot(there, new Vector2(-way.Y, way.X)));
			float cost = ahead + aside * Sideways;
			if (i != from && ahead > 1 && cost < least)
				(best, least) = (i, cost);
		}
		return best;
	}

	/// <summary>Where to begin: the first from the top, and of those the first from the left.</summary>
	public static int First(IReadOnlyList<Vector2> buttons)
	{
		int first = 0;
		for (int i = 1; i < buttons.Count; i++)
		{
			if (buttons[i].Y < buttons[first].Y - 1 || Math.Abs(buttons[i].Y - buttons[first].Y) <= 1 && buttons[i].X < buttons[first].X)
				first = i;
		}
		return first;
	}
}
