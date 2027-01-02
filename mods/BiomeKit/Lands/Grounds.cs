using System;
using System.Collections.Generic;
using System.Linq;
using ActionKit.Game;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using PathKit.Game;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace BiomeKit.Lands;

/// <summary>An area that belongs to somebody.</summary>
public readonly record struct Claim(string Owner, Rectangle Area);

/// <summary>
/// Gives land to biomes, so that no two of them get the same. Everybody says first how much they need and where it could be; who has the fewest possibilities comes first.
/// Who gets nothing is named in the log with the reason. Only where the world is calculated.
/// </summary>
public sealed class Grounds : ModSystem
{
	private const int Edge = 42; // Tiles at the border of the world that nobody sees.
	private const int Pace = 60;

	private static readonly List<Claim> claims = new();
	private static readonly Dictionary<string, int> done = new(); // Key -> how many this world has got.
	private static readonly Dictionary<string, string> missing = new();
	private static readonly List<Func<IEnumerable<Claim>>> keepers = new();
	private static List<Claim> kept = new();
	private static uint keptAt;
	private static bool isOld;

	/// <summary>All areas that belong to a biome or to another mod.</summary>
	public static IReadOnlyList<Claim> Claims => claims;

	/// <summary>Biomes that found no place in this world, and why.</summary>
	public static IReadOnlyDictionary<string, string> Missing => missing;

	/// <summary>Names areas that biomes must not touch, now and later. Asked every ten seconds.</summary>
	public static void Keep(Func<IEnumerable<Claim>> areas) => keepers.Add(areas);

	/// <summary>For who builds something without a biome. Always possible, even when it is not free.</summary>
	public static void Take(string owner, Rectangle area) => claims.Add(new Claim(owner, area));

	/// <summary>Gives back everything that this owner has.</summary>
	public static void Release(string owner) => claims.RemoveAll(claim => claim.Owner == owner);

	private static List<Claim> Kept()
	{
		if (keptAt == 0 || Main.GameUpdateCount - keptAt >= 600)
			(kept, keptAt) = (keepers.SelectMany(keeper => keeper()).ToList(), Math.Max(1, Main.GameUpdateCount));
		return kept;
	}

	/// <summary>Whether this tile is in a village or another kept area.</summary>
	public static bool IsKept(int x, int y)
	{
		foreach (Claim claim in Kept())
		{
			if (claim.Area.Contains(x, y))
				return true;
		}
		return false;
	}

	/// <summary>Whether this tile is only land, or nothing: no building, no chest, no treasure, and nothing that stands on it.</summary>
	public static bool IsLand(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		if (tile.HasTile && !Nature.Is(tile.TileType) || Main.wallHouse[tile.WallType] && !WorldGen.gen || Main.wallDungeon[tile.WallType] || tile.WallType == WallID.LihzahrdBrickUnsafe)
			return false;
		if (Built.IsFromPlayer(x, y))
			return false;
		return !IsBelowSomething(x, y);
	}

	/// <summary>Whether a chest, an altar or the like stands on this tile.</summary>
	internal static bool IsBelowSomething(int x, int y) => Main.tile[x, y - 1] is { HasTile: true } above && !Nature.Is(above.TileType) && Main.tileFrameImportant[above.TileType];

	/// <summary>Null when the area is free, or else the reason why not.</summary>
	public static string Obstacle(Rectangle area, int margin = 0)
	{
		Rectangle wide = area;
		wide.Inflate(margin, margin);
		if (wide.Left < Edge || wide.Top < Edge || wide.Right > Main.maxTilesX - Edge || wide.Bottom > Main.maxTilesY - Edge)
			return "the edge of the world";
		foreach (Claim claim in claims)
		{
			if (claim.Area.Intersects(wide))
				return claim.Owner;
		}
		foreach (Claim claim in Kept())
		{
			if (claim.Area.Intersects(wide))
				return claim.Owner;
		}
		if (WorldGen.gen && GenVars.structures?.CanPlace(area, margin) == false)
			return "a structure of the game";
		if (!WorldGen.gen && (wide.Contains(Main.spawnTileX, Main.spawnTileY) || Main.npc.Any(npc => npc.active && npc.townNPC && !npc.homeless && wide.Contains(npc.homeTileX, npc.homeTileY))))
			return "a home";
		int built = 0, all = 0;
		for (int x = wide.Left; x < wide.Right; x += 2)
		{
			for (int y = wide.Top + x / 2 % 2; y < wide.Bottom; y += 2)
			{
				Tile tile = Main.tile[x, y];
				all++;
				if (Main.wallDungeon[tile.WallType] || tile.HasTile && Main.tileDungeon[tile.TileType])
					return "the dungeon";
				if (tile.WallType == WallID.LihzahrdBrickUnsafe)
					return "the temple";
				if (!WorldGen.gen && (Main.wallHouse[tile.WallType] || Built.IsFromPlayer(x, y)))
					built++;
			}
		}
		return built * 100 > all ? "buildings" : null; // A few loose tiles are left standing, see Plot.
	}

