using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Settling;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldKit.Lands;
using WorldKit.Segments;
using WorldTravel.Villages;

namespace WorldTravel.Lands;

/// <summary>Makes the land out of whole worlds, looks where each kind of village can be, and builds them. Every part of the land becomes a realm with a town as its capital.</summary>
public static class LandBuilder
{
	private const int EachPart = 6, VillageWidth = 230, SiteStep = 40, Room = 420, TownRoom = 640;
	private const int VillageHomes = 7, TownHomes = 17, VillagePeople = 12, TownPeople = 28;
	private const int CaveWidth = 150, CaveHeight = 50;

	private static readonly Color[] flags = { new(200, 60, 60), new(70, 110, 210), new(80, 170, 90), new(210, 170, 60) };

	private static List<Settlement> built;

	/// <summary>What was built last, for tests.</summary>
	public static IReadOnlyList<Settlement> Built => built;

	public static List<GenPass> Tasks() => new()
	{
		new PassLegacy("WorldTravel: Lands", (progress, _) =>
		{
			int seed = SeedOf(Main.ActiveWorldFileData.Seed);
			SegmentBuilder.Build(Enumerable.Range(0, WideLands.Parts).Select(i => (int)((seed + i * 7919L) & int.MaxValue)).ToArray(), WideLands.PartWidth, progress);
		}),
		new PassLegacy("WorldTravel: Boats", (progress, _) => ModContent.GetInstance<Voyage>().Build()),
		new PassLegacy("WorldTravel: Settlements", (progress, _) =>
		{
			progress.Message = ModContent.GetInstance<WorldTravel>().GetLocalization("Villages.Building").Value;
			Settle();
		}),
	};

	/// <summary>Every map of the same journey has other land.</summary>
	private static int SeedOf(int world) => (int)((world + ((SubworldLibrary.SubworldSystem.Current as WideLands)?.Number ?? 0) * 15_485_863L) & int.MaxValue);

	private static void Log(string text) => ModContent.GetInstance<WorldTravel>().Logger.Info("Lands: " + text);

	private static void Settle()
	{
		built = new();
		foreach (Segment part in LongMap.Segments)
		{
			int index = part.Left / part.Width, sea = WorldGen.beachDistance - 60;
			List<Site<Patch>> sites = SitesIn(part);
			List<Site<Patch>> chosen = Spread.Choose(sites, part.Left + sea, part.Right - sea, EachPart, Room, built.Select(town => town.Tags.First(tag => LandVillage.All.Any(land => land.Tag == tag))).ToArray());
			Log($"part {index}: {sites.Count} sites ({string.Join(", ", sites.GroupBy(site => site.Kind).Select(kind => $"{kind.Key} {kind.Count()}"))}), chosen {string.Join(", ", chosen.Select(site => $"{site.Kind} at {site.Middle}"))}");
			// The town takes the widest flat ground near the middle.
			Site<Patch>? town = chosen.Where(site => !site.What.IsUnderground && IsFree(Survey.SurfaceAt(site.Middle - TownRoom / 2, TownRoom))).OrderByDescending(site => site.Score - Math.Abs(site.Middle - part.Middle) / (float)part.Width).Select(site => (Site<Patch>?)site).FirstOrDefault();
			var places = new List<Place>();
			foreach (Site<Patch> site in chosen)
			{
				if (BuildAt(site, index, site == town) is Place place)
					places.Add(place);
			}
			Place capital = places.FirstOrDefault(place => place.Is("town")) ?? places.FirstOrDefault();
			if (capital == null)
				continue;
			Realm realm = RealmAtlas.Found($"WorldTravel/{index}", $"Mods.WorldTravel.Realms.R{index}", flags[index % flags.Length], capital);
			foreach (Place place in places)
				RealmAtlas.Join(realm, place);
		}
		WorldGen.RangeFrame(1, 1, Main.maxTilesX - 2, Main.maxTilesY - 2);
	}

