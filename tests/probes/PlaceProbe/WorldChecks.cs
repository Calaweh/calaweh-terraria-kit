using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using PlaceKit.Events;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.Localization;

namespace PlaceProbe;

/// <summary>An event that only this mod knows.</summary>
public class Whisper : WorldEvent
{
	public static bool IsHeard;
	public override bool IsOn => IsHeard;
}

public class WorldListener : GlobalPlace
{
	public static readonly List<string> Heard = new();

	public override void OnWorldEvent(Place place, WorldEvent what, bool begins)
	{
		if (place.Key == "test/hamlet")
			Heard.Add(what.Name + (begins ? "+" : "-"));
	}
}

/// <summary>What places know of the progress, the difficulty and the events of the world.</summary>
public partial class Recorder
{
	private void CheckWorld(Place place)
	{
		(bool beaten, bool moon, bool rain, int mode, int army) = (NPC.downedBoss1, Main.bloodMoon, Main.raining, Main.GameMode, Main.invasionType);
		Need progress = Condition.DownedEyeOfCthulhu;
		NPC.downedBoss1 = false;
		bool before = progress.IsTrue(place);
		NPC.downedBoss1 = true;
		Say("GA1", "a place does not know which bosses are beaten", !before && progress.IsTrue(place));

		bool isOther = false;
		Need other = Need.Only("test/hamlet") & new Condition(LocalizedText.Empty, () => isOther);
		before = other.IsTrue(place);
		isOther = true;
		Say("GA1", "the progress of another mod is not known", !before && other.IsTrue(place));

		var modes = new List<string>();
		foreach (int one in new[] { GameModeID.Normal, GameModeID.Expert, GameModeID.Master })
		{
			Main.GameMode = one;
			modes.Add($"{((Need)Condition.InExpertMode).IsTrue(place)} {((Need)Condition.InMasterMode).IsTrue(place)}");
		}
		Main.GameMode = mode;
		Say("GA2", "the difficulty is wrong: " + string.Join(", ", modes), modes.SequenceEqual(new[] { "False False", "True False", "True True" }));

		(Main.bloodMoon, Main.raining, Main.invasionType) = (false, false, 0);
		WorldEvents.Look();
		WorldListener.Heard.Clear();
		Main.bloodMoon = Whisper.IsHeard = true;
		WorldEvents.Look();
		WorldEvents.Look();
		bool isOn = Need.During<BloodMoon>().IsTrue(place) && Need.During<Whisper>().IsTrue(place) && !Need.During<Invasion>().IsTrue(place);
		(Main.invasionType, Main.bloodMoon, Whisper.IsHeard) = (InvasionID.PirateInvasion, false, false);
		WorldEvents.Look();
		string heard = string.Join(" ", WorldListener.Heard.Order(StringComparer.Ordinal));
		Say("GA3", "places do not hear once when something begins and ends: " + heard, isOn && heard == "BloodMoon+ BloodMoon- Invasion+ Whisper+ Whisper-");
		(NPC.downedBoss1, Main.bloodMoon, Main.raining, Main.invasionType) = (beaten, moon, rain, army);
		WorldEvents.Look();

		Need all = Need.Tag("nothing") | progress & Condition.InExpertMode | Need.During<BloodMoon>();
		all.IsTrue(place);
		double best = double.MaxValue;
		for (int round = 0; round < 20; round++)
		{
			var watch = Stopwatch.StartNew();
			for (int i = 0; i < 200; i++)
				all.IsTrue(place);
			WorldEvents.Look();
			best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
		}
		Say("GA5", "200 places ask for four things, time", best, 0.1, "ms");
	}
}
