using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PathKit.Core;

/// <summary>Nearest: the goal cannot be reached, and the way leads to the place closest to it. None: one of the two is in the air or in a wall.</summary>
public enum Answer { Waiting, Found, Nearest, None }

/// <summary>A question for the way. Ask again with the same one; it keeps its list.</summary>
public sealed class Question
{
	internal Spot From, To;
	internal Body Body;
	internal int Tolerance, Since;
	internal float Urgency;
	internal bool IsWaiting;

	public Answer Answer { get; internal set; } = Answer.None;

	/// <summary>The next steps. The way may go on after them: ask again at the end.</summary>
	public List<Step> Way { get; } = new();

	/// <summary>The length of the whole way when it was asked, in tiles.</summary>
	public int Length { get; internal set; }
}

/// <summary>
/// Answers everybody who wants to know the way, one after the other, and only for a fixed time in every update.
/// Those with the same goal share one <see cref="Field"/>.
/// </summary>
public sealed class Planner(Terrain terrain)
{
	/// <summary>Steps that somebody gets at once.</summary>
	public const int Ahead = 40;

	private const int Slice = 16; // Places between two looks at the clock. Those of diggers take several microseconds each.
	private const int Largest = 40_000; // Places in one field.
	private const int NearestLimit = 3000; // Places to look at for somebody who cannot reach the goal.
	private const int ForgetAfter = 600, CheckEvery = 30; // Updates.
	private const float Aging = 2; // Urgency per update of waiting, so that everybody has a turn.

	private readonly Dictionary<(Body, Spot), Field> fields = new();
	private readonly List<Question> waiting = new();
	private readonly List<(Body, Spot)> old = new();
	private readonly PriorityQueue<Spot, int> open = new();
	private readonly Dictionary<Spot, (Step Before, int Price)> known = new();
	private readonly List<(Step Step, int Price)> found = new();
	private int now;

	// The search of FindNearest that is going on.
	private Question searching;
	private Spot searchingFrom, searchingTo, best;
	private int nearest, looked;

	public int Fields => fields.Count;
	public int Waiting => waiting.Count;

	/// <summary>How many fields had to be begun since the start. Many of them mean that ways are forgotten too early.</summary>
	public int Begun { get; private set; }

	/// <summary>Of the last update, in milliseconds.</summary>
	public double Time { get; private set; }

	/// <summary>Asks for the way. When it is known already, the answer is there at once.</summary>
	/// <param name="from">Where somebody is. It may be in the air.</param>
	/// <param name="to">Where they want to be, or something above it.</param>
	/// <param name="tolerance">In tiles: a way that others use and that ends so close to the goal is good enough.</param>
	/// <param name="urgency">The lowest is answered first, for example the distance to the nearest player in tiles.</param>
	public void Ask(Question question, Body body, Spot from, Spot to, int tolerance = 0, float urgency = 0)
	{
		var steps = new Steps(terrain, body);
		question.Way.Clear();
		if (steps.Below(from, 12) is not Spot start || steps.Below(to, 20) is not Spot goal)
		{
			question.Answer = Answer.None;
			return;
		}
		(question.Body, question.From, question.To, question.Tolerance, question.Urgency) = (body, start, goal, tolerance, urgency);
		if (FieldFor(question) is Field field && TryAnswer(question, field))
			return;
		question.Answer = Answer.Waiting;
		if (question.IsWaiting)
			return;
		(question.IsWaiting, question.Since) = (true, now);
		waiting.Add(question);
	}

	/// <summary>Nobody needs this answer any more.</summary>
	public void Forget(Question question)
	{
		question.Way.Clear();
		question.Answer = Answer.None;
		if (question.IsWaiting)
			waiting.Remove(question);
		question.IsWaiting = false;
	}

	private Field FieldFor(Question question)
	{
		if (fields.TryGetValue((question.Body, question.To), out Field exact))
			return exact;
		if (question.Tolerance == 0)
			return null;
		foreach (Field field in fields.Values)
		{
			if (field.Body == question.Body && Math.Abs(field.Goal.X - question.To.X) <= question.Tolerance && Math.Abs(field.Goal.Y - question.To.Y) <= question.Tolerance)
				return field;
		}
		return null;
	}

	private bool TryAnswer(Question question, Field field)
	{
		field.LastUse = now;
		if (field.PriceFrom(question.From) is not int price)
			return false;
		field.Read(question.From, Ahead, question.Way);
		(question.Answer, question.Length) = (Answer.Found, price / 2);
		return true;
	}

