using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

/// <summary>
/// Goes through every order of events for small groups: deaths, monsters that appear in the slot of a dead one, players who leave
/// and return, monsters that move to another player or cannot reach their place,
/// and teams that form and break up. In every state the rules below must hold.
/// Times are short here, because only their order matters.
/// </summary>
public static class CommandModelTests
{
	private const int Interval = 3, Attackers = 1;
	private static readonly Timing Short = new(GatherLimit: 3, Windup: 2, Strike: 2, Rest: 1, GiveUp: 4);
	private static readonly GroupRules Quick = new(Interval: 2, Hold: 2);

	private sealed class World
	{
		public Commander Commander = new(Attackers, Interval);
		public Groups Groups;
		public Member[] Members;
		public int[] Spawn;
		public bool[] Alive, AtOther, Blocked;
		public bool[] Online = { true, true };
		public bool[] Hidden = { false, false }; // Nobody can reach a place near this player.
		public Order[] Orders;
		public int Respawns;
		public int[] Warned, Unfilled = new int[2];
		public bool LeaderDied, Disbands, Moves, Blocks, Hides, SecondPlayer, Stays;

		public World(int monsters, bool secondPlayer = true)
		{
			SecondPlayer = secondPlayer;
			Online[1] = secondPlayer;
			Members = Enumerable.Range(0, monsters).Select(_ => new Member()).ToArray();
			Spawn = Enumerable.Repeat(1, monsters).ToArray();
			Alive = Enumerable.Repeat(true, monsters).ToArray();
			AtOther = new bool[monsters];
			Blocked = new bool[monsters];
			Orders = new Order[monsters];
			Warned = new int[monsters];
		}

		public MonsterKey Key(int i) => new(i, Spawn[i]);

		public World Squad(LeaderLost lost, Timing tactic, params int[] monsters)
		{
			var squad = new Squad(lost);
			JointAttack attack = tactic == null ? null : new JointAttack(tactic);
			Disbands = lost == LeaderLost.Disband;
			foreach (int i in monsters)
			{
				squad.Join(Key(i));
				Members[i].Squad = squad;
				Members[i].JointAttack = attack;
				Members[i].Station = attack == null ? -1 : i;
			}
			Commander.Add(squad);
			return this;
		}

		/// <summary>Monsters of these kinds that act alone until they meet.</summary>
		public World Strangers(Band band, params int[] kinds)
		{
			Groups = new Groups(Commander, Quick);
			for (int i = 0; i < band.Stations.Length; i++)
				band.Stations[i] = i;
			for (int i = 0; i < kinds.Length; i++)
			{
				Members[i].Band = band;
				Members[i].Kind = kinds[i];
				Welcome(Members[i]);
			}
			return this;
		}

		private static void Welcome(Member member)
		{
			member.OwnAttack = new JointAttack(Short);
			member.OwnStation = 100;
			member.ActAlone(Strategy.Own);
		}

		public World Pool(params int[] monsters)
		{
			foreach (int i in monsters)
				Members[i].InPool = true;
			return this;
		}

		public IEnumerable<(string, Func<World, IEnumerable<string>>)> Events()
		{
			yield return ("wait", w => w.Step());
			for (int n = 0; n < Alive.Length; n++)
			{
				int i = n;
				if (Alive[i])
				{
					yield return ($"monster {i} dies", w => { w.Bury(i); return w.Step(); });
					if (Moves)
						yield return ($"monster {i} moves", w => { w.AtOther[i] ^= true; return w.Step(); });
					if (Blocks)
						yield return ($"monster {i} is {(Blocked[i] ? "free" : "stuck")}", w => { w.Blocked[i] ^= true; return w.Step(); });
				}
				else if (Respawns > 0)
					yield return ($"new monster in slot {i}", w =>
					{
						w.Respawns--;
						w.Alive[i] = true;
						w.Spawn[i]++;
						w.Members[i] = new Member { InPool = w.Members[i].InPool, Band = w.Members[i].Band, Kind = w.Members[i].Kind };
						if (w.Groups != null)
							Welcome(w.Members[i]);
						w.Orders[i] = default;
						w.Warned[i] = 0;
						return w.Step();
					});
			}
			for (int n = 0; n < (Stays ? 0 : SecondPlayer ? 2 : 1); n++)
			{
				int p = n;
				yield return ($"player {p} {(Online[p] ? "leaves" : "returns")}", w => { w.Online[p] ^= true; return w.Step(); });
				if (Hides)
					yield return ($"player {p} {(Hidden[p] ? "can be reached" : "cannot be reached")}", w => { w.Hidden[p] ^= true; return w.Step(); });
			}
		}

