using System.Linq;
using Infuser.Core;

namespace MonsterKit.Tests;

/// <summary>The parts of the Infuser chair that need no game.</summary>
public static class SeatTests
{
	[Test("Q2")]
	public static void Injection_strikes_once_and_ends()
	{
		var injection = new Injection();
		Check.True(!injection.Tick() && injection.LightFrame == -1, "nothing happens without a start");
		Check.True(injection.Start() && !injection.Start(), "starts only once");
		int strikes = 0, last = 17, time = 0;
		for (; injection.Stage != Stage.None; time++)
		{
			Check.True(injection.Frame == last || injection.Frame == last + 1, "no picture is left out");
			last = injection.Frame;
			Check.Equal(injection.Stage is Stage.Charge or Stage.Blast, injection.LightFrame >= 0, "light");
			strikes += injection.Tick() ? 1 : 0;
		}
		Check.Equal(1, strikes, "strikes");
		Check.Equal(145, time, "updates");
		Check.Equal(58, last, "last picture");
	}

	[Test("Q2")]
	public static void Hurrying_leaves_nothing_out()
	{
		for (int steps = 2; steps < 200; steps++)
		{
			var injection = new Injection();
			injection.Start();
			int strikes = 0;
			while (injection.Stage != Stage.None)
				strikes += injection.Tick(steps) ? 1 : 0;
			Check.Equal(1, strikes, $"strikes with {steps} steps");
		}
	}

	[Test("Q2")]
	public static void Stopping_opens_the_clamps()
	{
		for (int when = 0; when < 125; when++)
		{
			var injection = new Injection();
			injection.Start();
			injection.Tick(when);
			injection.Stop();
			Check.True(!injection.Holds && injection.Frame is >= 54 and <= 58, $"stopped after {when}");
			Check.True(!injection.Tick(500) && injection.Stage == Stage.None, "nothing strikes afterwards");
		}
	}

	[Test("Q5")]
	public static void Talents_do_not_overlap()
	{
		int[][] trees = { new int[0], new[] { -1 }, new[] { -1, 0, 0, 2, -1, 4, 5, -1 }, new[] { 1, 0 }, new[] { -1, 0, 1, 2, 2, 2, -1 }, new[] { 3, 3, 3, -1, 0 } };
		foreach (int[] parents in trees)
		{
			var places = Tree.Place(parents);
			for (int i = 0; i < places.Length; i++)
			{
				for (int k = 0; k < i; k++)
					Check.True(places[i].Row != places[k].Row || System.Math.Abs(places[i].Column - places[k].Column) >= 1, $"{i} and {k} overlap");
				if (parents[i] >= 0 && parents[parents[i]] != i)
					Check.Equal(places[parents[i]].Row + 1, places[i].Row, "row below what it needs");
			}
		}
		Check.Equal(0.5f, Tree.Place(new[] { -1, 0, 0 })[0].Column, "in the middle above two");
	}
}
