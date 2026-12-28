using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Core;
using PathKit.Game;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Settling;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WorldKit.Lands;
using WorldKit.Segments;
using WorldTravel.Lands;
using Field = PathKit.Core.Field;
using Spot = PlaceKit.Places.Spot;
using Step = PathKit.Core.Spot;

namespace VillageProbe;

/// <summary>Looks at the villages in all kinds of land once a player is there. Writes to $LANDS/report.txt, and each village as tiles for a picture. Only with LANDS set.</summary>
public class LandVillages : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("LANDS");

	private readonly List<string> lines = new();
	private int time;

	private void Say(string number, string what, double value, double limit = 0) => lines.Add(FormattableString.Invariant($"check\t{number}\t{what}\t{value}\t{limit}\t"));
	private void Tell(string what, object value) => lines.Add($"info\t{what}\t{value}");

	public override void PostUpdateEverything()
	{
		if (Folder == null || !SubworldSystem.IsActive<WideLands>() || !Main.player.Any(player => player.active) || ++time != 120)
			return;
		try
		{
			Look();
		}
		catch (Exception error)
		{
			Say("I6", "error in the probe: " + error.ToString().ReplaceLineEndings(" "), 1);
		}
		File.WriteAllLines(Folder + "/report.new", lines);
		File.Move(Folder + "/report.new", Folder + "/report.txt", true);
	}

	private void Look()
	{
		List<Place> all = Atlas.All.Where(place => place.Is("village")).OrderBy(place => place.Area.X).ToList();
		File.WriteAllLines(Folder + "/names.txt", Enumerable.Range(0, TileLoader.TileCount).Select(type => $"{type} {(type < TileID.Count ? TileID.Search.GetName(type) : TileLoader.GetTile(type).Texture)} {(Main.tileSolid[type] ? 1 : 0)}"));
		foreach (Segment part in LongMap.Segments)
			LookAtPart(part, all.Where(place => LongMap.At(place.Area.Center.X)?.Left == part.Left).ToList());
		Say("I19", "kinds of land without a village anywhere: " + string.Join(" ", LandVillage.All.Where(land => !all.Any(place => place.Is(land.Tag))).Select(land => land.Tag)), LandVillage.All.Count(land => !all.Any(place => place.Is(land.Tag))));
		Say("I7", "villages that look like another one", LandBuilder.Built.Count - LandBuilder.Built.Select(town => town.Form).Distinct().Count());
		Say("I7", "ways to arrange a village that are missing of 5", Math.Max(0, 5 - LandBuilder.Built.Select(town => town.How).Distinct().Count()));
		Say("I6", "villages on top of each other", all.Count(one => all.Any(other => other != one && other.Area.Intersects(one.Area))));
		Say("U8", "villages without a name of their own", all.Count - all.Select(place => place.DisplayName).Where(name => !name.Contains("Mods.")).Distinct().Count());
		for (int i = 0; i < all.Count; i++)
			LookAtPlace(all[i], LandBuilder.Built.First(town => town.Key == all[i].Key), i);
		Again();
	}

	private void LookAtPart(Segment part, List<Place> here)
	{
		Tell($"part {part.Left}", string.Join(", ", here.Select(place => $"{place.Key.Split('/')[1]} {place.Area.Center.X - part.Left}{(place.Is("town") ? " (town)" : "")}")));
		int[] middles = here.Select(place => place.Area.Center.X).ToArray();
		int sea = WorldGen.beachDistance, pieces = 6;
		float step = (part.Width - 2 * sea) / (float)pieces;
		Say("I20", $"pieces of part {part.Left} without a village", Enumerable.Range(0, pieces).Count(i => !middles.Any(x => x >= part.Left + sea + (i - 0.3f) * step && x <= part.Left + sea + (i + 1.3f) * step)));
		double mean = here.Count < 2 ? 0 : (middles[^1] - middles[0]) / (double)(here.Count - 1);
		Say("I20", $"villages of part {part.Left} closer than half of the mean {mean:0}", middles.Zip(middles.Skip(1), (a, b) => b - a).Count(apart => apart < mean / 2));
		Realm[] realms = here.Select(RealmAtlas.Of).Distinct().ToArray();
		Say("I3", $"villages of part {part.Left} without the realm of the others", realms.Length == 1 && realms[0] != null ? 0 : 1);
		Say("I1", $"part {part.Left} without a town as its capital", here.Count(place => place.Is("town") && RealmAtlas.Of(place)?.Capital == place.Address) == 1 ? 0 : 1);
	}

	private void LookAtPlace(Place place, Settlement town, int number)
	{
		Rectangle area = place.Area;
		IReadOnlyList<Persona> people = place.Get<Population>().All;
		string name = place.Key.Split('/')[1];
		Tell(name, $"{town.How} {area}, {people.Count} people, spots {string.Join(" ", place.Spots.GroupBy(spot => spot.Kind).Select(kind => $"{kind.Key} {kind.Count()}"))}");
		Tell(name + " form", town.Form);
		Say("I6", $"{name}: things without a place", town.Missed);
		Say("I2", $"{name}: fewer people than wanted", Math.Max(0, (place.Is("town") ? 21 : 6) - people.Count));
		Say("U4", $"{name}: people without a bed of their own", people.Count(who => who.Bed < 0));
		Say("U6", $"{name}: people without work here: {string.Join(" ", people.Where(who => !place.SpotsOf(who.Job.Spot).Any()).Select(who => who.Job.Name).Distinct())}", people.Count(who => !place.SpotsOf(who.Job.Spot).Any()));
		Say("D3", $"{name}: no storehouse", place.Get<PlaceKit.Orders.Storehouse>().Items.Any() ? 0 : 1);
		// The way of everybody to everything.
		Point start = place.SpotsOf("store").Concat(place.Spots).First().Tile;
		var ways = new Field(Paths.Ground, new Body(0, 3), new Step(start.X, start.Y));
		ways.Grow(300_000);
		Spot[] far = place.Spots.Where(spot => !Enumerable.Range(-2, 5).Any(i => Enumerable.Range(-1, 3).Any(j => ways.PriceFrom(new Step(spot.Tile.X + i, spot.Tile.Y + j)) != null))).ToArray();
		Say("I6", $"{name}: spots without a way from the storehouse: {string.Join(" ", far.Select(spot => $"{spot.Kind}({spot.Tile.X},{spot.Tile.Y})"))}", far.Length);
		LandVillage land = LandVillage.All.First(one => place.Is(one.Tag));
		int frames = 0;
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top; y < area.Bottom; y++)
				frames += Main.tile[x, y].HasTile && Main.tile[x, y].TileType == land.Style.Frame ? 1 : 0;
		}
		Say("I18", $"{name}: built of something else than its land has", frames > 60 ? 0 : 1);
		Dump(area, $"{number:00}-{name}");
	}

	/// <summary>The same seed on the same ground twice, and another seed.</summary>
	private void Again()
	{
		var site = new Rectangle(Main.maxTilesX / 2 - 900, 0, 260, 0);
		foreach (LandVillage land in new LandVillage[] { ModContent.GetInstance<Plain>(), ModContent.GetInstance<Mountain>(), ModContent.GetInstance<Jungle>(), ModContent.GetInstance<Cave>() })
		{
			var area = new Rectangle(site.X, land is Cave ? 600 : 100, site.Width, land is Cave ? 100 : 500);
			ulong[] marks = new[] { 5, 5, 6 }.Select(seed => Try(land, area, seed)).ToArray();
			Say("I8", $"{land.Name}: another village from the same seed", marks[0] == marks[1] ? 0 : 1);
			Say("I7", $"{land.Name}: the same village from another seed", marks[0] != marks[2] ? 0 : 1);
		}
	}

	private static ulong Try(LandVillage land, Rectangle area, int seed)
	{
		var whole = new Rectangle(area.X - 200, area.Y - 50, area.Width + 400, area.Height + 100);
		var before = new (TileTypeData, WallTypeData, TileWallWireStateData, LiquidData)[whole.Width, whole.Height];
		for (int x = 0; x < whole.Width; x++)
		{
			for (int y = 0; y < whole.Height; y++)
			{
				Tile tile = Main.tile[whole.X + x, whole.Y + y];
				before[x, y] = (tile.Get<TileTypeData>(), tile.Get<WallTypeData>(), tile.Get<TileWallWireStateData>(), tile.Get<LiquidData>());
			}
		}
		var chests = Main.chest.ToArray();
		var signs = Main.sign.ToArray();
		LandBuilder.Raise(land, area, seed, false, 0);
		ulong mark = 14695981039346656037;
		for (int x = 0; x < whole.Width; x++)
		{
			for (int y = 0; y < whole.Height; y++)
			{
				Tile tile = Main.tile[whole.X + x, whole.Y + y];
				mark = (mark ^ (uint)(tile.HasTile ? tile.TileType + 1 : 0) ^ (ulong)tile.WallType << 16) * 1099511628211;
				(tile.Get<TileTypeData>(), tile.Get<WallTypeData>(), tile.Get<TileWallWireStateData>(), tile.Get<LiquidData>()) = before[x, y];
			}
		}
		chests.CopyTo(Main.chest, 0);
		signs.CopyTo(Main.sign, 0);
		return mark;
	}

	/// <summary>Width and height, then type, wall, frames, wall frames, liquid and shape of each tile.</summary>
	private static void Dump(Rectangle area, string name)
	{
		area.Inflate(12, 14);
		using var writer = new BinaryWriter(File.Create($"{Folder}/{name}.bin"));
		writer.Write(area.Width);
		writer.Write(area.Height);
		for (int y = area.Top; y < area.Bottom; y++)
		{
			for (int x = area.Left; x < area.Right; x++)
			{
				Tile tile = Main.tile[x, y];
				foreach (int value in new[] { tile.HasTile ? tile.TileType : -1, tile.WallType, tile.TileFrameX, tile.TileFrameY, tile.WallFrameX, tile.WallFrameY, tile.LiquidAmount > 0 ? 1 + tile.LiquidType : 0, (tile.IsHalfBlock ? 5 : (int)tile.Slope) + 16 * tile.TileColor })
					writer.Write((short)value);
			}
		}
	}
}
