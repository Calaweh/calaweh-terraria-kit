using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ModLoader.IO;

namespace PlaceKit.Law;

/// <summary>
/// The few people of a place who keep order: everybody whose job says <see cref="Job.IsOfficial"/>. How many there are depends on the <see cref="Rank"/>.
/// They cannot be hired. They go to players who are <see cref="Wanted"/>.
/// </summary>
public class Officials : PlaceData
{
	private const int Every = 60, Replaced = 1440, Pause = 90; // Seconds.

	private readonly Dictionary<string, int> resting = new(); // Player and seconds until somebody comes again.
	private int time, wait;

	public IEnumerable<Persona> All => Place.Get<Population>().All.Where(who => who.Job.IsOfficial);

	/// <summary>So many belong here.</summary>
	public int Wanted => Math.Min(Place.Get<Standing>().Rank?.MostOfficials ?? 0, PlaceKitConfig.Rules.MostOfficials);

	/// <summary>Ordinary guards: they go along.</summary>
	public IEnumerable<Persona> Guards => Place.Get<Population>().All.Where(who => who.Job.IsGuard && !who.Job.IsOfficial);

	public override void UpdateSecond()
	{
		var people = Place.Get<Population>();
		foreach (Duty duty in Place.Get<Board>().All.OfType<Duty>().ToList())
		{
			if (people.ById(duty.For) is not { Down: 0 })
				Place.Get<Board>().End(duty, false); // Knocked out on the way. Somebody else may go.
		}
		wait = Math.Max(0, wait - 1);
		foreach (string player in resting.Keys.ToList())
		{
			if (--resting[player] <= 0)
				resting.Remove(player);
		}
		if (++time % Every == 0 && wait == 0 && Place.State.IsNormal)
			TryAppoint();
	}

	/// <summary>Fills one free post. The job with the fewest people comes first, then the lower one. It runs by itself; somebody who is gone is replaced after a day.</summary>
	public Persona TryAppoint()
	{
		List<Persona> there = All.ToList();
		if (there.Count >= Wanted)
			return null;
		Job job = All<Job>().Cast<Job>().Where(job => job.IsOfficial && job.ServesAt(Place)).OrderBy(job => there.Count(who => who.Job == job)).ThenBy(job => job.Seniority).FirstOrDefault();
		if (job == null)
			return null;
		if (there.Count + 1 >= Wanted)
			wait = Replaced;
		return Place.Get<Population>().Add(job);
	}

	/// <summary>Sends somebody to this player, when nobody is on the way and there is a way to get there.</summary>
	public bool TrySend(Player player)
	{
		if (player.dead || resting.ContainsKey(player.name) || Place.State.IsDangerous || War.IsAtWar(player, Place) || Place.Get<Board>().All.OfType<Duty>().Any(duty => duty.Player == player.name))
			return false;
		var free = All.Where(IsFree).OrderByDescending(who => who.Job.Seniority).ToList();
		foreach (Persona leader in free)
		{
			Punishment what = leader.Job.Punishments.Where(one => one.Weight(Place, player, leader) > 0).MaxBy(one => one.Weight(Place, player, leader));
			if (what == null)
				continue;
			var group = free.Where(who => who != leader).Prepend(leader).Take(what.People).ToList();
			int guards = Math.Min(what.Guards(Place, player), Guards.Count() / 2);
			group.AddRange(Guards.Where(IsFree).Take(guards));
			if (Send(player, what, group))
				return true;
		}
		return false;
	}

	private static bool IsFree(Persona who) => who.Order == null && who.Down == 0 && !who.IsAway && !who.IsHired;

	/// <summary>Sends these people. The first one leads.</summary>
	/// <param name="how">Null for the best way.</param>
	/// <returns>False when there is no way to get to the player.</returns>
	public bool Send(Player player, Punishment what, IReadOnlyList<Persona> group, Approach how = null)
	{
		how ??= All<Approach>().Cast<Approach>().Where(one => one.Weight(Place, player, group.Count) > 0).MaxBy(one => one.Weight(Place, player, group.Count));
		if (!Atlas.IsAuthority || how == null || group.Count == 0)
			return false;
		var people = Place.Get<Population>();
		if (!how.Summons && (!people.IsShown || group.Any(who => people.BodyOf(who) == null)))
			return false;
		var board = Place.Get<Board>();
		for (int i = 0; i < group.Count; i++)
		{
			var duty = new Duty { For = group[i].Id, Player = player.name, Punishment = what, Approach = how, Index = i, Count = group.Count };
			board.Post(duty);
			board.Give(group[i], duty); // At once: otherwise somebody far away would be hidden again.
		}
		how.OnBegin(Place, player, group);
		foreach (Persona who in group) // They set off together, and not each in their own second.
			(people.BodyOf(who)?.ModNPC as Resident)?.Decide();
		Packets.Tell(player, "Mods.PlaceKit.Law.Comes", group[0].Name, group[0].Job.DisplayName.Key, what.DisplayName.Key);
		return true;
	}

