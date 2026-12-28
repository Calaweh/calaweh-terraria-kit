using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using WorldTravel.Powers;

namespace VillageProbe;

/// <summary>Whom and what <c>/ready</c> and <c>/go</c> need in this world has to be there.</summary>
public static class Prepared
{
	public static void Look(Action<string, string, object> say)
	{
		string world = SubworldSystem.Current.Name;
		Preparation[] here = Preparation.All.Where(one => one.World == world).ToArray();
		string[] missing = here.Where(one => one.Target != null && Guide.Find(one.Target).Count == 0).Select(one => $"{one.Name} {one.Target}").ToArray();
		say("C6", $"checks without their person or spot, of {here.Length}: {string.Join(", ", missing)}", missing.Length + (here.Length == 0 ? 1 : 0));
		say("C6", "words that are in no text", Preparation.All.Count(one => !Language.Exists("Mods.WorldTravel.Ready." + one.Name)));
		int[] numbers = Preparation.All.SelectMany(one => one.Checks).ToArray();
		say("C6", "checks that are prepared twice", numbers.Length - numbers.Distinct().Count());
		say("C6", "worlds that are not there", Preparation.All.Count(one => one.World != null && WorldTravel.TravelCommand.Find(one.World)?.Name != one.World));
		say("C6", "something is found that is not there", Guide.Find("nobody").Count);
		Place first = Atlas.All[0];
		say("C6", "a village is not found by its name", Guide.Find(first.DisplayName.Replace(" ", "")).Any(found => found.Place == first) ? 0 : 1);
		(bool day, double time) = (Main.dayTime, Main.time);
		say("C6", "a wrong time", new[] { (4.5f, true, 0), (12f, true, 27000), (19.5f, false, 0), (0f, false, 16200), (4f, false, 30600) }.Count(want =>
		{
			Guide.SetTime(want.Item1);
			return Main.dayTime != want.Item2 || Math.Abs(Main.time - want.Item3) > 1;
		}));
		(Main.dayTime, Main.time) = (day, time);
	}
}
