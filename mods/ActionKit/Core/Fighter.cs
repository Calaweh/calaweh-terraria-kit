using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace ActionKit.Core;

/// <summary>A move that somebody has to choose from.</summary>
/// <param name="Weight">How often, compared with the others.</param>
/// <param name="When">Only then, for example when the target is near. Null for always.</param>
public sealed record Option<TBody>(Move<TBody> Move, float Weight = 1, Func<TBody, bool> When = null) where TBody : class
{
	public static implicit operator Option<TBody>(Move<TBody> move) => new(move);
}

/// <summary>Decides which move comes next. Write another one for another character.</summary>
public interface IChooser<TBody> where TBody : class
{
	/// <param name="options">Only those that can begin now. Never empty.</param>
	/// <param name="last">The move before, or null.</param>
	/// <param name="chance">From 0 to 1.</param>
	Move<TBody> Next(IReadOnlyList<Option<TBody>> options, Move<TBody> last, float chance);
}

/// <summary>By chance, but rarely the same twice.</summary>
/// <param name="again">What the weight of the last move is multiplied with.</param>
public sealed class ByChance<TBody>(float again = 0.25f) : IChooser<TBody> where TBody : class
{
	public Move<TBody> Next(IReadOnlyList<Option<TBody>> options, Move<TBody> last, float chance)
	{
		float all = 0;
		foreach (Option<TBody> option in options)
			all += WeightOf(option, last);
		float left = chance * all;
		foreach (Option<TBody> option in options)
		{
			left -= WeightOf(option, last);
			if (left < 0)
				return option.Move;
		}
		return options[^1].Move;
	}

	private float WeightOf(Option<TBody> option, Move<TBody> last) => option.Weight * (option.Move == last ? again : 1);
}

/// <summary>One after the other, always in the same order, so that players can learn it. What cannot begin is left out.</summary>
public sealed class InOrder<TBody>(params Move<TBody>[] order) : IChooser<TBody> where TBody : class
{
	public Move<TBody> Next(IReadOnlyList<Option<TBody>> options, Move<TBody> last, float chance)
	{
		int start = Array.IndexOf(order, last);
		for (int i = 1; i <= order.Length; i++)
		{
			Move<TBody> next = order[(start + i) % order.Length];
			if (options.Any(option => option.Move == next))
				return next;
		}
		return options[0].Move;
	}
}

/// <summary>A part of a fight with its own moves. It holds no state, so all bosses of one kind can share it.</summary>
public sealed class Stage<TBody>(params Option<TBody>[] options) where TBody : class
{
	public IReadOnlyList<Option<TBody>> Options => options;

	/// <summary>From when on, for example at half of the life. Not needed for the first stage.</summary>
	public Func<TBody, bool> Begins { get; init; } = _ => false;

	/// <summary>Done once at the beginning, for example a roar. It breaks off what was done before.</summary>
	public Move<TBody> Opening { get; init; }

	/// <summary>Updates between two moves.</summary>
	public int Pause { get; init; } = 45;

	public IChooser<TBody> Chooser { get; init; } = new ByChance<TBody>();
}

/// <summary>Leads a body through the stages of a fight, and lets it do one move after the other. Only where it is decided; the others only see the moves.</summary>
public sealed class Fighter<TBody>(Performer<TBody> performer, IReadOnlyList<Stage<TBody>> stages, Func<float> chance) where TBody : class
{
	private readonly List<Option<TBody>> possible = new();
	private Move<TBody> last;
	private int pause = stages[0].Pause;

	/// <summary>From 0. It never goes back.</summary>
	public int Number { get; private set; }

	public Stage<TBody> Stage => stages[Number];

	public event Action<int> StageBegan;

	/// <summary>Once per update, before the performer.</summary>
	/// <param name="aim">Where the target is. Null when there is none: then nothing new begins.</param>
	public void Update(Vector2? aim)
	{
		int next = Number;
		for (int i = Number + 1; i < stages.Count; i++)
		{
			if (stages[i].Begins(performer.Body))
				next = i; // A strong hit may leave out one.
		}
		if (next != Number)
		{
			(Number, last, pause) = (next, null, Stage.Pause);
			StageBegan?.Invoke(next);
			if (Stage.Opening is Move<TBody> opening)
			{
				performer.Stop();
				performer.Ask(opening, aim ?? default);
			}
			return;
		}
		if (performer.Current != null)
		{
			pause = Stage.Pause;
			return;
		}
		if (aim == null || --pause > 0)
			return;
		possible.Clear();
		foreach (Option<TBody> option in Stage.Options)
		{
			if (option.Weight > 0 && (option.When == null || option.When(performer.Body)) && performer.Can(option.Move))
				possible.Add(option);
		}
		if (possible.Count == 0)
			return; // Tries again in the next update.
		last = Stage.Chooser.Next(possible, last, chance());
		performer.Ask(last, aim.Value);
	}
}
