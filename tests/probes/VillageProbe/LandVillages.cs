using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Core;
using PathKit.Game;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Settling;
using PlaceKit.Sides;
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
		Say("V13", "villages without an altar " + string.Join(" ", all.Where(place => !place.Get<PlaceKit.Hearts.Heart>().IsStanding).Select(place => $"{place.Key} {place.Area} {string.Join(",", place.Spots.Select(spot => spot.Kind).Distinct())}")), all.Count(place => !place.Get<PlaceKit.Hearts.Heart>().IsStanding));
		Say("R13", "villages without a bell " + string.Join(" ", all.Where(place => !place.SpotsOf("bell").Any()).Select(place => place.Key)), all.Count(place => !place.SpotsOf("bell").Any()));
		Say("I19", "kinds of land without a village anywhere: " + string.Join(" ", LandVillage.All.Where(land => !all.Any(place => place.Is(land.Tag))).Select(land => land.Tag)), LandVillage.All.Count(land => !all.Any(place => place.Is(land.Tag))));
		Say("I7", "villages that look like another one", LandBuilder.Built.Count - LandBuilder.Built.Select(town => town.Form).Distinct().Count());
		Say("I7", "ways to arrange a village that are missing of 5", Math.Max(0, 5 - LandBuilder.Built.Select(town => town.How).Distinct().Count()));
		Say("I6", "villages on top of each other", all.Count(one => all.Any(other => other != one && other.Area.Intersects(one.Area))));
		Say("U8", "villages without a name of their own", all.Count - all.Select(place => place.DisplayName).Where(name => !name.Contains("Mods.")).Distinct().Count());
		for (int i = 0; i < all.Count; i++)
			LookAtPlace(all[i], LandBuilder.Built.First(town => town.Key == all[i].Key), i);
		LookAtKinds(all);
		Prepared.Look((number, what, value) => Say(number, what, Convert.ToInt32(value)));
		Neighbourhood(all);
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

	/// <summary>A room of this probe, as another mod would add it.</summary>
	public class Cellar : Template
	{
		public static int Asked;
		public override string Purpose => "probe cellar";
		public override bool IsRoom => true;

		public override Piece Plan(Settlement town)
		{
			Asked++;
			return new Piece(this, 9, "cellar", _ => { });
		}
	}

	private void LookAtKinds(List<Place> all)
	{
		Template[] kinds = PlaceContent.All<Template>().Cast<Template>().ToArray();
		var town = new Settlement("probe", 1) { Tags = { LandVillage.All.First().Tag } };
		Say("I5", "templates without a purpose or a size", kinds.Count(kind => string.IsNullOrEmpty(kind.Purpose) || kind is not Cellar && kind.Suits(town) > 0 && !(kind.Plan(town)?.Width > 0)));
		Say("I9", "a template of another mod is not used", town.Plan(new[] { "probe cellar" }).Count == 1 && Cellar.Asked > 0 ? 0 : 1);
		foreach (LandVillage land in LandVillage.All)
		{
			Place place = all.First(one => one.Is(land.Tag));
			Product any = PlaceContent.All<Job>().Cast<Job>().SelectMany(job => job.Products).First();
			float Yield(Job job) => ModContent.GetInstance<WorldTravel.Lands.Focus>().Yield(place, new Persona { Job = job }, any);
			Say("I21", $"{land.Name}: nobody makes more here, or everybody does", land.Focus.Length > 0 && land.Focus.All(job => Yield(job) > 1) && land.Jobs.Any(job => Yield(job) == 1) ? 0 : 1);
		}
	}

	/// <summary>Some weeks while nobody looks: do they need each other?</summary>
	private void Neighbourhood(List<Place> all)
	{
		const int days = 12;
		Player player = Main.player.First(one => one.active);
		Vector2 before = player.Bottom;
		var (seen, goods, wars, journeys) = (new HashSet<Order>(), new List<Caravan>(), new HashSet<Place>(), 0);
		var watch = System.Diagnostics.Stopwatch.StartNew();
		double longest = 0;
		(bool isDay, double time) = (Main.dayTime, Main.time);
		for (int second = 0; second < days * 1440; second++)
		{
			player.Bottom = new Vector2(60, 100) * 16;
			float hour = (6 + second / 60f) % 24;
			Main.dayTime = hour is >= 4.5f and < 19.5f;
			Main.time = (Main.dayTime ? hour - 4.5f : (hour + 24 - 19.5f) % 24) * 3600;
			foreach (Place place in all)
			{
				double start = watch.Elapsed.TotalMilliseconds;
				Atlas.UpdateSecond(place);
				longest = Math.Max(longest, watch.Elapsed.TotalMilliseconds - start);
				if (second % 20 != 0)
					continue;
				foreach (Order order in place.Get<PlaceKit.Orders.Board>().All.Where(order => order is Journey && seen.Add(order)))
				{
					journeys++;
					if (order is Caravan caravan)
						goods.Add(caravan);
				}
				if (place.Get<Wars>().IsAtWar)
					wars.Add(place);
			}
		}
		player.Bottom = before;
		(Main.dayTime, Main.time) = (isDay, time);
		string Land(Place place) => LandVillage.All.First(land => place.Is(land.Tag)).Name;
		foreach (var kind in goods.GroupBy(caravan => Land(caravan.Place)))
			Tell($"sold by {kind.Key}", string.Join(", ", kind.GroupBy(caravan => new Item(caravan.Item).Name).Select(item => $"{item.Key} {item.Count()} to {string.Join("/", item.Select(caravan => Atlas.Find(caravan.To)).Where(place => place != null).Select(Land).Distinct())}")));
		Tell("trade", $"{goods.Count} caravans and {journeys - goods.Count} other journeys in {days} days, {wars.Count} places at war at some time, bonds {string.Join(" ", all.SelectMany(place => place.Get<Bonds>().Known.Select(other => place.Get<Bonds>().With(other))).Order().Distinct())}, {watch.Elapsed.TotalSeconds:F1} s, longest step {longest:F1} ms, money {string.Join(" ", all.Select(place => place.Get<PlaceKit.Life.Market>().Money / 10000))} gold, hungry days {string.Join(" ", all.Select(place => place.Get<Trade>().DaysInNeed))}");
		Say("I22", "villages that never bought or sold anything", all.Count(place => !goods.Any(caravan => caravan.Place == place || caravan.To == place.Key)), all.Count / 10);
		Say("I22", "kinds of land that sell nothing to the others", LandVillage.All.Count(land => !goods.Any(caravan => Land(caravan.Place) == land.Name && Atlas.Find(caravan.To) is Place to && Land(to) != land.Name)), 1);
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
