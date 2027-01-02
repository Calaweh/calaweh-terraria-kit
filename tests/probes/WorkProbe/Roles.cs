using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Bands;
using PlaceKit.Deals;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Roles;
using PlaceKit.Voices;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

// Examples of another mod. PlaceKit knows nothing of them.

public abstract class TestOffice : Office
{
	public override Need When => Need.Tag("roletown");
}

/// <summary>Needs somebody who can do it, and nobody fills in.</summary>
public class Opener : TestOffice
{
	public override float Order => 1;
	public override float Suits(Place place, Persona who) => who.Job is Mason ? 1 : 0;
	public override int VacantFor => 30;
	public override bool IsFullTime => true;
}

/// <summary>Stands in front and answers for the place.</summary>
public class Porter : TestOffice
{
	public override float Order => 2;
	public override float Suits(Place place, Persona who) => who.Job is Sentry ? 1 : 0;
	public override bool Answers => true;
	public override string Spot => "gate";
	public override bool StaysInDanger => true;
}

/// <summary>Only from four people on; two of them, and others help out.</summary>
public class Warder : TestOffice
{
	public override float Order => 3;
	public override int LeastPeople => 4;
	public override int MostHolders(Place place) => 2;
	public override float DeputyStrength => 0.5f;
	public override float Suits(Place place, Persona who) => who.Job is Cook ? 2 : 1;
}

/// <summary>A band has one too.</summary>
public class Leader : Office
{
	public override bool InBands => true;
	public override Need When => Need.Tag(Band.Tag);
	public override float Suits(Place place, Persona who) => who.Job is Sentry ? 2 : 1;
}

public class Warding : Faculty
{
	public override IEnumerable<Office> Needs => new Office[] { ModContent.GetInstance<Opener>(), ModContent.GetInstance<Warder>() };
}

public class HeartWarding : Faculty
{
	public override bool NeedsHeart => true;
}

/// <summary>What happens is not only about things: here a number of this mod.</summary>
public class Riddle : Deal
{
	internal static int Happened;
	internal static bool IsHindered;

	public override int Rest => 20;
	public override bool IsFrom(Talk talk) => talk.Persona.Job is Cook;
	public override Effect What(Talk talk) => Effect.Favour(5) & Effect.That(_ => Happened++, _ => IsHindered ? Language.GetText("Mods.PlaceKit.Deals.NotNow") : null);
}

/// <summary>Only through a wall.</summary>
public class Toll : Deal
{
	internal static int Paid;
	public override bool IsFrom(Talk talk) => talk.Through != null;
	public override Effect What(Talk talk) => Effect.That(_ => Paid++);
}

/// <summary>A single time with each person.</summary>
public class Secret : Deal
{
	public override int Rest => Once;
	public override Need When => Need.People(1);
	public override bool IsFrom(Talk talk) => talk.Place.IsBand;
	public override Effect What(Talk talk) => Effect.Boss(NPCID.EyeofCthulhu);
}

/// <summary>To the right, as far as it goes.</summary>
public class Eastward : Roam
{
	internal static int Arrivals;
	public override int Stays => 5;
	public override Point? Next(Place band) => new Point(Checks.East, Checks.Level);
	public override void OnArrived(Place band) => Arrivals++;
}

public class Pilgrims : Wanderers
{
	internal static bool IsOn;
	public override int Most => 2;
	public override float Chance => IsOn ? 1 : 0;
	public override Place Create() => Band.Make("Pilgrims", new Point(Checks.East, Checks.Level), ModContent.GetInstance<Settled>(), new[] { new Companion(ModContent.GetInstance<Cook>()) }, from: this);
}

/// <summary>Offices, voices, deals and bands (docs/requirements/ROLES.md).</summary>
public partial class Checks
{
	internal const int East = Left + 140, Level = Floor;

	private static Place RoleTown(string key)
	{
		Place place = Build(key, Left, Width, new Spot("gate", new Point(Left + 30, Floor)));
		place.Tags.Add("roletown");
		return place;
	}

	/// <summary>Knocked out for so many seconds.</summary>
	private static void Set(Persona who, int down) => typeof(Persona).GetProperty(nameof(Persona.Down)).SetValue(who, down);

	private static Place Again(Place place)
	{
		const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
		return (Place)typeof(Place).GetMethod("Load", hidden).Invoke(null, new[] { typeof(Place).GetMethod("Save", hidden).Invoke(place, null) });
	}

