using System;
using System.Collections.Generic;
using System.Linq;
using ActionKit.Game;
using BiomeKit;
using BiomeKit.Biomes;
using BiomeKit.Lands;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;

namespace BiomeProbe;

/// <summary>Comes with new worlds, in the caverns.</summary>
public class Hollow : Biome
{
	protected override Trait MakeTrait() => Trait.Tiles(300, 0, TileID.Glass);
	protected override Origin MakeOrigin() => new(120, 60) { Count = 3, Where = Spots.Rows(() => Main.rockLayer + 40, () => Main.UnderworldLayer - 60), Build = Make };

	public static void Make(Plot plot)
	{
		for (int x = plot.Area.Left; x < plot.Area.Right; x++)
		{
			for (int y = plot.Area.Top; y < plot.Area.Bottom; y++)
			{
				if (y % 4 == 0)
					plot.Place(x, y, TileID.Glass);
				else
					plot.Dig(x, y);
			}
		}
	}
}

/// <summary>Wants the same places.</summary>
public class SecondHollow : Hollow;

/// <summary>Needs more room than any world has.</summary>
public class TooLarge : Biome
{
	protected override Trait MakeTrait() => Trait.When(_ => false);
	protected override Origin MakeOrigin() => new(99999, 60) { Build = _ => { } };
}

/// <summary>Land of its own between two biomes.</summary>
public class Steppe : Between
{
	public override Biome First => VanillaBiomes.Snow;
	public override Biome Second => VanillaBiomes.Forest;
	protected override Origin MakeOrigin() => new(60, 30) { Where = Spots.Between(() => First, () => Second), Margin = 0, Build = plot =>
	{
		for (int x = plot.Area.Left; x < plot.Area.Right; x++)
			plot.Place(x, plot.Area.Center.Y, TileID.ClayBlock);
	} };
}

/// <summary>Made by players, with a limit.</summary>
public class Blight : Biome
{
	public static bool MayGrow = true;
	protected override Trait MakeTrait() => Trait.Tiles(50, 0, TileID.Ash);
	protected override Origin MakeOrigin() => new(40, 40) { When = Arrival.ByHand };
	protected override Spread MakeSpread() => new(300, 3000, new Dictionary<int, int> { [TileID.Dirt] = TileID.Ash, [TileID.Stone] = TileID.Obsidian }) { FadesPerMinute = 3000, While = () => MayGrow };
}

/// <summary>Only while something happens.</summary>
public class Visit : Biome
{
	public static bool IsOn;
	protected override Trait MakeTrait() => Trait.Tiles(10, 0, TileID.Slush);
	protected override Origin MakeOrigin() => new(30, 30) { When = Arrival.During(() => IsOn), Where = _ => new[] { Settling.Ground.Center } };
	protected override Spread MakeSpread() => new(100, 3000, new Dictionary<int, int> { [TileID.Dirt] = TileID.Slush }) { FadesPerMinute = 6000 };
}

/// <summary>After something has happened for the first time.</summary>
public class Aftermath : Biome
{
	public static bool IsTrue;
	public static int Arrived;
	protected override Trait MakeTrait() => Trait.When(_ => false);
	protected override Origin MakeOrigin() => new(20, 20) { When = Arrival.Once(() => IsTrue), Where = _ => new[] { Settling.Ground.Center }, Build = _ => { } };
	public override void OnArrive(Rectangle area) => Arrived++;
}

public static class Settling
{
	/// <summary>Dirt in the sky, where the parts of this test do not disturb anybody.</summary>
	public static Rectangle Ground;

	private static void Fresh(int type = TileID.Dirt)
	{
		Ground = Probe.Clear(Main.maxTilesX / 2 + 300, 60, 120, 120);
		Probe.Fill(Ground, type);
	}

