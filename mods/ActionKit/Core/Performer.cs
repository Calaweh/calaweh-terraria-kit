using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ActionKit.Core;

/// <summary>
/// Lets one body do one move at a time. Whoever asks a little too early is remembered for a moment, so that fast players do not lose a key.
/// It costs next to nothing while nothing is done.
/// </summary>
public sealed class Performer<TBody>(TBody body) where TBody : class
{
	/// <summary>Updates for which a move waits for its turn.</summary>
	public const int Patience = 12;

	private Dictionary<Move<TBody>, int> readyAt; // Only for moves with a cooldown.
	private Move<TBody> waiting;
	private Vector2 waitingAim;
	private int waitsUntil, clock, numbers;

	public TBody Body => body;

	/// <summary>Null when nothing is done.</summary>
	public Run<TBody> Current { get; private set; }

	/// <summary>Another one for every move that begins. Two computers with the same number show the same.</summary>
	public int Number { get; private set; }

	/// <summary>The next move, which waits for its turn.</summary>
	public Move<TBody> Waiting => waiting;

	/// <summary>A move has begun, for sounds, effects and the network.</summary>
	public event Action<Run<TBody>> Began;

	/// <summary>A move is over. False when it was broken off.</summary>
	public event Action<Run<TBody>, bool> Ended;

	public bool IsReady(Move<TBody> move) => readyAt == null || !readyAt.TryGetValue(move, out int time) || clock >= time;

	/// <summary>Whether it could begin right now.</summary>
	public bool Can(Move<TBody> move) => (Current == null || move.Priority > Current.Move.Priority || move.Priority == Current.Move.Priority && Current.Move.MayBeCutBy(move, Current)) && IsReady(move) && move.CanStart(body);

	/// <summary>Begins it now, or as soon as it can within the next moments. Only where it is decided.</summary>
	/// <returns>True when it has begun.</returns>
	public bool Ask(Move<TBody> move, Vector2 aim = default, int patience = Patience)
	{
		if (Can(move))
		{
			waiting = null;
			Start(move, aim, unchecked(++numbers * 7919 + Environment.TickCount));
			return true;
		}
		(waiting, waitingAim, waitsUntil) = (move, aim, clock + patience);
		return false;
	}

	/// <summary>Begins it without a question, because another computer has decided so.</summary>
	/// <param name="number">As told by the other computer. 0 for a new one.</param>
	public Run<TBody> Start(Move<TBody> move, Vector2 aim, int seed, int age = 0, int number = 0)
	{
		Finish(false);
		if (move.Cooldown > 0)
			(readyAt ??= new())[move] = clock - age + move.Cooldown;
		Number = number > 0 ? number : Number % 255 + 1;
		var run = new Run<TBody>(body, move, aim, seed, age);
		Current = run;
		Began?.Invoke(run);
		return run;
	}

	/// <summary>Breaks off what is done, for example because of a hit, and forgets what was asked for.</summary>
	public void Stop()
	{
		waiting = null;
		Finish(false);
	}

	/// <summary>Once per update.</summary>
	public void Update()
	{
		clock++;
		if (Current is Run<TBody> run && !run.Step() && Current == run) // A move may begin another one or stop.
			Finish(true);
		if (waiting == null)
			return;
		if (clock > waitsUntil)
			waiting = null;
		else if (Can(waiting))
			Ask(waiting, waitingAim);
	}

	private void Finish(bool isDone)
	{
		if (Current is not Run<TBody> run)
			return;
		Current = null;
		run.End(isDone);
		Ended?.Invoke(run, isDone);
	}
}
