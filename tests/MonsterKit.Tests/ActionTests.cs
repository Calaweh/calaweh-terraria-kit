using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Timing = ActionKit.Core.Timing;

namespace MonsterKit.Tests;

/// <summary>The parts of ActionKit that need no game.</summary>
public static class ActionTests
{
	private sealed class Dummy
	{
		public readonly List<string> Diary = new();
		public float Life = 1;
		public bool IsNear;
	}

	private sealed class Act(string name, int windup = 3, int strike = 2, int recover = 4, int cooldown = 0, int priority = 0) : Move<Dummy>
	{
		public override Timing TimingFor(Dummy body) => new(windup, strike, recover);
		public override int Cooldown => cooldown;
		public override int Priority => priority;
		public Action<Run<Dummy>> Does;
		public override void Begin(Run<Dummy> run) => run.Body.Diary.Add($"{name}+");
		public override void Enter(Run<Dummy> run, Phase phase) => run.Body.Diary.Add($"{name}:{phase}");
		public override void Update(Run<Dummy> run) => Does?.Invoke(run);
		public override void End(Run<Dummy> run, bool isDone) => run.Body.Diary.Add(name + (isDone ? "." : "!"));
	}

	private static string Told(Dummy who) => string.Join(" ", who.Diary);

	private static void Go(Performer<Dummy> performer, int updates)
	{
		for (int i = 0; i < updates; i++)
			performer.Update();
	}

	[Test("Z1")]
	public static void A_move_goes_through_its_parts()
	{
		var who = new Dummy();
		var performer = new Performer<Dummy>(who);
		var phases = new List<(Phase, int, float)>();
		var act = new Act("a") { Does = run => phases.Add((run.Phase, run.PhaseAge, run.Progress)) };
		Check.True(performer.Ask(act), "it does not begin");
		Go(performer, 8);
		Check.True(performer.Current != null, "it ends too early");
		Go(performer, 5);
		Check.Equal("a+ a:Windup a:Strike a:Recover a.", Told(who), "order");
		Check.True(performer.Current == null && phases.Count == 9, $"{phases.Count} updates instead of 9");
		Check.Equal((Phase.Strike, 1, 0.5f), phases[4], "the second update of the strike");
		who.Diary.Clear();
		performer.Ask(new Act("b", windup: 0, recover: 0));
		Go(performer, 5);
		Check.Equal("b+ b:Strike b.", Told(who), "parts of length 0");
	}

	[Test("Z1")]
	public static void The_end_is_always_told_once()
	{
		var random = new Random(3);
		for (int round = 0; round < 300; round++)
		{
			var who = new Dummy();
			var performer = new Performer<Dummy>(who);
			Move<Dummy>[] acts = Enumerable.Range(0, 4).Select(i => (Move<Dummy>)new Act("abcd"[i].ToString(), random.Next(4), random.Next(4), random.Next(1, 4), random.Next(12), random.Next(2)) { Does = run => { if (random.Next(20) == 0) performer.Stop(); } }).ToArray();
			acts = acts.Append(new Chain<Dummy>(acts[0], acts[1], acts[2])).Append(new Together<Dummy>(acts[1], acts[3])).ToArray();
			for (int i = 0; i < 200; i++)
			{
				if (random.Next(3) == 0)
					performer.Ask(acts[random.Next(acts.Length)]);
				if (random.Next(30) == 0)
					performer.Stop();
				performer.Update();
			}
			performer.Stop();
			foreach (char name in "abcd")
			{
				int begins = who.Diary.Count(line => line == name + "+"), ends = who.Diary.Count(line => line == name + "." || line == name + "!");
				Check.True(begins == ends, $"round {round}: {name} begins {begins} times and ends {ends} times");
			}
		}
	}

	[Test("Z2")]
	public static void The_next_move_waits_for_its_turn()
	{
		var who = new Dummy();
		var performer = new Performer<Dummy>(who);
		Move<Dummy> a = new Act("a"), b = new Act("b");
		performer.Ask(a);
		performer.Update();
		Check.True(!performer.Ask(b), "it breaks off the windup");
		Go(performer, 12);
		Check.Equal("a+ a:Windup a:Strike a:Recover a! b+ b:Windup b:Strike b:Recover", Told(who).Replace(" b.", ""), "b waits for the recovery of a");
		performer.Stop();

		who.Diary.Clear();
		performer.Ask(new Act("long", strike: 60));
		performer.Ask(b);
		Go(performer, 63);
		Check.True(!Told(who).Contains("b+"), "a key from a second ago still counts");
		performer.Stop();

		who.Diary.Clear();
		performer.Ask(a);
		Go(performer, 2);
		Check.True(performer.Ask(new Act("dodge", priority: 1)), "a stronger move has to wait");
		Check.True(!performer.Ask(a), "a weaker one breaks off a stronger one");
		performer.Stop();

		var slow = new Act("slow", cooldown: 30);
		performer.Ask(slow);
		Go(performer, 20);
		Check.True(!performer.IsReady(slow) && !performer.Ask(slow, patience: 0), "no cooldown");
		Go(performer, 10);
		Check.True(performer.Ask(slow), "the cooldown is too long");
	}

