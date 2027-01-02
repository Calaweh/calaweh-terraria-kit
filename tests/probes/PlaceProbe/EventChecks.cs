using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceProbe;

/// <summary>Attacks and a festival in the village of <see cref="Build"/>.</summary>
public partial class Recorder
{
	private static IReadOnlyList<NPC> Raiders(Place place) => (place.Get<Happening>().Phase as Assault)?.Attackers ?? Array.Empty<NPC>();

	/// <summary>Real movement and real fights.</summary>
	private static void Fight(Place place, int seconds)
	{
		for (int i = 0; i < seconds * 60 && place.Get<Happening>().Event != null; i++)
		{
			PathKit.Game.Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			AsServer(() => Bodies(place).Select(body => body.NPC).Concat(Raiders(place)).ToList().ForEach(npc => npc.UpdateNPC(npc.whoAmI)));
			if (i % 60 == 0)
				Atlas.UpdateSecond(place);
		}
	}

	private static void Helper(Vector2 center) => Main.player[Two].Center = center;

	private static void BeatAll(Place place)
	{
		foreach (NPC npc in Raiders(place))
			npc.active = false;
	}

	private void CheckEvents()
	{
		Atlas.Remove(Atlas.Find("test/hamlet"));
		foreach (NPC npc in Main.npc)
			npc.active = npc.active && npc.ModNPC is not (Resident or Attacker);
		Place place = Build();
		var happening = place.Get<Happening>();
		var people = place.Get<Population>();
		Player player = Main.player[One];
		(bool day, double time, bool rain) = (Main.dayTime, Main.time, Main.raining);
		Main.netMode = NetmodeID.SinglePlayer; // The players of this test have no connection.
		(Main.raining, Festival.Chance) = (false, 0);
		SetHour(10);
		Vector2 near = new Vector2(Left - 40, Floor - 10) * 16; // Close enough to see it, but too far to defend.
		player.Center = Main.player[Two].Center = near;

		// A festival.
		Persona baker = people.Add(Get<Baker>(), temper: Get<Friendly>()), watch = people.Add(Get<Watch>(), temper: Get<Friendly>());
		Live(place, 2);
		Say("J1", "an event begins where it does not fit", !Atlas.Find("test/town").Get<Happening>().Start<Festival>());
		Say("J1", "an event does not begin", happening.Start<Festival>() && happening.Event is Festival && happening.PhaseNumber == 0);
		Say("J1", "two events at once", !happening.Start<Raid>());
		Live(place, 8);
		Say("J2", "people do not come to the festival", Bodies(place).All(body => body.Habit is Meet));
		Say("J6", "wrong progress", happening.Progress is > 0.6f and < 0.95f && happening.Count == (0, 0));
		Seconds(place, 4);
		Say("J1", "the second part does not begin", happening.PhaseNumber == 1 && happening.Progress < 0.3f);
		Seconds(place, 90);
		Say("J1", "an event does not end", happening.Event == null && place.State is Calm);

		// By itself.
		Festival.Chance = 1440;
		Seconds(place, 45);
		bool rested = happening.Event == null;
		Seconds(place, 10);
		Say("J8", "an event does not begin by itself after the rest", rested && happening.Event is Festival);
		Festival.Chance = 0;
		player.Center = Main.player[Two].Center = new Vector2(100, 100) * 16;
		Seconds(place, 59);
		bool waits = happening.Event != null;
		Seconds(place, 1);
		Say("J8", "an event goes on although everybody left", waits && happening.Event == null);
		Festival.Chance = 1440;
		Seconds(place, 100);
		Say("J8", "an event begins although nobody is there", happening.Event == null);
		(Festival.Chance, player.Center) = (0, near);

		// An attack that is beaten.
		string side = Get<Raid>().Side;
		(Raid.Goals, Raid.Seconds) = (() => new Beat(), 3);
		Raid.Ends.Clear();
		Live(place, 2);
		happening.Start<Raid>();
		Say("J3", "there is no warning", place.State is Alert && Raiders(place).Count == 0 && !place.Get<Relations>().IsEnemy(side));
		Seconds(place, 4);
		Say("J3", "the attackers do not come", place.State is Attacked && Raiders(place).Count == 2 && place.Get<Relations>().IsEnemy(side));
		Say("J3", "the attackers have the wrong side", Raiders(place).All(npc => Side.Of(npc) == side && March.GoalOf(npc) != null));
		int edge = happening.Direction < 0 ? Left : Left + Width;
		Say("J6", "wrong direction or wave", happening.Direction != 0 && happening.Count == (1, 2) && Raiders(place).All(npc => Math.Abs(npc.Center.X / 16 - edge) < 20));
		Seconds(place, 40);
		Say("J3", "the next wave comes too early", happening.Count.Now == 1);
		BeatAll(place);
		Seconds(place, 7);
		Say("J3", "the second wave of a function does not come", happening.Count == (2, 2) && Raiders(place).Count == 3 && happening.Progress == 0.5f);
		Raiders(place)[0].active = false;
		Seconds(place, 1);
		Say("J6", "progress does not count the beaten", Math.Abs(happening.Progress - 0.67f) < 0.02f);
		BeatAll(place);
		Seconds(place, 1);
		Say("J3", "a beaten attack is not won", happening.Event == null && place.State is Calm && Raid.Ends.SequenceEqual(new[] { "True" }));
		Say("J3", "the attackers stay enemies", !place.Get<Relations>().IsEnemy(side) && !place.Get<Relations>().HoldsGrudge(side));

		// Real fights. The watch is weak, so it loses.
		Raid.Seconds = 1;
		happening.Start<Raid>();
		Fight(place, 3);
		float[] start = Raiders(place).Select(npc => npc.Center.X).ToArray();
		NPC[] walkers = Raiders(place).ToArray();
		Fight(place, 4);
		Say("J4", "the attackers do not walk to the goal", walkers.Zip(start).Any(pair => (place.Center.X - pair.Second) * (pair.First.Center.X - pair.Second) > 64 * Math.Abs(place.Center.X - pair.Second)));
		if (people.BodyOf(watch) is NPC guard) // May have fallen already.
			guard.life = 1;
		Fight(place, 90);
		Say("J4", $"a village without defenders is not lost ({happening.Event?.Name} {happening.Count} {string.Join(",", Raiders(place).Select(npc => (int)npc.Center.X / 16 - Left))} watch {watch.Down})", happening.Event == null && Raid.Ends[^1] == "False" && place.State is Rebuilding);
		Say("J5", "somebody died", people.All.Count == 2 && watch.Down > 0);
		Say("J5", "attackers stay after the end", !Main.npc.Any(npc => npc.active && npc.ModNPC is Raider));
		Say("J5", "houses are damaged", new[] { 5, 19, 65, 79 }.All(x => Main.tile[Left + x, Floor - 6].HasTile));
		Atlas.SetState<Calm>(place);
		Seconds(place, 721);

		// One of them cannot get there.
		(Raid.Goals, Raid.Seconds) = (() => new Beat(), 1);
		happening.Start<Raid>();
		Seconds(place, 3);
		NPC lost = Raiders(place)[0];
		lost.Center = new Vector2(Left + (happening.Direction < 0 ? -80 : Width + 80), Floor + 60) * 16;
		player.Center = new Vector2(happening.Direction < 0 ? Left + Width + 40 : Left - 40, Floor - 10) * 16; // Does not see it.
		Seconds(place, 10);
		bool far = lost.Distance(place.Center) > 60 * 16;
		Seconds(place, 10);
		Say("J3", "an attacker who is stuck is not helped", far && lost.Distance(March.GoalOf(lost).Value) < 40 * 16 && Math.Abs(lost.Bottom.Y / 16 - Floor) < 2);
		player.Center = near;
		happening.Stop();

		// Other goals.
		void Begin(Func<Goal> goal)
		{
			Raid.Goals = goal;
			happening.Start<Raid>();
			Seconds(place, 3);
		}
		void Put(NPC npc, int x) => npc.Bottom = new Vector2(Left + x, Floor) * 16;

		people.Remove(watch);
		Begin(() => new Hold("oven", 10));
		Seconds(place, 15);
		bool notYet = happening.Event != null;
		foreach (NPC npc in Raiders(place))
			Put(npc, 30);
		Seconds(place, 9);
		Say("J4", "a spot is held too early", notYet && happening.Event != null);
		Helper(new Vector2(Left + 32, Floor - 2) * 16);
		Seconds(place, 5);
		Say("J4", "a spot is held although a player defends it", happening.Event != null);
		Helper(near);
		Seconds(place, 12);
		Say("J4", "a spot cannot be held", happening.Event == null && Raid.Ends[^1] == "False");

		Atlas.SetState<Calm>(place);
		Steal steal = null;
		Begin(() => steal = new Steal("oven"));
		Seconds(place, 20);
		Say("J4", "stolen from far away", happening.Event != null && steal.Carrier == null);
		Put(Raiders(place)[0], 30);
		Seconds(place, 2);
		NPC thief = steal.Carrier;
		Say("J4", "the thief does not run away", thief != null && Math.Abs(March.GoalOf(thief).Value.X / 16 - edgeOf(happening.Direction)) < 10);
		thief.active = false;
		Seconds(place, 1);
		Say("J4", "the thief is beaten but has it still", happening.Event != null && steal.Carrier == null);
		Put(Raiders(place)[0], 30);
		Seconds(place, 1);
		Put(Raiders(place)[0], happening.Direction < 0 ? -6 : Width + 6);
		Seconds(place, 1);
		Say("J4", "the thief gets away but it is not lost", happening.Event == null && Raid.Ends[^1] == "False");
		static int edgeOf(int direction) => direction < 0 ? Left : Left + Width;

		Atlas.SetState<Calm>(place);
		Helper(place.Center);
		Begin(() => new Survive(30));
		Seconds(place, 20);
		bool goesOn = happening.Event != null;
		Seconds(place, 10);
		Say("J4", "surviving is not enough", goesOn && happening.Event == null && Raid.Ends[^1] == "True");
		Helper(near);

		// Worse than usual, only in this event.
		Raid.Deadly = true;
		Live(place, 2);
		Begin(() => new Beat());
		NPC body = people.BodyOf(baker);
		AsServer(() => body.SimpleStrikeNPC(9999, 1));
		Say("J5", "an event cannot be deadly", !body.active && people.All.Count == 0);
		Raid.Deadly = false;

		// Saving in the middle of it.
		var tag = new TagCompound();
		happening.Save(tag);
		tag = TagIO.Clone(tag);
		BeatAll(place);
		happening.Load(tag);
		Say("J7", "an event is lost by saving", happening.Event is Raid && happening.PhaseNumber == 1 && happening.Count == (1, 2));
		Helper(place.Center);
		Seconds(place, 2);
		Say("J7", "an event does not go on after loading", happening.Count == (1, 2) && Raiders(place).Count == 2 && place.State is Attacked);
		BeatAll(place);
		Seconds(place, 7);
		happening.Save(tag = new TagCompound());
		tag = TagIO.Clone(tag);
		BeatAll(place);
		happening.Load(tag);
		Seconds(place, 2);
		Say("J7", "beaten waves come again after loading", happening.Count == (2, 2) && Raiders(place).Count == 3);
		happening.Stop();
		tag["event"] = "GoneMod/Storm";
		happening.Load(tag);
		Atlas.SetState<Attacked>(place);
		Seconds(place, 1);
		Say("J7", "the event of a missing mod never ends", happening.Event == null && place.State is Calm);
		Helper(near);

		foreach (string line in PlaceContent.All<PlaceEvent>().Cast<PlaceEvent>().SelectMany(what => new[] { what.DisplayName, what.Started, what.Won, what.Lost }).Select(text => text.Key))
			Say("J1", "no text for " + line, Terraria.Localization.Language.Exists(line));

		var caller = new Caller(player);
		player.Center = place.Center;
		PlayerLoader.PostUpdate(player);
		Get<PlaceCommand>().Action(caller, "", new[] { "event", "nothing" });
		Say("J1", "the command does not list the events: " + caller.Said, caller.Said.Contains("Festival") && caller.Said.Contains("Raid"));
		Get<PlaceCommand>().Action(caller, "", new[] { "event", "festival" });
		bool began = happening.Event is Festival;
		Get<PlaceCommand>().Action(caller, "", new[] { "event" });
		Say("J1", "the command does not start and stop events: " + caller.Said, began && happening.Event == null);

		// How much it costs.
		Raid.Goals = () => new Beat();
		happening.Start<Raid>();
		Seconds(place, 3);
		double cost = Enumerable.Range(0, 25).Min(_ =>
		{
			System.Threading.Thread.Sleep(20);
			long begin = Stopwatch.GetTimestamp();
			for (int i = 0; i < 20; i++)
				happening.UpdateSecond();
			return Stopwatch.GetElapsedTime(begin).TotalMilliseconds / 20;
		});
		Say("J9", "an attack, time per second", cost, 0.2, "ms");
		happening.Stop();

		CheckParts(place, happening);
		CheckWorld(place);
		CheckMap(place);
		CallChecks.Run(Say, second => Seconds(place, second));
		WordChecks.Run(Say);

		// Events with mistakes.
		foreach (bool isEmpty in new[] { true, false })
		{
			Broken.IsEmpty = isEmpty;
			bool hasBegun = happening.Start<Broken>();
			Say("J1", $"a broken event stays, without phases: {isEmpty}", !hasBegun && happening.Event == null && happening.Phase == null && place.State is Calm);
		}
		Say("J1", "nothing can happen after a broken event", happening.Start<Raid>());

		// Removing somebody, and then the whole place in the middle of an attack.
		people.Add(Get<Baker>());
		int last = people.Add(Get<Baker>()).Id;
		people.Remove(people.ById(last));
		var saved = new TagCompound();
		people.Save(saved);
		people.Load(TagIO.Clone(saved));
		Say("V2", "somebody new gets the number of somebody who is gone", people.Add(Get<Baker>()).Id == last + 1);
		saved.Remove("next");
		people.Load(TagIO.Clone(saved));
		Say("V2", "people of an older version get a number twice", people.Add(Get<Baker>()).Id == people.All.Max(who => who.Id) && people.All.Select(who => who.Id).Distinct().Count() == people.All.Count);
		Seconds(place, 3);
		List<NPC> raiders = Raiders(place).ToList();
		Atlas.Remove(place);
		Say("J3", "attackers stay when their place is removed", raiders.Count > 0 && raiders.All(npc => !npc.active));
		(Main.dayTime, Main.time, Main.raining) = (day, time, rain);
	}