		private void Bury(int i)
		{
			LeaderDied |= Members[i].Squad?.Leader == Key(i);
			// What the dead leave behind would only make equal states look different.
			Alive[i] = AtOther[i] = Blocked[i] = Members[i].Ready = false;
			Orders[i] = default;
			Warned[i] = 0;
		}

		public List<string> Step()
		{
			int[] living = Enumerable.Range(0, Alive.Length).Where(i => Alive[i]).ToArray();
			MonsterState[] monsters = living.Select(i => new MonsterState(Key(i), new Vector2((AtOther[i] ? 1000 : 0) + i, 50), Vector2.Zero)).ToArray();
			PlayerState[] players = Enumerable.Range(0, 2).Where(p => Online[p]).Select(p => new PlayerState(p, new Vector2(p * 1000, 0))).ToArray();
			var given = new Order[monsters.Length];
			Member[] members = living.Select(i => Members[i]).ToArray();
			Groups?.Update(monsters, members, players);
			Commander.Update(monsters, members, players, given);

			var broken = new List<string>();
			for (int n = 0; n < living.Length; n++)
			{
				int i = living[n];
				Order order = given[n], before = Orders[i];
				Member me = Members[i];
				if (order != before) // As CoordinatedNPC does it.
				{
					if (order.Role is not (Role.Windup or Role.Strike))
						me.Ready = false;
					if (order.Role == Role.Strike)
					{
						if (Warned[i] < Short.Windup)
							broken.Add("a strike comes after the whole warning for the same player");
					}
				}
				Warned[i] = order.Role != Role.Windup ? 0 : before.Target == order.Target && before.Role == Role.Windup ? Warned[i] + 1 : 1;
				if (order.Role == Role.Gather)
					me.Ready = !Blocked[i] && !Hidden[order.Target];

				if (order.Role is not (Role.Free or Role.Follow) && !Online[order.Target])
					broken.Add("nobody is told to go for an absent player");
				if (order.Role == Role.Follow && !(Alive[order.Target] && me.Squad?.Leader == Key(order.Target)))
					broken.Add("followers follow their living leader");
				if (Disbands && LeaderDied && order.Role is Role.Follow or Role.Gather or Role.Windup or Role.Strike or Role.Rest && LeaderDied && Disbands)
					broken.Add("a squad that broke up does nothing together");
				if (Groups == null && order.Role is Role.Follow && Spawn[i] > 1)
					broken.Add("a new monster is not mistaken for a dead one");
				Orders[i] = order;
			}
			if (living.Any(i => Warned[i] > Short.Windup))
				broken.Add("all who begin the warning together strike in the same update");
			foreach (int i in living.Where(i => Members[i].Group != null))
			{
				Member me = Members[i];
				if (me.Strategy != Strategy.Team || me.Squad != me.Group.Squad || !me.Squad.Has(Key(i)) || me.Band.Kinds[me.Station] != me.Kind)
					broken.Add("a member of a team has a seat for its kind");
				if (living.Any(other => other != i && Members[other].Group == me.Group && Members[other].Station == me.Station))
					broken.Add("the members of a team have different seats");
			}
			if (Orders.Where((o, i) => Alive[i] && o.Role == Role.Follow).GroupBy(o => o.Place).Any(g => g.Count() > 1))
				broken.Add("followers have different places");

			for (int p = 0; p < 2; p++)
			{
				int hunting = 0, waiting = 0;
				foreach (int i in living.Where(i => Members[i].InPool || Members[i].Strategy == Strategy.Directed))
				{
					bool near = Online[AtOther[i] ? 1 : 0] ? (AtOther[i] ? 1 : 0) == p : Online[p];
					bool turn = Members[i].Strategy == Strategy.Directed && Orders[i].Role is Role.Gather or Role.Windup or Role.Strike && Members[i].Strategy == Strategy.Directed;
					bool hunts = (Orders[i].Role == Role.Attack || turn) && Orders[i].Target == p || Orders[i].Role == Role.Free && Online[p] && near;
					hunting += hunts ? 1 : 0;
					waiting += !hunts && near && Orders[i].Role is Role.Surround or Role.Follow && near && !hunts ? 1 : 0;
				}
				if (hunting > Attackers)
					broken.Add("the pool sends no more than its limit at one player");
				Unfilled[p] = Online[p] && hunting < Attackers && waiting > 0 ? Unfilled[p] + 1 : 0;
				if (Unfilled[p] > Interval)
				{
					Unfilled[p] = Interval; // Keeps the number of states finite.
					broken.Add("a free place among the attackers is filled in time");
				}
			}
			return broken;
		}