	[Test("Z3")]
	public static void Moves_are_put_together()
	{
		var who = new Dummy();
		var performer = new Performer<Dummy>(who);
		var combo = new Chain<Dummy>(new Act("a"), new Act("b"), new Act("c"));
		Check.Equal(new Timing(3, 12, 4), combo.TimingFor(who), "length of a combo");
		performer.Ask(combo);
		Go(performer, 30);
		Check.Equal("a+ a:Windup a:Strike a. b+ b:Windup b:Strike b. c+ c:Windup c:Strike c:Recover c.", Told(who), "a combo");

		who.Diary.Clear();
		performer.Ask(new Chain<Dummy>(false, new Act("a"), new Act("b")));
		Go(performer, 30);
		Check.Equal("a+ a:Windup a:Strike a:Recover a. b+ b:Windup b:Strike b:Recover b.", Told(who), "without cutting");

		who.Diary.Clear();
		performer.Ask(new Chain<Dummy>(new Together<Dummy>(new Act("a"), new Act("b", windup: 5)), new Act("c")));
		Go(performer, 4);
		performer.Stop();
		Check.Equal("a+ a:Windup b+ b:Windup a:Strike a! b!", Told(who), "combined moves inside of each other, broken off");
	}

	[Test("Z4")]
	public static void All_computers_see_the_same()
	{
		for (int late = 0; late < 19; late++)
		{
			Dummy server = new(), client = new();
			List<string> here = new(), there = new();
			Act Make(string name, List<string> list) => new(name) { Does = run => list.Add($"{name}{run.Age}:{run.Chance(run.Age):F4}") };
			Move<Dummy> mine = new Chain<Dummy>(Make("a", here), Make("b", here), Make("c", here)), theirs = new Chain<Dummy>(Make("a", there), Make("b", there), Make("c", there));
			Performer<Dummy> decides = new(server), follows = new(client);
			decides.Ask(mine, new Vector2(5, 6));
			Go(decides, late);
			Run<Dummy> run = decides.Current;
			follows.Start(theirs, run.Aim, run.Seed, run.Age, decides.Number);
			here.Clear();
			Go(decides, 30);
			Go(follows, 30);
			Check.Equal(string.Join(" ", here), string.Join(" ", there), $"after joining {late} updates late");
			Check.Equal(decides.Number, follows.Number, "number");
		}
		float[] chances = Enumerable.Range(0, 2000).Select(i => new Run<Dummy>(new Dummy(), new Act("a"), default, i / 40).Chance(i % 40)).ToArray();
		Check.True(chances.All(c => c is >= 0 and < 1) && Math.Abs(chances.Average() - 0.5) < 0.03 && chances.Distinct().Count() > 1900, "not by chance");
	}