	/// <summary>Conditions, parts and results that are put together.</summary>
	private void CheckParts(Place place, Happening happening)
	{
		Need hamlet = Need.Only("test/hamlet");
		Say("J10", "conditions", (hamlet & !Need.Tag("nothing")).IsTrue(place) && !(hamlet & Need.Tag("nothing")).IsTrue(place) && (Need.Tag("nothing") | hamlet).IsTrue(place) && Need.Day.IsTrue(place) != Need.Night.IsTrue(place));
		Say("J10", "an event begins although its needs are not there", !(Visit.Open = false) && !happening.Start<Visit>());
		Visit.Diary.Clear();
		(Visit.Open, Visit.HasCome) = (true, false);
		happening.Start<Visit>();
		Seconds(place, 4);
		Say("J10", "it does not wait: " + string.Join(" ", Visit.Diary), happening.PhaseNumber == 1 && Visit.Diary.SequenceEqual(new[] { "lamp" }));
		var tag = new TagCompound();
		happening.Save(tag);
		tag = TagIO.Clone(tag);
		happening.Load(tag);
		Visit.HasCome = true;
		Seconds(place, 1);
		Say("J10", "the next part does not begin", happening.PhaseNumber == 2);
		Seconds(place, 4);
		happening.Save(tag = new TagCompound());
		happening.Load(TagIO.Clone(tag));
		var sent = new TagCompound();
		happening.Send(sent);
		Say("J7", "players are told what only the server needs", tag.ContainsKey("part") && !sent.ContainsKey("part"));
		Seconds(place, 3);
		Say("J10", "two parts at the same time: " + string.Join(" ", Visit.Diary), happening.PhaseNumber == 2 && Visit.Diary.SequenceEqual(new[] { "lamp", "bell" }));
		Seconds(place, 3); // 4 seconds before loading and 6 after it.
		Say("J7", "the time before loading does not count", happening.Event == null);
		Say("J10", "the results: " + string.Join(" ", Visit.Diary), Visit.Diary.SequenceEqual(new[] { "lamp", "bell", "gift", "always" }));

		(Visit.HasCome, Visit.Open) = (false, true);
		Visit.Diary.Clear();
		happening.Start<Visit>();
		Seconds(place, 22);
		Say("J10", "nobody comes: " + string.Join(" ", Visit.Diary), happening.Event == null && Visit.Diary.SequenceEqual(new[] { "lamp", "always" }));
		Atlas.SetState<Calm>(place);
		happening.Start<Visit>();
		happening.Stop();
		Say("J10", "an event that is stopped has a result", Visit.Diary.Count == 3);

		Seconds(place, 1500); // The rest is over.
		double idle = Enumerable.Range(0, 30).Min(_ =>
		{
			long begin = Stopwatch.GetTimestamp();
			for (int i = 0; i < 1000; i++)
				happening.UpdateSecond();
			return Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
		});
		Say("J11", "a place where nothing happens, 1000 times", idle, 1, "ms");
		Say("J11", "something began in the meantime", happening.Event == null);
	}
}