	/// <summary>Makes a biome now, near this tile. For <see cref="Arrival.ByHand"/>, but it works for every biome that has an origin.</summary>
	/// <returns>Null when it worked, or else the reason why not.</returns>
	public static string Raise(Biome biome, Point at)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return "only where the world is calculated";
		if (biome.Origin is not Origin origin)
			return "it has no origin";
		var area = new Rectangle(at.X - origin.Width / 2, at.Y - origin.Height / 2, origin.Width, origin.Height);
		if (Obstacle(area, 0) is string reason)
			return reason;
		Make(biome, area, new UnifiedRandom(Main.rand.Next()));
		return null;
	}

	private static void Make(Biome biome, Rectangle area, UnifiedRandom random)
	{
		claims.Add(new Claim(biome.Key, area));
		if (WorldGen.gen)
			GenVars.structures?.AddProtectedStructure(area);
		done[biome.Key] = done.GetValueOrDefault(biome.Key) + 1;
		missing.Remove(biome.Key);
		var plot = new Plot(biome, area, random);
		if (biome.Origin.Build is Action<Plot> build)
			build(plot);
		else
			Growths.Of(biome).Begin(area);
		plot.Finish();
		biome.OnArrive(area);
		Ecology.Renew();
	}

	/// <summary>Finds room for all of these at once.</summary>
	internal static void Settle(IEnumerable<Biome> biomes, UnifiedRandom random)
	{
		var waiting = new List<(Biome Biome, List<(Rectangle Area, float Score)> Areas)>();
		foreach (Biome biome in biomes)
		{
			var areas = new List<(Rectangle Area, float Score)>();
			var reasons = new Dictionary<string, int>();
			foreach (Point at in biome.Origin.Where(random))
			{
				var area = new Rectangle(at.X - biome.Origin.Width / 2, at.Y - biome.Origin.Height / 2, biome.Origin.Width, biome.Origin.Height);
				string reason = Obstacle(area, biome.Origin.Margin);
				float score = reason == null ? biome.Origin.Fits(new Site(area, Ecology.At(at))) : 0;
				if (score > 0)
					areas.Add((area, score));
				else
					reasons[reason ?? "land of another kind"] = reasons.GetValueOrDefault(reason ?? "land of another kind") + 1;
			}
			if (areas.Count == 0)
				Miss(biome, reasons.Count == 0 ? "there is no such place in this world" : "in the way: " + reasons.MaxBy(pair => pair.Value).Key);
			else
				waiting.Add((biome, areas.OrderByDescending(area => area.Score).ToList()));
		}
		foreach ((Biome biome, List<(Rectangle Area, float Score)> areas) in waiting.OrderBy(one => one.Areas.Count / (float)one.Biome.Origin.Count))
		{
			string last = null;
			int made = done.GetValueOrDefault(biome.Key);
			foreach ((Rectangle area, _) in areas)
			{
				if (made >= biome.Origin.Count)
					break;
				string now = Obstacle(area, biome.Origin.Margin); // Somebody may have been faster.
				last = now ?? last;
				if (now != null)
					continue;
				Make(biome, area, random);
				made++;
			}
			if (made < biome.Origin.Count)
				Miss(biome, $"{made} of {biome.Origin.Count}, in the way: {last ?? "nothing else fits"}");
		}
	}

	private static void Miss(Biome biome, string reason)
	{
		missing[biome.Key] = reason;
		ModContent.GetInstance<BiomeKit>().Logger.Warn($"{biome.Key} found no place in this world. {reason}");
	}

	private static IEnumerable<Biome> Those<T>() where T : Arrival => BiomeContent.All<Biome>().Cast<Biome>().Where(biome => biome.Origin?.When is T);

	public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
	{
		if (!Those<Arrival.AtCreation>().Any())
			return; // Worlds stay exactly as they are without us.
		int last = tasks.FindIndex(task => task.Name == "Final Cleanup");
		tasks.Insert(last < 0 ? tasks.Count : last, new PassLegacy("BiomeKit: Biomes", (progress, _) =>
		{
			progress.Message = Terraria.Localization.Language.GetTextValue("Mods.BiomeKit.Making");
			Ecology.Renew();
			Settle(Those<Arrival.AtCreation>(), WorldGen.genRand);
		}));
	}

	public override void PostUpdateWorld()
	{
		if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % Pace != 0 || IsSubworld())
			return;
		if (isOld)
		{
			isOld = false;
			if (BiomeRules.Now.AddToOldWorlds)
				Settle(Those<Arrival.AtCreation>().Where(biome => !done.ContainsKey(biome.Key)).ToList(), new UnifiedRandom(Main.ActiveWorldFileData.Seed));
		}
		List<Biome> first = null;
		foreach (Biome biome in Those<Arrival>())
		{
			if (biome.Origin.When is Arrival.WhenFirst once && !done.ContainsKey(biome.Key) && !missing.ContainsKey(biome.Key) && once.Condition())
				(first ??= new()).Add(biome);
			if (biome.Origin.When is not Arrival.Meanwhile during)
				continue;
			bool isOn = during.Condition(), isThere = claims.Any(claim => claim.Owner == biome.Key);
			if (isOn && !isThere && !missing.ContainsKey(biome.Key))
			{
				done.Remove(biome.Key); // Each time anew.
				(first ??= new()).Add(biome);
			}
			else if (!isOn)
			{
				missing.Remove(biome.Key); // It may try again next time.
				if (isThere && Growths.Of(biome).Count == 0)
					Release(biome.Key);
			}
		}
		if (first != null)
			Settle(first, new UnifiedRandom(Main.rand.Next()));
	}

	/// <summary>Worlds of other mods decide themselves what is in them.</summary>
	private static bool IsSubworld() => ModLoader.TryGetMod("SubworldLibrary", out Mod library) && library.Call("AnyActive") is true;

	public override void PostSetupContent()
	{
		if (ModLoader.TryGetMod("PlaceKit", out Mod places))
			Keep(() => Villages(places));
		foreach (Biome biome in BiomeContent.All<Biome>().Cast<Biome>())
		{
			foreach (int type in biome.Spread?.Turns.Values ?? Array.Empty<int>())
				Nature.Add(type);
			if (biome.Origin is not Origin origin)
				continue;
			if (origin.Width <= 0 || origin.Height <= 0 || origin.Count <= 0)
				throw new ArgumentException($"{biome.Key}: the size and the number of an origin must be more than 0.");
			if (origin.Build == null && biome.Spread == null)
				throw new ArgumentException($"{biome.Key}: an origin needs a {nameof(Origin.Build)} or a {nameof(Biome.Spread)}, otherwise nothing would be there.");
			if (origin.When is Arrival.Meanwhile && (biome.Spread is not { FadesPerMinute: > 0 } || origin.Build != null))
				throw new ArgumentException($"{biome.Key}: what comes only for a while needs a spread with {nameof(Spread.FadesPerMinute)} and no {nameof(Origin.Build)}, otherwise it would stay.");
		}
	}

	private static IEnumerable<Claim> Villages(Mod places)
	{
		foreach (string key in places.Call("Places") as string[] ?? Array.Empty<string>())
		{
			if (places.Call("PlaceInfo", key) is Dictionary<string, object> info && info.GetValueOrDefault("area") is Rectangle area)
				yield return new Claim(info.GetValueOrDefault("name") as string ?? key, area);
		}
	}

	public override void ClearWorld()
	{
		claims.Clear();
		done.Clear();
		missing.Clear();
		(keptAt, isOld) = (0, true);
	}

	public override void PostWorldGen()
	{
		isOld = false;
		foreach (Biome biome in Those<Arrival.AtCreation>())
			done.TryAdd(biome.Key, 0); // It was asked. A world without room is not asked again.
	}

	public override void SaveWorldData(TagCompound tag)
	{
		if (claims.Count > 0)
			tag["claims"] = claims.Select(claim => new TagCompound { ["owner"] = claim.Owner, ["area"] = claim.Area }).ToList();
		if (done.Count > 0)
			tag["done"] = done.Select(pair => new TagCompound { ["biome"] = pair.Key, ["count"] = pair.Value }).ToList();
		if (missing.Count > 0)
			tag["missing"] = missing.Select(pair => new TagCompound { ["biome"] = pair.Key, ["reason"] = pair.Value }).ToList();
	}

	public override void LoadWorldData(TagCompound tag)
	{
		// Also of biomes whose mod is missing now: their land is still there.
		claims.AddRange(tag.GetList<TagCompound>("claims").Select(one => new Claim(one.GetString("owner"), one.Get<Rectangle>("area"))));
		foreach (TagCompound one in tag.GetList<TagCompound>("done"))
			done[one.GetString("biome")] = one.GetInt("count");
		foreach (TagCompound one in tag.GetList<TagCompound>("missing"))
		{
			if (BiomeContent.Find<Biome>(one.GetString("biome"))?.Origin?.When is Arrival.AtCreation) // The others may try again.
				missing[one.GetString("biome")] = one.GetString("reason");
		}
	}

	public override void Unload()
	{
		ClearWorld();
		keepers.Clear();
		kept = new();
	}
}
