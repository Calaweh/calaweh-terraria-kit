using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit.Core;

namespace MonsterKit.Tests;

/// <summary>The rules of ClassKit that need no game.</summary>
public static class ClassTests
{
	private static readonly Dictionary<string, int> Costs = new() { ["A"] = 1, ["B"] = 2, ["C"] = 3, ["D"] = 1 };

	private static int? Cost(string name) => Costs.TryGetValue(name, out int cost) ? cost : null;

	private static string Text(IEnumerable<string> names) => string.Join(" ", names);

	[Test("K3")]
	public static void Choices_cost_points()
	{
		var choices = new Choices();
		Check.True(choices.Add("B", 4, Cost) && choices.Add("A", 4, Cost), "both fit");
		Check.True(!choices.Add("C", 4, Cost), "C does not fit");
		Check.True(!choices.Add("A", 9, Cost), "nothing twice");
		Check.True(!choices.Add("Unknown", 9, Cost), "nothing unknown");
		Check.Equal("B A", Text(choices.Names), "chosen");
	}

	[Test("K7")]
	public static void Choices_without_room_or_mod_are_kept()
	{
		var choices = new Choices();
		choices.Replace(new[] { "Gone", "B", "C", "A", "B" });
		Check.Equal("B A", Text(choices.InEffect(4, Cost)), "in effect with 4 points");
		Check.Equal("B C A", Text(choices.InEffect(6, Cost)), "in effect with 6 points");
		Check.Equal("Gone B C A", Text(choices.Names), "kept");
	}

	[Test("K2")]
	public static void Order_can_change()
	{
		var choices = new Choices();
		choices.Replace(new[] { "A", "D" });
		Check.True(choices.MoveToFront("D") && !choices.MoveToFront("B"), "only what is chosen");
		Check.Equal("D A", Text(choices.Names), "order");
	}

	[Test("K2")]
	public static void Levels_stop_at_the_highest()
	{
		int Needed(int level) => 100 * level;
		Check.Equal("1 1 2 2 3 5 5", string.Join(" ", new[] { 0, 99, 100, 299, 300, 1000, int.MaxValue }.Select(e => Levels.At(e, 5, Needed))), "levels");
	}

	[Test("K4")]
	public static void Gauge_fills_releases_and_ends()
	{
		var gauge = new Gauge();
		gauge.Add(-1);
		gauge.Add(0.7f);
		Check.True(!gauge.TryRelease(10), "not full");
		gauge.Add(0.7f);
		Check.True(gauge.Fill == 1 && gauge.TryRelease(10), "full");
		gauge.Add(1);
		Check.True(gauge.Fill == 0 && !gauge.TryRelease(10), "does not fill while released");
		for (int i = 0; i < 9; i++)
			gauge.Tick();
		Check.True(gauge.Released, "still released");
		gauge.Tick();
		Check.True(!gauge.Released, "over");
	}

	[Test("K5")]
	public static void Bonds_have_a_direction_and_do_not_add_up()
	{
		var table = new BondTable(3, 2, (bond, giver, receiver) => bond == 0 ? giver == 0 && receiver == 1 : giver != receiver);
		Check.Equal("0,1 / 1 / ", string.Join(",", table.Between(0, 1).ToArray()) + " / " + string.Join(",", table.Between(1, 0).ToArray()) + " / " + string.Join(",", table.Between(2, 2).ToArray()), "bonds");

		var collector = new BondCollector(4);
		foreach ((int bond, float strength) in new[] { (3, 0.5f), (1, 1f), (1, 1f), (1, 0.5f), (2, 0.5f), (0, 0.25f) })
			collector.Offer(bond, strength);
		var result = new List<(int, float)>();
		collector.TakeStrongest(3, result);
		Check.Equal("1:1 2:0.5 3:0.5", string.Join(" ", result.Select(r => FormattableString.Invariant($"{r.Item1}:{r.Item2}"))), "strongest three");
		collector.Clear();
		collector.TakeStrongest(3, result);
		Check.Equal("", string.Join(" ", result), "after clearing");
	}
}