		/// <summary>From here on nothing happens any more. Does somebody strike if anyone can?</summary>
		public string LookAhead()
		{
			bool able = Enumerable.Range(0, Alive.Length).Any(i => Alive[i] && !Blocked[i] && Members[i].Station >= 0 && Members[i].Squad?.Has(Key(i)) != false)
				&& Enumerable.Range(0, 2).Any(p => Online[p] && !Hidden[p]);
			var struck = new bool[Alive.Length];
			for (int n = 0; n < (Groups != null ? 60 : able ? 40 : 0); n++)
			{
				Step();
				for (int i = 0; i < struck.Length; i++)
					struck[i] |= Alive[i] && Orders[i].Role == Role.Strike && !Hidden[Orders[i].Target];
				if (Groups == null && struck.Contains(true))
					return null;
			}
			if (Groups != null)
				return Settled(struck);
			return able ? "as long as one monster can reach one player, there will be a strike" : null;
		}

		private string Settled(bool[] struck)
		{
			int[] living = Enumerable.Range(0, Alive.Length).Where(i => Alive[i]).ToArray();
			foreach (int i in living)
			{
				Member me = Members[i];
				if (Online.Contains(true) && !Blocked[i] && !struck[i])
					return "everyone who can reach a player gets to strike";
				if (me.Group is { Size: 1 })
					return "nobody stays in a team without others";
				int[] near = living.Where(other => other != i && AtOther[other] == AtOther[i]).ToArray();
				if (me.Strategy == Strategy.Own && near.Any(other => Members[other].Strategy == Strategy.Own && Members[other].Kind != me.Kind))
					return "those who fit together find each other";
				if (me.Strategy == Strategy.Own && near.Any(other => Members[other].Group?.FreeSeat(me.Kind) >= 0))
					return "an empty seat is taken";
			}
			return null;
		}
	}

	private static void Holds(string name, World start)
	{
		Explorer.Result result = Explorer.Explore(start, w => w.Events(), w => w.LookAhead());
		Console.WriteLine($"    {name}: {result.States} states, {result.Steps} steps{(result.Complete ? "" : ", NOT ALL")}");
		foreach ((string rule, string way) in result.Broken)
			Console.WriteLine($"      broken: {rule}\n        {way}");
		Check.True(result.Broken.Count == 0, $"{name}: {result.Broken.Count} rules broken");
		Check.True(result.Complete, name + ": too many states");
	}

	[Test("F14")]
	public static void Pool_keeps_its_rules_in_every_state() => Holds("pool of 3, two players", new World(3) { Respawns = 1, Moves = true }.Pool(0, 1, 2));

	[Test("F14")]
	public static void Squad_keeps_its_rules_in_every_state()
	{
		Holds("squad, next one leads", new World(4, secondPlayer: false) { Respawns = 2 }.Squad(LeaderLost.Promote, null, 0, 1, 2, 3));
		Holds("squad that breaks up", new World(4, secondPlayer: false) { Respawns = 2 }.Squad(LeaderLost.Disband, null, 0, 1, 2, 3));
	}

	[Test("F14")]
	public static void Pack_in_the_pool_keeps_its_rules_in_every_state() => Holds("pack in the pool", new World(3) { Respawns = 1 }.Squad(LeaderLost.Promote, null, 0, 1, 2).Pool(0, 1, 2));

	[Test("F14")]
	public static void Joint_attack_keeps_its_rules_in_every_state()
	{
		Holds("joint attack", new World(2) { Blocks = true, Hides = true }.Squad(LeaderLost.Promote, Short, 0, 1));
		Holds("joint attack of a squad that breaks up", new World(3, secondPlayer: false) { Blocks = true }.Squad(LeaderLost.Disband, Short, 0, 1, 2));
	}

	[Test("F15")]
	public static void Teams_that_form_by_themselves_keep_the_rules_in_every_state()
	{
		Holds("strangers", new World(3, secondPlayer: false) { Moves = true, Stays = true }.Strangers(new Band(new[] { 0, 0, 1 }, Short, Short), 0, 0, 1));
		Holds("strangers whose players leave", new World(2, secondPlayer: false) { Moves = true }.Strangers(new Band(new[] { 0, 1 }, Short, Short), 0, 1));
		Holds("strangers who are held up", new World(2, secondPlayer: false) { Blocks = true, Respawns = 1, Stays = true }.Strangers(new Band(new[] { 0, 1 }, Short, Short), 0, 1));
	}

	[Test("F15")]
	public static void Taking_turns_keeps_the_rules_in_every_state()
		=> Holds("crowd", new World(3, secondPlayer: false) { Respawns = 1, Stays = true }.Strangers(new Band(new[] { 0, 0, 1 }, Short, Short, crowd: 2), 0, 0, 1));

	[Test("F14")]
	public static void Joint_attack_and_pool_do_not_disturb_each_other() => Holds("joint attack in the pool", new World(3) { Moves = true }.Squad(LeaderLost.Promote, Short, 0).Pool(0, 1, 2));
}
