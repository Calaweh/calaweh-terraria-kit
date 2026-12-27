using System;
using System.Linq;

namespace ActionKit.Core;

/// <summary>Several moves that are one: a combo, or a dash that also strikes. The parts know nothing of each other.</summary>
public abstract class Combined<TBody> : Move<TBody> where TBody : class
{
	private sealed class Parts
	{
		public Run<TBody>[] Runs;
		public int[] Starts;
	}

	private readonly Move<TBody>[] moves;

	protected Combined(params Move<TBody>[] moves)
	{
		if (moves.Length == 0)
			throw new ArgumentException("A combined move needs at least one part.");
		this.moves = moves;
	}

	/// <summary>When each part begins, from the lengths of all of them.</summary>
	protected abstract int[] StartsOf(Timing[] parts);

	public override bool CanStart(TBody body) => moves[0].CanStart(body);

	public override Timing TimingFor(TBody body)
	{
		Timing[] parts = moves.Select(move => move.TimingFor(body)).ToArray();
		int[] starts = StartsOf(parts);
		int end = 0, windup = int.MaxValue, struck = 0;
		for (int i = 0; i < parts.Length; i++)
		{
			end = Math.Max(end, starts[i] + parts[i].Length);
			windup = Math.Min(windup, starts[i] + parts[i].Windup);
			struck = Math.Max(struck, starts[i] + parts[i].StartOf(Phase.Recover));
		}
		return new Timing(windup, struck - windup, end - struck);
	}

	public override void Update(Run<TBody> run)
	{
		Parts parts = run.Memory<Parts>();
		if (parts.Runs == null)
		{
			parts.Runs = new Run<TBody>[moves.Length];
			parts.Starts = StartsOf(moves.Select(move => move.TimingFor(run.Body)).ToArray());
		}
		for (int i = 0; i < moves.Length && !run.HasEnded; i++) // A part may break off everything.
		{
			int age = run.Age - parts.Starts[i];
			if (age < 0 || parts.Runs[i] == null && age >= moves[i].TimingFor(run.Body).Length)
				continue; // Not yet, or over before this computer heard of it.
			if (CutsTheOneBefore && i + 1 < moves.Length && run.Age >= parts.Starts[i + 1])
			{
				parts.Runs[i]?.End(true);
				continue;
			}
			Run<TBody> part = parts.Runs[i] ??= new Run<TBody>(run.Body, moves[i], run.Aim, run.Seed + i, age);
			if (!part.Step())
				part.End(true);
		}
	}

	/// <summary>Whether a part ends as soon as the next one begins.</summary>
	protected virtual bool CutsTheOneBefore => false;

	public override void End(Run<TBody> run, bool isDone)
	{
		foreach (Run<TBody> part in run.Memory<Parts>().Runs ?? Array.Empty<Run<TBody>>())
			part?.End(isDone);
	}
}

/// <summary>One after the other. The next one cuts off the end of the one before, as in a combo.</summary>
/// <param name="isSmooth">False to wait until each one has come to rest.</param>
public class Chain<TBody>(bool isSmooth, params Move<TBody>[] moves) : Combined<TBody>(moves) where TBody : class
{
	public Chain(params Move<TBody>[] moves) : this(true, moves) { }

	protected override int[] StartsOf(Timing[] parts)
	{
		var starts = new int[parts.Length];
		for (int i = 1; i < parts.Length; i++)
			starts[i] = starts[i - 1] + (isSmooth ? parts[i - 1].StartOf(Phase.Recover) : parts[i - 1].Length);
		return starts;
	}

	protected override bool CutsTheOneBefore => true;
}

/// <summary>All at the same time, for example a jump and a volley.</summary>
public class Together<TBody>(params Move<TBody>[] moves) : Combined<TBody>(moves) where TBody : class
{
	protected override int[] StartsOf(Timing[] parts) => new int[parts.Length];
}
