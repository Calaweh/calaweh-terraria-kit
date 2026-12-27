using System.Linq;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class ManeuverTests
{
	private static readonly Timing Times = new(GatherLimit: 100, Windup: 10, Strike: 5, Rest: 20, GiveUp: 300);

	private static MonsterKey Key(int slot) => new(slot, 1);

	private static void Run(Maneuver maneuver, int updates, params bool[] ready)
	{
		for (int i = 0; i < updates; i++)
			maneuver.Update(ready.Select((r, slot) => (Key(slot), r)).ToArray());
	}

	[Test("F13")]
	public static void Nobody_attacks_before_everyone_is_ready()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 99, true, true, false, true, true);
		Check.Equal(Role.Gather, maneuver.RoleOf(Key(0)), "order while one is missing");
		Run(maneuver, 1, true, true, true, true, true);
		Check.True(Enumerable.Range(0, 5).All(i => maneuver.RoleOf(Key(i)) == Role.Windup), "not all wind up together");
	}

	[Test("F13")]
	public static void Everyone_strikes_in_the_same_update_after_the_warning()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 1, true, true);
		Run(maneuver, 9, true, true);
		Check.Equal(Role.Windup, maneuver.Phase, "one update before the end of the warning");
		Run(maneuver, 1, false, false); // Being pushed away during the warning changes nothing.
		Check.Equal((Role.Strike, Role.Strike), (maneuver.RoleOf(Key(0)), maneuver.RoleOf(Key(1))), "orders");
	}

	[Test("F13")]
	public static void Goes_on_without_one_who_is_stuck()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 100, true, false, true);
		Check.Equal((Role.Windup, Role.Gather, Role.Windup), (maneuver.RoleOf(Key(0)), maneuver.RoleOf(Key(1)), maneuver.RoleOf(Key(2))), "orders after the limit");
	}

	[Test("F16")]
	public static void Who_comes_late_joins_with_a_whole_warning()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 100, true, false); // The first one begins now.
		Run(maneuver, 6, true, false);
		Run(maneuver, 1, true, true);
		Check.Equal((Role.Windup, Role.Windup), (maneuver.RoleOf(Key(0)), maneuver.RoleOf(Key(1))), "orders when the second arrives");
		Run(maneuver, 9, true, true);
		Check.Equal((Role.Rest, Role.Windup), (maneuver.RoleOf(Key(0)), maneuver.RoleOf(Key(1))), "the first has struck, the second still warns");
		Run(maneuver, 1, true, true);
		Check.Equal(Role.Strike, maneuver.RoleOf(Key(1)), "after its own whole warning");
		Run(maneuver, 5, true, true);
		Check.Equal(Role.Rest, maneuver.Phase, "after everyone has struck");
	}

	[Test("F16")]
	public static void Who_comes_after_the_strike_waits_for_the_next_round()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 100, true, false);
		Run(maneuver, 15, true, false);
		Run(maneuver, 1, true, true);
		Check.Equal(Role.Rest, maneuver.RoleOf(Key(1)), "order");
	}

	[Test("F16")]
	public static void Strikes_soon_when_the_player_keeps_moving()
	{
		// Each is in place only now and then, and never all at once.
		var maneuver = new Maneuver(new Timing());
		int update = 0;
		while (maneuver.Phase != Role.Strike && update < 1000)
		{
			update++;
			Run(maneuver, 1, Enumerable.Range(0, 5).Select(i => update / 10 % 5 == i).ToArray());
		}
		Check.True(update <= 200, $"the first strike comes after {update} updates");
	}

	[Test("F13")]
	public static void A_death_does_not_hold_up_the_others()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 50, true, false);
		Run(maneuver, 1, true);
		Check.Equal(Role.Windup, maneuver.RoleOf(Key(0)), "order after the missing member died");
	}

	[Test("F13")]
	public static void Never_starts_when_nobody_is_ready()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 500, false, false);
		Check.Equal(Role.Gather, maneuver.Phase, "phase");
	}

	[Test("F13")]
	public static void Usual_timing_warns_the_player()
	{
		var usual = new Timing();
		Check.True(usual.Windup >= 30 && usual.Strike > 0 && usual.Rest >= 60 && usual.GatherLimit > 60, $"too little time to react: {usual}");
	}

	[Test("F13")]
	public static void Repeats_after_a_rest()
	{
		var maneuver = new Maneuver(Times);
		Run(maneuver, 1 + 10 + 5, true);
		Check.Equal(Role.Rest, maneuver.Phase, "after the strike");
		Run(maneuver, 20, true);
		Check.Equal(Role.Gather, maneuver.Phase, "after the rest");
	}
}