	/// <summary>Everywhere a settlement could be, with the land that it would belong to.</summary>
	private static List<Site<Patch>> SitesIn(Segment part)
	{
		var sites = new List<Site<Patch>>();
		int sea = WorldGen.beachDistance - 40;
		for (int left = part.Left + sea; left + VillageWidth < part.Right - sea; left += SiteStep)
		{
			Patch patch = Survey.SurfaceAt(left, VillageWidth);
			if (patch.Land is LandVillage land && IsFree(patch))
				sites.Add(new(patch, patch.Area.Center.X, land.Tag, Math.Clamp(1 - patch.Rise / 90f - patch.Wet, 0.05f, 1)));
		}
		foreach (Patch patch in Survey.Caves(CaveWidth, CaveHeight, 0.4f))
		{
			if (patch.Area.Left > part.Left + sea && patch.Area.Right < part.Right - sea && patch.Land is Cave land && IsFree(patch) && patch.Wet < 0.15f)
				sites.Add(new(patch, patch.Area.Center.X, land.Tag, patch.Free * 0.8f));
		}
		return sites;
	}

	/// <summary>Not where the game has put something of its own, and not in evil land.</summary>
	private static bool IsFree(Patch patch)
		=> patch.PartOf(TileID.BlueDungeonBrick, TileID.GreenDungeonBrick, TileID.PinkDungeonBrick, TileID.LihzahrdBrick, TileID.LivingWood, TileID.SandstoneBrick, TileID.Hive, TileID.ShimmerBlock, TileID.GrayBrick, TileID.StoneSlab) < 0.004f
			&& patch.PartOf(TileID.CorruptGrass, TileID.Ebonstone, TileID.CrimsonGrass, TileID.Crimstone, TileID.Ebonsand, TileID.Crimsand, TileID.CorruptIce, TileID.FleshIce) < 0.02f && patch.Wet < 0.35f;

	private static Place BuildAt(Site<Patch> site, int part, bool isTown)
	{
		Settlement town = Raise((LandVillage)site.What.Land, site.What.Area, SeedOf(Main.ActiveWorldFileData.Seed) ^ (part * 1_000_003 + site.Middle * 7919), isTown, built.Count(other => other.Is(((LandVillage)site.What.Land).Tag)));
		built.Add(town);
		Place place = town.Settle();
		if (place != null)
		{
			Villages.Village.AddAltar(place);
			Villages.Village.AddBell(place);
		}
		Log($"{town.Key} at {town.Area}: {place?.Get<Population>().All.Count} people, {town.Missed} missed; {town.Form}");
		return place;
	}

	/// <summary>Builds a settlement, but nobody lives there until <see cref="Settlement.Settle"/>. The same seed on the same ground gives the same one.</summary>
	/// <param name="number">How many of this land there are already.</param>
	public static Settlement Raise(LandVillage land, Rectangle area, int seed, bool isTown, int number)
	{
		Job[] jobs = isTown ? new Job[] { ModContent.GetInstance<Mayor>(), ModContent.GetInstance<TaxCollector>(), ModContent.GetInstance<Baker>() }.Concat(land.Jobs).ToArray() : land.Jobs;
		var town = new Settlement($"WorldTravel/{land.Name}{number}", seed)
		{
			Name = $"Mods.WorldTravel.Places.{land.Name}{number % land.Names}",
			Tags = new HashSet<string> { "village", land.Tag, isTown ? "town" : "hamlet" },
			Rank = isTown ? ModContent.GetInstance<Town>() : ModContent.GetInstance<SmallVillage>(),
			Jobs = jobs,
			People = isTown ? TownPeople : VillagePeople,
		};
		var wanted = new List<string> { "gate", "store", "square", "board" };
		wanted.AddRange(land.Works);
		wanted.AddRange(Enumerable.Repeat("home", isTown ? TownHomes : VillageHomes));
		if (land is not Cave)
			wanted.AddRange(new[] { "lamp", "lamp", "plot", "trees", "trees", "trees" });
		if (isTown)
			wanted.AddRange(new[] { "hall", "landmark", "market", "oven", "lamp", "field", "trees", "trees" });
		wanted.Add("gate");

		var before = WorldGen._genRand;
		WorldGen._genRand = town.Random; // Everything that builds uses this one.
		try
		{
			Arrangement.For(town, area).Build(town, area, town.Plan(wanted));
		}
		finally
		{
			WorldGen._genRand = before;
		}
		return town;
	}
}