	internal void Rest(string player) => resting[player] = Pause;

	public override void Save(TagCompound tag)
	{
		if (wait > 0)
			tag["wait"] = wait;
	}

	public override void Send(TagCompound tag) { }
	public override void Load(TagCompound tag) => wait = tag.GetInt("wait");
}

/// <summary>An official or a guard on the way to a player. The first of a group carries it out, the others only stand by.</summary>
public class Duty : Order
{
	private const int GivesUp = 60, Lost = 240; // Seconds: of walking, and at all.

	/// <summary>Name of the player.</summary>
	public string Player { get; set; } = "";

	/// <summary>Null when its mod is missing.</summary>
	public Punishment Punishment { get; set; }
	public Approach Approach { get; set; }

	/// <summary>Place in the group. 0 leads.</summary>
	public int Index { get; set; }
	public int Count { get; set; } = 1;

	/// <summary>For the punishment: updates since the player was reached for the first time.</summary>
	public int Worked { get; private set; }

	/// <summary>Updates on the way. The time of a fight does not count.</summary>
	public int Walked { get; private set; }

	/// <summary>The player was not caught in time.</summary>
	public bool HasFled { get; private set; }

	private bool? result;

	/// <summary>For punishments that wait for an answer: how it went.</summary>
	public void Finish(bool isDone) => result = isDone;

	public override float Wish => 97;
	public override bool IsFar => true;
	public override bool Hurries => true;

	public Player Target => Main.player.FirstOrDefault(player => player.active && player.name == Player);

	public override Progress Work(Worker worker)
	{
		if (result is bool isDone)
			return isDone ? Progress.Done : Progress.Impossible;
		if (Punishment == null || Approach == null || Target is not { dead: false } player || War.IsAtWar(player, Place))
			return Progress.Impossible;
		if (Index > 0 && !Place.Get<Board>().All.OfType<Duty>().Any(duty => duty.Index == 0 && duty.Player == Player))
			return Progress.Done;
		if (++Walked > GivesUp * 60 + (Approach.Summons ? HeartCall.Waits : 0) || Age > Lost)
		{
			HasFled = Index == 0 && Worked == 0;
			return Progress.Impossible;
		}
		if (Index == 0 && (Worked > 0 || worker.NPC.Distance(player.Center) < Punishment.Reach && (!Approach.Summons || Walked > HeartCall.Waits)))
		{
			Worked++;
			return Punishment.Work(this, worker, player);
		}
		Approach.Lead(this, worker, player);
		return Progress.GoesOn;
	}

	public override Progress WorkUnseen(Persona who) => Progress.Impossible;

	public override void OnEnd(bool isDone)
	{
		// Whoever was brought far is taken home at once: they stand at their bed again when somebody looks.
		var people = Place.Get<Population>();
		if (Approach is { Summons: true } && people.ById(For) is Persona who && people.BodyOf(who) is NPC body)
			Resident.Vanish(body);
		if (Index > 0)
			return;
		Place.Get<Officials>().Rest(Player);
		if (Target is not Player player)
			return;
		if (isDone)
			Place.Get<Favour>().Do<TookPunishment>(player, Punishment.Settles);
		else if (HasFled)
		{
			Place.Get<Favour>().Do<FledPunishment>(player);
			Packets.Tell(player, "Mods.PlaceKit.Law.Fled", Place.Name);
		}
	}

	public override void Save(TagCompound tag) => (tag["player"], tag["what"], tag["how"], tag["index"], tag["count"]) = (Player, Punishment?.FullName ?? "", Approach?.FullName ?? "", Index, Count);

	public override void Load(TagCompound tag)
		=> (Player, Punishment, Approach, Index, Count) = (tag.GetString("player"), Find<Punishment>(tag.GetString("what")), Find<Approach>(tag.GetString("how")), tag.GetInt("index"), tag.GetInt("count"));
}