	private void CheckOffices()
	{
		Place place = RoleTown("offices");
		var (people, offices) = (place.Get<Population>(), place.Get<Offices>());
		Persona mason = Add<Mason>(place), sentry = Add<Sentry>(place);
		offices.Fill();
		Say("RO1", "the one who suits does not get it", offices.HoldersOf<Opener>().Single() == mason && offices.HoldersOf<Porter>().Single() == sentry);
		Say("RO1", "a small place has what only larger ones have", !offices.HoldersOf<Warder>().Any() && offices.Strength<Warder>() == 0);
		Say("RO3", "it works although somebody is missing", Faculty.StrengthAt<Warding>(place) == 0);
		Say("RO3", "it works without a heart", Faculty.StrengthAt<HeartWarding>(place) == 0);

		Persona cook = Add<Cook>(place), other = Add<Cook>(place);
		offices.Fill();
		Say("RO2", "the new ones are not chosen, or not the best", offices.HoldersOf<Warder>().OrderBy(who => who.Id).SequenceEqual(new[] { cook, other }));
		Say("RO3", "it does not work although all are there", Faculty.StrengthAt<Warding>(place) == 1);
		Set(cook, 100);
		Set(other, 100);
		Say("RO2", "no deputy helps out", Math.Abs(Faculty.StrengthAt<Warding>(place) - 0.5f) < 0.01f);
		Set(cook, 0);
		Set(other, 0);

		Place copy = Again(place);
		Say("RO2", "who has what is not saved", copy.Get<Offices>().HoldersOf<Warder>().Count() == 2 && copy.Get<Offices>().HoldersOf<Opener>().Single().Id == mason.Id);

		people.Remove(mason);
		Persona next = Add<Mason>(place);
		Seconds(place, 20);
		bool isEmpty = !offices.HoldersOf<Opener>().Any();
		Say("RO3", "it works while the most important one is missing", Faculty.StrengthAt<Warding>(place) == 0);
		Seconds(place, 25);
		Say("RO2", "the next one comes at once, or never", isEmpty && offices.HoldersOf<Opener>().SingleOrDefault() == next);

		offices.Dismiss(ModContent.GetInstance<Opener>(), next);
		foreach (Persona who in people.All)
			typeof(Persona).GetProperty(nameof(Persona.Trouble)).SetValue(who, Trouble.Hungry);
		typeof(Offices).GetField("vacant", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(offices, new Dictionary<string, int>());
		offices.Fill();
		Say("RO2", "offices are filled while people are hungry", !offices.HoldersOf<Opener>().Any());

		SetHour(15);
		Live(60, () => Body(sentry, place)?.Habit is Serve && Body(sentry, place).HasArrived);
		Resident porter = Body(sentry, place);
		Say("RO4", "the porter is not at the gate: " + About(place), porter.Habit is Serve && Math.Abs(porter.NPC.Center.X / 16 - Left - 30) < 3);
		Atlas.SetState<Attacked>(place);
		Live(4);
		Say("RO4", "the porter runs away in danger", porter.Habit is Serve);
		Atlas.SetState<Calm>(place);
	}

	private void CheckVoices()
	{
		Place place = RoleTown("voices");
		Player player = Main.player[0];
		Persona sentry = Add<Sentry>(place), cook = Add<Cook>(place);
		place.Get<Offices>().Fill();
		// A wall too thick to reach through: twenty tiles.
		for (int x = Left + 8; x < Left + 28; x++)
		{
			for (int y = Floor - 40; y < Floor; y++)
				Main.tile[x, y].ResetToType(TileID.StoneSlab);
		}
		var outside = new Point(Left + 4, Floor);
		player.Bottom = outside.ToWorldCoordinates(8, 0);
		Say("RO5", "a point cannot be made", place.Get<VoicePoints>().Open(outside) && !place.Get<VoicePoints>().Open(outside));
		Voice Here() => Main.npc.Where(npc => npc.active).Select(npc => npc.ModNPC).OfType<Voice>().FirstOrDefault();
		Live(40, () => Here() != null && Body(sentry, place) is { HasArrived: true });
		Voice voice = Here();
		Say("RO5", "nobody answers in front of the wall: " + About(place), voice?.Speaker?.Persona == sentry && voice.CanChat());
		if (voice == null)
			return;
		Resident body = Body(sentry, place);
		Say("RO5", $"the guard is near enough anyway: {player.Distance(body.NPC.Center) / 16:F0} tiles", player.Distance(body.NPC.Center) > 20 * 16 && voice.NPC.Distance(player.Center) < 3 * 16);
		Say("RO6", "nobody is greeted", Remark.Pick("Voice", new Talk(player, body, 1)) != null);

		player.SetTalkNPC(voice.NPC.whoAmI);
		for (int i = 0; i < 12; i++)
		{
			clock.SetValue(null, Main.GameUpdateCount + 1);
			body.NPC.UpdateNPC(body.NPC.whoAmI);
		}
		Say("RO6", "the guard does not notice that they are talked to", body.Partner() == player && Conversation.SpeakerOf(player.TalkNPC) == body);
		// What a player far away from the guard asks the server for.
		MethodInfo serve = typeof(PlaceKit.PlaceKit).Assembly.GetType("PlaceKit.Packets").GetMethod("Serve", BindingFlags.Static | BindingFlags.NonPublic);
		void Ask() => serve.Invoke(null, new object[] { place, player, sentry.Id, ModContent.GetInstance<Toll>().Type, 0 });
		body.NPC.Center += new Vector2(30 * 16, 0);
		Toll.Paid = 0;
		Ask();
		Say("RO6", "the server does not answer through the wall", Toll.Paid == 1);
		player.SetTalkNPC(-1);
		Ask();
		Say("RO6", "the server answers somebody who stands nowhere near", Toll.Paid == 1);

		Set(sentry, 50);
		body.NPC.active = false;
		Live(3);
		Say("RO5", "somebody answers although the guard is knocked out", Here() == null);
		Set(sentry, 0);
		Live(20, () => Here() != null);
		Say("RO5", "nobody answers when the guard is back", Here() != null);
		place.Get<VoicePoints>().Close(outside);
		Say("RO5", "the voice stays without its point", Here() == null);
		_ = cook;
	}

	private void CheckDeals()
	{
		Place place = Build("deals");
		Player player = Main.player[0];
		Persona cook = Add<Cook>(place), mason = Add<Mason>(place);
		Live(2);
		var talk = new Talk(player, Body(cook, place), 1);
		Riddle deal = ModContent.GetInstance<Riddle>();
		Say("RO7", "the wrong one offers it, or nobody", deal.Fits(talk) && !deal.Fits(new Talk(player, Body(mason, place), 1)));
		Say("RO7", "the player is not asked first", deal.Question != null);
		int before = place.Get<Favour>().Of(player);
		(Riddle.Happened, Riddle.IsHindered) = (0, true);
		deal.Serve(talk, 0, out bool works);
		Say("RO7", "half of it happens when the rest cannot", !works && Riddle.Happened == 0 && place.Get<Favour>().Of(player) == before && deal.Fits(talk));
		Riddle.IsHindered = false;
		deal.Serve(talk, 0, out works);
		Say("RO7", "nothing happens", works && Riddle.Happened == 1 && place.Get<Favour>().Of(player) > before);
		deal.Serve(talk, 0, out works);
		Say("RO7", "it can be done again at once", !works && Riddle.Happened == 1 && !deal.Fits(talk));
		Say("RO7", "what was done is not saved", Again(place).Get<DealMemory>() is var memory && memory.IsResting(deal, talk));
		Seconds(place, 25);
		Say("RO7", "it can never be done again", deal.Fits(talk));
	}

	private void CheckBands()
	{
		Build("ground"); // The land they walk on.
		Player player = Main.player[0];
		var start = new Point(Left + 20, Floor);
		Roam east = ModContent.GetInstance<Eastward>();
		Place band = Band.Make("Friends", start, east, new[] { new Companion(ModContent.GetInstance<Sentry>(), "Ann"), new Companion(ModContent.GetInstance<Cook>()) });
		Say("RO8", "no band is made", band != null && band.Get<Population>().All.Count == 2);
		Say("RO8", "it owns the ground it stands on", Atlas.At(start.X, start.Y - 2) != band && Atlas.Nearest(start.ToWorldCoordinates()) != band && Atlas.Nearest(start.ToWorldCoordinates(), Band.Tag) == band);
		player.Bottom = new Point(Left + 30, Floor).ToWorldCoordinates();
		int arrivals = Eastward.Arrivals, chests = Main.chest.Count(chest => chest != null);
		Live(3);
		Persona ann = band.Get<Population>().All[0];
		Say("RO8", "they have no bodies", Body(ann, band) != null && Body(ann, band).NPC.Distance(start.ToWorldCoordinates()) < 30 * 16); // They have set out already.
		Say("RO8", "a band cannot have a leader", band.Get<Offices>() is var offices && Fill(offices) && offices.HoldersOf<Leader>().Single() == ann);
		int time = Live(200, () =>
		{
			if (Body(ann, band) is Resident body)
				player.Center = body.NPC.Center;
			return Eastward.Arrivals > arrivals;
		});
		Live(20);
		Say("RO9", $"they do not walk there, {time} s: " + About(band), Eastward.Arrivals > arrivals && Body(ann, band).NPC.Distance(new Point(East, Floor).ToWorldCoordinates()) < 20 * 16);
		Note($"{East - start.X} tiles on foot in {time} s");
		Say("RO8", "they build a storehouse", Main.chest.Count(chest => chest != null) == chests && !band.Spots.Any());

		// A boss out of a conversation. Nothing but an example.
		Secret secret = ModContent.GetInstance<Secret>();
		var talk = new Talk(player, Body(ann, band), 1);
		SetHour(23);
		secret.Serve(talk, 0, out bool works);
		NPC eye = Main.npc.FirstOrDefault(npc => npc.active && npc.type == NPCID.EyeofCthulhu);
		Say("RO7", "no boss comes", works && eye != null);
		secret.Serve(talk, 0, out works);
		Say("RO7", "it comes twice", !works && !secret.Fits(talk) && Main.npc.Count(npc => npc.active && npc.type == NPCID.EyeofCthulhu) == 1);
		if (eye != null)
			eye.active = false;
		SetHour(10);

		// Unseen only the numbers move.
		player.Center = new Vector2(3000, 3000);
		band.Get<Roaming>().Change(ModContent.GetInstance<Settled>());
		Atlas.Move(band, start);
		band.Get<Roaming>().Change(east);
		arrivals = Eastward.Arrivals;
		Seconds(band, 200, () => Eastward.Arrivals > arrivals);
		Say("RO9", "they stay while nobody looks", Eastward.Arrivals > arrivals && Math.Abs(band.Area.Center.X - East) < 3 && Body(ann, band) == null);
		Place copy = Again(band);
		Say("RO9", "where they are and how they travel is not saved", copy.Area == band.Area && copy.Get<Roaming>().Roam == east && copy.Get<Roaming>().Origin == start);

		// A player who heard of them long ago comes near.
		const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance;
		var known = new Place(band.Key) { Area = new Rectangle(100, 100, band.Area.Width, band.Area.Height), Tags = { Band.Tag } };
		typeof(Place).GetMethod("LoadNear", hidden).Invoke(known, new[] { typeof(Place).GetMethod("SaveNear", hidden).Invoke(band, null) });
		Say("RO9", "a player who comes near does not hear where they are now", known.Area == band.Area && known.Get<Population>().All.Count == 2);

		// Life and death.
		Place mortal = Band.Make("Alone", start, ModContent.GetInstance<Settled>(), new[] { new Companion(ModContent.GetInstance<Cook>()) }, peopleCanDie: true);
		player.Bottom = start.ToWorldCoordinates();
		Live(3);
		Body(mortal.Get<Population>().All[0], mortal).NPC.StrikeInstantKill();
		Live(3);
		Say("RO10", "somebody who can die does not, or their band stays", !Atlas.All.Contains(mortal));

		Pilgrims.IsOn = true;
		for (int i = 0; i < 4; i++)
			BandKeeper.LetCome();
		Pilgrims.IsOn = false;
		Say("RO10", $"not as many come by themselves as should: {Band.All.Count(one => one.DisplayName == "Pilgrims")}", Band.All.Count(one => one.DisplayName == "Pilgrims") == 2);
		int most = PlaceKitConfig.Rules.MostBands;
		PlaceKitConfig.Rules.MostBands = Band.All.Count();
		Say("RO10", "there are more than the rules allow", Band.Make("More", start, east, new[] { new Companion(ModContent.GetInstance<Cook>()) }) == null);
		PlaceKitConfig.Rules.MostBands = most;

		static bool Fill(Offices offices)
		{
			offices.Fill();
			return true;
		}
	}

	/// <summary>Two hundred bands that nobody sees.</summary>
	private void CheckBandSpeed()
	{
		Build("plain");
		int most = PlaceKitConfig.Rules.MostBands;
		PlaceKitConfig.Rules.MostBands = 200;
		for (int i = 0; i < 200; i++)
			Band.Make("Many", new Point(Left + 5 + i % 100, Floor), ModContent.GetInstance<Eastward>(), new[] { new Companion(ModContent.GetInstance<Cook>()), new Companion(ModContent.GetInstance<Sentry>()) });
		PlaceKitConfig.Rules.MostBands = most;
		Main.player[0].Center = new Vector2(3000, 3000);
		Place[] bands = Band.All.ToArray();
		double best = double.MaxValue;
		for (int round = 0; round < 12; round++)
		{
			var watch = Stopwatch.StartNew();
			for (int second = 0; second < 10; second++)
			{
				foreach (Place band in bands)
					Atlas.UpdateSecond(band);
			}
			best = Math.Min(best, watch.Elapsed.TotalMilliseconds / 10);
		}
		Note($"{bands.Length} bands: {best:F2} ms each second");
		Say("RO11", "200 bands that nobody sees, in each second", best, 2, "ms");
	}
}
