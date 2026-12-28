using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace ActionKit.Core;

/// <summary>The parts of a move, in this order.</summary>
public enum Phase : byte { None, Windup, Strike, Recover }

/// <summary>How long the parts take, in updates (60 per second). A part of 0 is left out.</summary>
/// <param name="Windup">Prepares, and warns whoever is in the way.</param>
/// <param name="Strike">Does what it is for.</param>
/// <param name="Recover">Comes to rest. Usually the next move may begin here already.</param>
public sealed record Timing(int Windup, int Strike, int Recover)
{
	public int Length => Windup + Strike + Recover;

	public Phase PhaseAt(int age) => age < 0 || age >= Length ? Phase.None : age < Windup ? Phase.Windup : age < Windup + Strike ? Phase.Strike : Phase.Recover;

	public int StartOf(Phase phase) => phase switch { Phase.Windup => 0, Phase.Strike => Windup, Phase.Recover => Windup + Strike, _ => Length };
}

/// <summary>
/// Something that a body does for a moment: a dash, a combo, a slam. There is one object for everybody who does it, so it must not remember anything itself:
/// what belongs to one performance is in its <see cref="Run{TBody}"/>.
/// </summary>
/// <typeparam name="TBody">Who does it, such as a player or a monster.</typeparam>
public abstract class Move<TBody> where TBody : class
{
	/// <summary>Asked once, when it begins. It must be the same on all computers.</summary>
	public abstract Timing TimingFor(TBody body);

	/// <summary>Updates after its beginning in which this body cannot do it again.</summary>
	public virtual int Cooldown => 0;

	/// <summary>A higher one may break off a lower one at any time.</summary>
	public virtual int Priority => 0;

	/// <summary>Whether it makes sense now, for example only on the ground. Asked only where it is decided.</summary>
	public virtual bool CanStart(TBody body) => true;

	/// <summary>Whether another move of the same priority may already begin.</summary>
	public virtual bool MayBeCutBy(Move<TBody> next, Run<TBody> run) => run.Phase == Phase.Recover;

	public virtual void Begin(Run<TBody> run) { }

	/// <summary>At the first update of each part.</summary>
	public virtual void Enter(Run<TBody> run, Phase phase) { }

	/// <summary>Every update, on all computers.</summary>
	public virtual void Update(Run<TBody> run) { }

	/// <summary>Called once, also when it is broken off or the body dies. Only not when a monster simply vanishes.</summary>
	/// <param name="isDone">False when it was broken off.</param>
	public virtual void End(Run<TBody> run, bool isDone) { }
}

/// <summary>One performance of a move.</summary>
public sealed class Run<TBody> where TBody : class
{
	private object memory;

	/// <summary>It is over, or was broken off.</summary>
	public bool HasEnded { get; private set; }

	public TBody Body { get; }
	public Move<TBody> Move { get; }
	public Timing Timing { get; }

	/// <summary>Where it was aimed at when it began.</summary>
	public Vector2 Aim { get; }

	/// <summary>The same on all computers, so that everything by chance is the same too.</summary>
	public int Seed { get; }

	/// <summary>Updates since it began.</summary>
	public int Age { get; private set; }

	public Phase Phase { get; private set; }

	/// <summary>Updates since the present part began.</summary>
	public int PhaseAge => Age - Timing.StartOf(Phase);

	/// <summary>From 0 to 1 within the present part.</summary>
	public float Progress => Phase switch
	{
		Phase.Windup => (float)PhaseAge / Timing.Windup,
		Phase.Strike => (float)PhaseAge / Timing.Strike,
		Phase.Recover => (float)PhaseAge / Timing.Recover,
		_ => 0,
	};

	internal Run(TBody body, Move<TBody> move, Vector2 aim, int seed, int age = 0)
	{
		(Body, Move, Aim, Seed, Age, Timing) = (body, move, aim, seed, age, move.TimingFor(body));
		move.Begin(this);
	}

	/// <summary>What the move remembers during this performance. Made when it is asked for the first time.</summary>
	public T Memory<T>() where T : class, new() => memory as T ?? (T)(memory = new T());

	private HashSet<int> touched;

	/// <summary>True only once for each number: for hits that count only once.</summary>
	public bool FirstTouch(int number) => (touched ??= new()).Add(number);

	/// <summary>A number from 0 to 1 by chance, but for the same <paramref name="number"/> always the same, on all computers.</summary>
	public float Chance(int number)
	{
		uint mixed = unchecked((uint)Seed * 2654435761u + (uint)number * 2246822519u + 374761393u);
		mixed = unchecked((mixed ^ mixed >> 15) * 3266489917u);
		return (mixed ^ mixed >> 16) / (uint.MaxValue + 1f);
	}

	/// <returns>False at its end.</returns>
	internal bool Step()
	{
		Phase now = Timing.PhaseAt(Age);
		if (now == Phase.None || HasEnded)
			return false;
		if (now != Phase)
		{
			Phase = now;
			Move.Enter(this, now);
		}
		if (HasEnded) // Broken off by the move itself.
			return false;
		Move.Update(this);
		Age++;
		return !HasEnded && Age < Timing.Length;
	}

	internal void End(bool isDone)
	{
		if (HasEnded)
			return;
		HasEnded = true;
		Move.End(this, isDone);
	}
}