	/// <summary>Once per update.</summary>
	/// <param name="milliseconds">It stops soon after this time. A little is always done.</param>
	public void Update(double milliseconds)
	{
		now++;
		long start = Stopwatch.GetTimestamp();
		terrain.Refresh(2, ForgetAfter);
		if (now % CheckEvery == 0)
			Tidy();
		if (waiting.Count > 1)
			waiting.Sort((a, b) => (a.Urgency + a.Since * Aging).CompareTo(b.Urgency + b.Since * Aging));
		do
		{
			if (waiting.Count == 0)
				break;
			Question question = searching is { IsWaiting: true } ? searching : waiting[0];
			if (Work(question))
			{
				question.IsWaiting = false;
				waiting.Remove(question);
			}
		}
		while (Stopwatch.GetElapsedTime(start).TotalMilliseconds < milliseconds);
		Time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
	}

	/// <returns>True when the question is answered.</returns>
	private bool Work(Question question)
	{
		Field field = FieldFor(question);
		if (field == null)
			(fields[(question.Body, question.To)], Begun) = (field = new Field(terrain, question.Body, question.To), Begun + 1);
		if (TryAnswer(question, field))
			return true;
		if (!field.IsComplete && field.Count < Largest)
		{
			field.Grow(Slice);
			return TryAnswer(question, field);
		}
		return FindNearest(question);
	}

	/// <summary>Finds some ways on a small map, so that the first one in the game is not slow.</summary>
	public static void WarmUp()
	{
		const int size = 96, floor = 60, ledge = 48;
		var planner = new Planner(new Terrain(size, size, (x, y) => y >= floor || y == ledge && x is > 20 and < 40 && x != 30 ? Cell.Wall : x == 30 && y is >= ledge and < floor ? Cell.Rope : Cell.Air));
		var question = new Question();
		foreach (Spot goal in new Spot[] { new(35, ledge), new(80, floor), new(60, floor - 15) })
		{
			planner.Ask(question, Body.Player, new Spot(15, floor), goal);
			for (int i = 0; i < 40; i++)
				planner.Update(1);
		}
	}

	/// <summary>The goal cannot be reached: looks for the way to the place that is closest to it, a part at a time.</summary>
	/// <returns>True when it is found.</returns>
	private bool FindNearest(Question question)
	{
		var steps = new Steps(terrain, question.Body);
		if (searching != question || searchingFrom != question.From || searchingTo != question.To)
		{
			(searching, searchingFrom, searchingTo, best, nearest, looked) = (question, question.From, question.To, question.From, int.MaxValue, 0);
			open.Clear();
			known.Clear();
			known[question.From] = (new Step(question.From, How.Walk), 0);
			open.Enqueue(question.From, 0);
		}
		for (int i = 0; i < Slice && looked < NearestLimit && open.TryDequeue(out Spot spot, out _); i++, looked++)
		{
			int far = Distance(spot, question.To);
			if (far < nearest && steps.CanBe(spot))
				(best, nearest) = (spot, far);
			(Step before, int price) = known[spot];
			steps.From(spot, before.How, found);
			foreach ((Step step, int more) in found)
			{
				if (known.TryGetValue(step.Spot, out var other) && other.Price <= price + more)
					continue;
				known[step.Spot] = (new Step(spot, step.How), price + more);
				open.Enqueue(step.Spot, price + more + Distance(step.Spot, question.To));
			}
		}
		if (looked < NearestLimit && open.Count > 0)
			return false;
		searching = null;
		question.Way.Clear();
		for (Spot spot = best; spot != question.From; spot = known[spot].Before.Spot)
			question.Way.Add(new Step(spot, known[spot].Before.How));
		question.Way.Reverse();
		(question.Answer, question.Length) = (Answer.Nearest, question.Way.Count);
		return true;
	}

	private static int Distance(Spot a, Spot b) => 2 * Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

	/// <summary>Forgets ways that nobody uses, and those on ground that has changed. Whoever walks there asks again soon.</summary>
	private void Tidy()
	{
		old.Clear();
		foreach ((var key, Field field) in fields)
		{
			if (now - field.LastUse > ForgetAfter || !field.IsUpToDate())
				old.Add(key);
		}
		foreach (var key in old)
			fields.Remove(key);
	}
}