	[Test("Z5")]
	public static void Many_bodies_and_many_moves()
	{
		Move<Dummy>[] known = Enumerable.Range(0, 5000).Select(i => (Move<Dummy>)new Act("m", 20, 10, 20)).ToArray(); // As if many mods had added some.
		Performer<Dummy>[] idle = Enumerable.Range(0, 2000).Select(_ => new Performer<Dummy>(new Dummy())).ToArray(), busy = Enumerable.Range(0, 200).Select(_ => new Performer<Dummy>(new Dummy())).ToArray();
		double best = double.MaxValue;
		for (int round = 0; round < 20; round++)
		{
			long start = Stopwatch.GetTimestamp();
			for (int i = 0; i < 100; i++)
			{
				foreach (Performer<Dummy> one in idle)
					one.Update();
				for (int k = 0; k < busy.Length; k++)
				{
					if (busy[k].Current == null)
						busy[k].Ask(known[(k * 31 + i) % known.Length]);
					busy[k].Update();
				}
			}
			best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds / 100);
		}
		Check.True(best < 0.1, $"{best:F3} ms per update for 200 who act and 2000 who do not");
	}

	[Test("Z6")]
	public static void Somebody_chooses()
	{
		Move<Dummy> a = new Act("a"), b = new Act("b"), c = new Act("c");
		var options = new Option<Dummy>[] { new(a, 3), new(b), a };
		var random = new Random(1);
		var chance = new ByChance<Dummy>(again: 1);
		int often = Enumerable.Range(0, 4000).Count(_ => chance.Next(new Option<Dummy>[] { new(a, 3), new(b) }, null, random.NextSingle()) == a);
		Check.True(often is > 2850 and < 3150, $"{often} of 4000 instead of 3000");
		var rarely = new ByChance<Dummy>(again: 0);
		Check.True(Enumerable.Range(0, 100).All(i => rarely.Next(new Option<Dummy>[] { a, b }, a, i / 100f) == b), "the same twice");
		Check.Equal(a, rarely.Next(new Option<Dummy>[] { a }, a, 0.5f), "the only one that is possible");

		var order = new InOrder<Dummy>(a, b, c);
		Check.Equal(a, order.Next(new Option<Dummy>[] { c, b, a }, null, 0), "first");
		Check.Equal(c, order.Next(new Option<Dummy>[] { a, c }, a, 0), "leaves out what is not possible");
		Check.Equal(a, order.Next(new Option<Dummy>[] { a, b, c }, c, 0), "from the beginning again");
	}

	[Test("Z7")]
	public static void A_fight_has_stages()
	{
		var who = new Dummy();
		var performer = new Performer<Dummy>(who);
		Move<Dummy> near = new Act("near"), far = new Act("far"), roar = new Act("roar"), rage = new Act("rage"), never = new Act("never");
		var stages = new Stage<Dummy>[]
		{
			new(new Option<Dummy>(near, When: body => body.IsNear), new Option<Dummy>(far, When: body => !body.IsNear)) { Pause = 10 },
			new(never) { Begins = body => body.Life < 0.7f },
			new(rage) { Begins = body => body.Life < 0.4f, Opening = roar, Pause = 2 },
		};
		var random = new Random(2);
		var fighter = new Fighter<Dummy>(performer, stages, random.NextSingle);
		void Fight(int updates, bool hasTarget = true)
		{
			for (int i = 0; i < updates; i++)
			{
				fighter.Update(hasTarget ? Vector2.One : null);
				performer.Update();
			}
		}
		Fight(100, hasTarget: false);
		Check.Equal("", Told(who), "somebody fights without a target");
		Fight(30);
		Check.True(Told(who).StartsWith("far+") && !Told(who).Contains("near"), "conditions: " + Told(who));
		who.IsNear = true;
		performer.Stop();
		who.Diary.Clear();
		Fight(100);
		int count = who.Diary.Count(line => line == "near+");
		Check.True(count is 5 or 6, $"{count} moves in 100 updates, with 9 for each and a pause of 10");

		who.Life = 0.3f;
		who.Diary.Clear();
		Fight(60);
		Check.True(Told(who).Contains("roar+ roar:Windup roar:Strike roar:Recover roar. rage+"), "the opening: " + Told(who));
		Check.True(fighter.Number == 2 && !Told(who).Contains("never"), "a strong hit leaves out a stage");
		who.Life = 1;
		Fight(20);
		Check.Equal(2, fighter.Number, "stages do not go back");
		Check.Equal(1, who.Diary.Count(line => line == "roar+"), "openings");
	}

	[Test("GA12")]
	public static void A_ribbon_follows_the_way_and_keeps_its_width()
	{
		var cuts = new Ribbon.Cut[Ribbon.CutsFor(40)];
		Vector2[] way = Enumerable.Range(0, 20).Select(i => new Vector2(i * 10, 30 * MathF.Sin(i * 0.5f))).ToArray();
		int made = Ribbon.Build(way, along => 8 * (1 - along), cuts);
		Check.Equal(Ribbon.CutsFor(20), made, "cuts");
		for (int i = 0; i < made; i++)
			Check.True(MathF.Abs(Vector2.Distance(cuts[i].Left, cuts[i].Right) - 16 * (1 - cuts[i].Along)) < 0.01f, $"width of cut {i}");
		for (int i = 0; i < way.Length; i++)
			Check.True(Vector2.Distance((cuts[i * Ribbon.Smooth].Left + cuts[i * Ribbon.Smooth].Right) / 2, way[i]) < 0.01f, $"it leaves the way at {i}");
		Check.True(cuts[0].Along == 0 && cuts[made - 1].Along == 1, "from the head to the end");

		Check.Equal(0, Ribbon.Build(new Vector2[1], _ => 8, cuts), "a single place");
		Check.Equal(0, Ribbon.Build(new Vector2[10], _ => 8, cuts), "standing still");
		Vector2[] stops = { new(50, 0), new(50, 0), new(50, 0), new(40, 0), new(30, 0) };
		made = Ribbon.Build(stops, _ => 8, cuts);
		Check.True(made > 0 && cuts.Take(made).All(cut => float.IsFinite(cut.Left.X) && float.IsFinite(cut.Left.Y)), "it has stopped");
	}
}