	private static int Count(Rectangle area, int type)
	{
		int count = 0;
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top; y < area.Bottom; y++)
				count += Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type ? 1 : 0;
		}
		return count;
	}

	private static string Refusal(Action action)
	{
		try
		{
			action();
			return null;
		}
		catch (ArgumentException error)
		{
			return error.Message;
		}
	}

	private static void CheckClaims(string requirement)
	{
		Claim[] all = Grounds.Claims.ToArray();
		int overlapping = 0;
		for (int i = 0; i < all.Length; i++)
		{
			for (int j = i + 1; j < all.Length; j++)
				overlapping += all[i].Area.Intersects(all[j].Area) ? 1 : 0;
		}
		Probe.Check(requirement, "pairs of areas that overlap", overlapping);
		int bricks = 0;
		foreach (Claim claim in all)
		{
			for (int x = claim.Area.Left; x < claim.Area.Right; x++)
			{
				for (int y = claim.Area.Top; y < claim.Area.Bottom; y++)
					bricks += Main.tileDungeon[Main.tile[x, y].TileType] && Main.tile[x, y].HasTile || Main.tile[x, y].WallType == WallID.LihzahrdBrickUnsafe ? 1 : 0;
			}
		}
		Probe.Check(requirement, "tiles of the dungeon or the temple in them", bricks);
		Biome hollow = ModContent.GetInstance<Hollow>(), second = ModContent.GetInstance<SecondHollow>();
		Probe.Is(requirement, "both that want the same get as many as they asked for", all.Count(claim => claim.Owner == hollow.Key) == 3 && all.Count(claim => claim.Owner == second.Key) == 3);
		Probe.Is(requirement, "who finds no room is named with the reason", Grounds.Missing.TryGetValue("BiomeProbe/TooLarge", out string reason) && reason.Contains("edge"));
		Probe.Is(requirement, "the biome is really there", all.Where(claim => claim.Owner == hollow.Key).All(claim => Ecology.At(claim.Area.Center).In(hollow)));
	}

	/// <summary>In a world that was made with these biomes.</summary>
	public static IEnumerable<int> Created()
	{
		Probe.Say("new world: " + string.Join(", ", Grounds.Claims.Select(claim => $"{claim.Owner.Split('/')[1]} {claim.Area.Center}")));
		CheckClaims("BI6");
		Probe.Is("BI5", "made together with the world", Grounds.Claims.Count >= 6);
		Probe.Is("BI13", "land of its own between two biomes", Grounds.Claims.Any(claim => claim.Owner == "BiomeProbe/Steppe") || Grounds.Missing.ContainsKey("BiomeProbe/Steppe"));

		// A real village of PlaceKit, which BiomeKit only knows by Mod.Call.
		System.Reflection.Assembly places = ModLoader.GetMod("PlaceKit").Code;
		Fresh();
		object village = Activator.CreateInstance(places.GetType("PlaceKit.Places.Place"), "BiomeProbe/village");
		village.GetType().GetProperty("Area").SetValue(village, new Rectangle(Ground.Center.X + 8, Ground.Top, 30, Ground.Height));
		village.GetType().GetProperty("Name").SetValue(village, "Mill");
		places.GetType("PlaceKit.Places.Atlas").GetMethod("Add").Invoke(null, new[] { village });
		typeof(Grounds).GetField("keptAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, 0u);
		Biome blight = ModContent.GetInstance<Blight>();
		Probe.Is("BI6", "a biome does not come into a village", Grounds.Raise(blight, Ground.Center) == "Mill");
		Growths.Of(blight).Begin(new Rectangle(Ground.Center.X - 10, Ground.Center.Y - 10, 20, 20));
		for (int i = 0; i < 60; i++)
			Growths.Of(blight).Pass(0.01f);
		Probe.Is("BI7", "nor does it spread into one", Growths.Of(blight).Count == 300 && Count(new Rectangle(Ground.Center.X + 8, Ground.Top, 30, Ground.Height), TileID.Ash) == 0);
		yield break;
	}

	public static IEnumerable<int> Run()
	{
		// BI17: an old world stays as it is until the host allows it.
		Probe.Check("BI17", "areas taken in an old world by itself", Grounds.Claims.Count);
		Point house = new(Main.maxTilesX / 2 - 200, (int)Main.rockLayer + 150);
		for (int i = 0; i < 400; i++) // Somebody has built a lot down there.
		{
			Main.tile[house.X + i % 20, house.Y + i / 20].ResetToType(TileID.WoodBlock);
			Built.Note(house.X + i % 20, house.Y + i / 20);
		}
		bool IsGone(Chest chest) => chest != null && !Main.tileContainer[Main.tile[chest.x, chest.y].TileType];
		int goneBefore = Main.chest.Count(IsGone);
		BiomeRules.Now.AddToOldWorlds = true;
		typeof(Grounds).GetField("isOld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, true);
		yield return 61;
		BiomeRules.Now.AddToOldWorlds = false;
		CheckClaims("BI17");
		Probe.Check("BI17", "blocks of a player that are missing", 400 - Count(new Rectangle(house.X, house.Y, 20, 20), TileID.WoodBlock));
		Probe.Check("BI17", "treasures that are missing", Main.chest.Count(IsGone) - goneBefore);
		for (int i = 0; i < 400; i++)
			Built.Forget(house.X + i % 20, house.Y + i / 20);

		// BI6: kept places and claims of other mods.
		Fresh();
		Biome blight = ModContent.GetInstance<Blight>();
		Rectangle village = new(Ground.Center.X - 5, Ground.Center.Y - 5, 10, 10);
		bool isOpen = false;
		Grounds.Keep(() => isOpen ? Array.Empty<Claim>() : new[] { new Claim("a village", village) });
		typeof(Grounds).GetField("keptAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, 0u);
		Probe.Is("BI6", "not in a village, and the reason says so", Grounds.Raise(blight, Ground.Center) == "a village");
		isOpen = true;
		typeof(Grounds).GetField("keptAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, 0u);
		Mod kit = ModLoader.GetMod("BiomeKit");
		bool first = kit.Call("Claim", "OtherMod", village) is true, again = kit.Call("Claim", "Another", village) is true;
		Probe.Is("BI6", "another mod can take land by Mod.Call, but only once", first && !again && Grounds.Raise(blight, Ground.Center) == "OtherMod");
		Grounds.Release("OtherMod");

		// BI5, BI7: made by hand, with a limit, without touching what is built.
		for (int y = Ground.Center.Y - 4; y < Ground.Center.Y + 4; y++)
			Built.Note(Ground.Center.X + 6, y); // A wall by a player.
		Probe.Is("BI5", "a player can make one", Grounds.Raise(blight, Ground.Center) == null && Growths.Of(blight).Count == 20);
		Growth growth = Growths.Of(blight);
		int most = 0;
		for (int i = 0; i < 60; i++)
		{
			growth.Pass(0.01f);
			most = Math.Max(most, growth.Count);
		}
		Probe.Check("BI7", "tiles above the limit", Math.Max(0, most - 300));
		Probe.Check("BI7", "tiles missing to the limit", 300 - most);
		Probe.Check("BI7", "difference between what is counted and what is there", Math.Abs(growth.Count - Count(Ground, TileID.Ash)));
		Probe.Check("BI7", "tiles by a player that were changed", Enumerable.Range(Ground.Center.Y - 4, 8).Count(y => Main.tile[Ground.Center.X + 6, y].TileType != TileID.Dirt));
		Probe.Is("BI5", "and it is a biome now", Ecology.At(Ground.Center).In(blight));

		// BI17: saved and opened again, also when a mod is missing.
		var tag = new TagCompound();
		ModContent.GetInstance<Growths>().SaveWorldData(tag);
		ModContent.GetInstance<Grounds>().SaveWorldData(tag);
		tag.GetList<TagCompound>("claims")[0]["owner"] = "GoneMod/Lake";
		var gone = new TagCompound { ["biome"] = "GoneMod/Lake", ["width"] = Main.maxTilesX, ["names"] = new List<string> { "GoneMod/Mud" }, ["tiles"] = new byte[] { 5, 0 } };
		tag["spread"] = tag.GetList<TagCompound>("spread").Append(gone).ToList();
		var stream = new System.IO.MemoryStream();
		TagIO.ToStream(tag, stream);
		stream.Position = 0;
		TagCompound read = TagIO.FromStream(stream);
		int claims = Grounds.Claims.Count;
		ModContent.GetInstance<Growths>().ClearWorld();
		ModContent.GetInstance<Grounds>().ClearWorld();
		ModContent.GetInstance<Growths>().LoadWorldData(read);
		ModContent.GetInstance<Grounds>().LoadWorldData(read);
		typeof(Grounds).GetField("isOld", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, false);
		growth = Growths.Of(blight);
		var saved = new TagCompound();
		ModContent.GetInstance<Growths>().SaveWorldData(saved);
		Probe.Is("BI17", "the same after saving and opening, also what belongs to a missing mod", growth.Count == 300 && Grounds.Claims.Count == claims && Grounds.Claims.Any(claim => claim.Owner == "GoneMod/Lake") && saved.GetList<TagCompound>("spread").Any(one => one.GetString("biome") == "GoneMod/Lake"));
		Probe.Check("BI17", "bytes for 300 tiles of it", read.GetList<TagCompound>("spread")[0].GetByteArray("tiles").Length, 1000);

		// Dug away, and faded.
		(int x, int y) dug = Enumerable.Range(Ground.Left, Ground.Width).SelectMany(x => Enumerable.Range(Ground.Top, Ground.Height).Select(y => (x, y))).First(at => Main.tile[at.x, at.y].TileType == TileID.Ash);
		WorldGen.KillTile(dug.x, dug.y, noItem: true);
		Probe.Check("BI7", "a tile that was dug away does not count", Math.Abs(growth.Count - 299));
		Blight.MayGrow = false;
		for (int i = 0; i < 60; i++)
			growth.Pass(0.01f);
		Blight.MayGrow = true;
		Probe.Is("BI7", "it fades, and everything is as it was before", growth.Count == 0 && Count(Ground, TileID.Ash) == 0 && Count(Ground, TileID.Dirt) == Ground.Width * Ground.Height - 1);

		// A ditch stops it.
		Probe.Clear(Ground.Center.X + 2, Ground.Top, 4, Ground.Height);
		growth.Begin(new Rectangle(Ground.Center.X - 10, Ground.Center.Y - 10, 8, 20));
		for (int i = 0; i < 60; i++)
			growth.Pass(0.01f);
		Probe.Check("BI7", "tiles on the other side of a ditch of 4", Count(new Rectangle(Ground.Center.X + 6, Ground.Top, 50, Ground.Height), TileID.Ash));
		Probe.Is("BI7", "but on this side it is at its limit", growth.Count == 300);
		double time = Probe.Time(1000, () => { growth.Begin(new Rectangle(Ground.Left, Ground.Top, 5, 5)); growth.Pass(0.1f / 60); });
		Probe.Check("BI18", "spreading for one second", time * 10, 1, "ms");

		// Without a limit it is refused.
		var turns = new Dictionary<int, int> { [TileID.Dirt] = TileID.Ash };
		Probe.Is("BI7", "without a limit, a speed or tiles it is refused", Refusal(() => new Spread(0, 10, turns)) != null && Refusal(() => new Spread(10, 0, turns)) != null && Refusal(() => new Spread(10, 10, new Dictionary<int, int>())) != null);

		// BI5: once, and for a while.
		for (int i = 0; i < 5; i++)
			Grounds.Release(blight.Key);
		Fresh();
		Aftermath.IsTrue = true;
		yield return 61;
		yield return 61;
		Probe.Check("BI5", "after the first time it comes exactly once", Math.Abs(Aftermath.Arrived - 1));
		Grounds.Release("BiomeProbe/Aftermath");
		Visit.IsOn = true;
		yield return 61;
		yield return 240;
		Growth visit = Growths.Of(ModContent.GetInstance<Visit>());
		int there = visit.Count;
		Visit.IsOn = false;
		yield return 240;
		Probe.Is("BI5", "it is there during an event", there == 100);
		Probe.Is("BI5", "and afterwards everything is as before", visit.Count == 0 && Count(Ground, TileID.Slush) == 0 && !Grounds.Claims.Any(claim => claim.Owner == "BiomeProbe/Visit"));
		Probe.Clear(Ground.X, Ground.Y, Ground.Width, Ground.Height);
		Ecology.Renew();
	}
}
