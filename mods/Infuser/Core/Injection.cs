using System;

namespace Infuser.Core;

public enum Stage { None, Clamp, Reach, Charge, Blast, Release }

/// <summary>What the chair does to a player: hold, bring the needle, inject, strike, let go. Knows nothing about the game.</summary>
public sealed class Injection
{
	// The pictures of each stage in the order of art/scripts/chair.py, and how many updates each of them stays.
	private static readonly (int First, int Pictures, int Ticks)[] stages = { (0, 0, 1), (18, 5, 3), (23, 5, 3), (28, 9, 3), (37, 17, 4), (54, 5, 4) };

	public Stage Stage { get; private set; }

	/// <summary>Updates since this stage began.</summary>
	public int Time { get; private set; }

	/// <summary>The player cannot leave.</summary>
	public bool Holds => Stage is Stage.Clamp or Stage.Reach or Stage.Charge or Stage.Blast;

	/// <summary>From 0 to 1 within this stage.</summary>
	public float Progress => (float)Time / Length(Stage);

	/// <summary>Number in the picture of the chair. Only while something happens.</summary>
	public int Frame => stages[(int)Stage].First + Time / stages[(int)Stage].Ticks;

	/// <summary>Number in the picture of the light, or -1.</summary>
	public int LightFrame => Stage is Stage.Charge or Stage.Blast ? Frame - stages[(int)Stage.Charge].First : -1;

	public static int Length(Stage stage) => Math.Max(1, stages[(int)stage].Pictures * stages[(int)stage].Ticks);

	public bool Start()
	{
		if (Holds)
			return false;
		(Stage, Time) = (Stage.Clamp, 0);
		return true;
	}

	/// <summary>Lets go at once.</summary>
	public void Stop()
	{
		if (!Holds)
			return;
		// Clamps that are only half closed open from there.
		float closed = Stage == Stage.Clamp ? Progress : 1;
		(Stage, Time) = (Stage.Release, (int)((1 - closed) * (Length(Stage.Release) - 1)));
	}

	public void Clear() => (Stage, Time) = (Stage.None, 0);

	/// <summary>Call once per update.</summary>
	/// <param name="steps">More than 1 is faster.</param>
	/// <returns>True once, when the medicine strikes.</returns>
	public bool Tick(int steps = 1)
	{
		bool strikes = false;
		for (; steps > 0 && Stage != Stage.None; steps--)
		{
			if (++Time < Length(Stage))
				continue;
			(Stage, Time) = (Stage == Stage.Release ? Stage.None : Stage + 1, 0);
			strikes |= Stage == Stage.Blast;
		}
		return strikes;
	}
}
