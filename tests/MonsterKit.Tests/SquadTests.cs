using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class SquadTests
{
	private static MonsterKey Key(int slot, int spawn = 1) => new(slot, spawn);

	private static MonsterState[] Alive(params MonsterKey[] keys) => keys.Select(k => new MonsterState(k, Vector2.Zero, Vector2.Zero)).ToArray();

	private static Squad Of(LeaderLost rule, params MonsterKey[] keys)
	{
		var squad = new Squad(rule);
		foreach (MonsterKey key in keys)
			squad.Join(key);
		squad.Update(Alive(keys));
		return squad;
	}

	[Test("F2")]
	public static void First_to_join_leads_and_the_rest_follow()
	{
		var squad = Of(LeaderLost.Promote, Key(5), Key(6), Key(7));
		Check.Equal(Key(5), squad.Leader, "leader");
		Check.Equal(Role.Free, squad.OrderFor(Key(5)).Role, "the leader's own order");
		Check.Equal((Role.Follow, 5), (squad.OrderFor(Key(6)).Role, squad.OrderFor(Key(6)).Target), "follower's order");
	}

	[Test("F2")]
	public static void Followers_get_different_places()
	{
		var keys = Enumerable.Range(0, 20).Select(i => Key(i)).ToArray();
		var squad = Of(LeaderLost.Promote, keys);
		var places = new HashSet<int>(keys.Skip(1).Select(k => squad.OrderFor(k).Place));
		Check.Equal(19, places.Count, "different places");
	}

	[Test("F2")]
	public static void Joining_twice_changes_nothing()
	{
		var squad = Of(LeaderLost.Promote, Key(1), Key(2), Key(3));
		Order before = squad.OrderFor(Key(3));
		squad.Join(Key(2));
		squad.Join(Key(1));
		squad.Join(Key(4));
		squad.Update(Alive(Key(1), Key(2), Key(3), Key(4)));
		Check.Equal(Key(1), squad.Leader, "leader");
		Check.Equal(before, squad.OrderFor(Key(3)), "order");

		var joinedOnce = Of(LeaderLost.Promote, Key(1), Key(2), Key(3), Key(4));
		Check.Equal(joinedOnce.OrderFor(Key(4)), squad.OrderFor(Key(4)), "a gap in the formation: order of the next member");
	}

	[Test("F2")]
	public static void Outsider_gets_no_order()
		=> Check.Equal(Role.Free, Of(LeaderLost.Promote, Key(1), Key(2)).OrderFor(Key(9)).Role, "order");

	[Test("F2")]
	public static void Next_member_takes_over_when_the_leader_dies()
	{
		var squad = Of(LeaderLost.Promote, Key(1), Key(2), Key(3));
		squad.Update(Alive(Key(3), Key(2)));
		Check.Equal(Key(2), squad.Leader, "leader");
		Check.Equal(2, squad.OrderFor(Key(3)).Target, "whom the follower follows");
	}

	[Test("F2")]
	public static void Disbands_when_the_leader_dies_if_told_to()
	{
		var squad = Of(LeaderLost.Disband, Key(1), Key(2), Key(3));
		squad.Update(Alive(Key(2), Key(3)));
		Check.Equal(null, squad.Leader, "leader");
		Check.Equal(Role.Free, squad.OrderFor(Key(2)).Role, "order");
	}

	[Test("F2")]
	public static void New_monster_in_the_dead_leaders_slot_is_not_the_leader()
	{
		var squad = Of(LeaderLost.Promote, Key(1, spawn: 1), Key(2));
		squad.Update(Alive(Key(1, spawn: 2), Key(2)));
		Check.Equal(Key(2), squad.Leader, "leader");
		Check.Equal(Role.Free, squad.OrderFor(Key(1, spawn: 2)).Role, "the new monster's order");
	}

	[Test("F2")]
	public static void Everyone_dead_is_not_an_error()
	{
		var squad = Of(LeaderLost.Promote, Key(1), Key(2));
		squad.Update(Alive());
		Check.Equal(null, squad.Leader, "leader");
	}

	[Test("N3")]
	public static void A_death_does_not_change_the_other_followers_orders()
	{
		var squad = Of(LeaderLost.Promote, Key(1), Key(2), Key(3), Key(4));
		Order before = squad.OrderFor(Key(4));
		squad.Update(Alive(Key(1), Key(3), Key(4)));
		Check.Equal(before, squad.OrderFor(Key(4)), "order");
	}
}
