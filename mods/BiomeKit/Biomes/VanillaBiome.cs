using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BiomeKit.Biomes;

/// <summary>
/// A biome of the game, so that it can be asked about and used like any other. It changes nothing.
/// Around a player the game decides whether it is there, and the trait only says how strong. Where nobody is, the trait decides, which comes close to the game.
/// </summary>
[Autoload(false)]
public sealed class VanillaBiome(string name, string text, Func<Trait> trait, Func<Player, bool> isIn) : Biome
{
	public override string Name => name;
	public override string Key => "Terraria/" + name;

	/// <summary>In the language files of the game.</summary>
	public string TextKey => text;

	public override LocalizedText DisplayName => Language.GetText(text);
	private protected override bool HasScene => false;

	private readonly Dictionary<int, bool> homes = new();

	/// <summary>The biomes of the game stay as they are until the host wants it.</summary>
	internal override bool HasHazards => BiomeRules.Now.VanillaHazards && Exposures.Count > 0;

	/// <summary>The bestiary knows who lives where.</summary>
	public override bool IsHome(NPC npc)
	{
		if (!homes.TryGetValue(npc.netID, out bool isHome))
			homes[npc.netID] = isHome = Main.BestiaryDB.FindEntryByNPCID(npc.netID)?.Info.Any(one => one is SpawnConditionBestiaryInfoElement place && IsPart(place.GetDisplayNameKey())) == true;
		return isHome;
	}

	/// <summary>Such as the underground of it, or one that evil has taken over.</summary>
	private bool IsPart(string key) => key == text || key.Contains(name) || name == "Snow" && key.EndsWith("Ice") || name == "Corruption" && key.Contains("Corrupt");

	protected override Trait MakeTrait() => trait();

	internal override float ValueAt(Spot spot)
	{
		float value = Trait.At(spot);
		if (spot.Player == null)
			return value;
		return isIn(spot.Player) ? Math.Max(value, Trait.Border) : Math.Min(value, Trait.Border - 2 * Slack);
	}
}

/// <summary>A biome of a mod that does not use BiomeKit. It is only known where a player is, and then always at full strength.</summary>
[Autoload(false)]
public sealed class ForeignBiome(ModBiome biome) : Biome
{
	public ModBiome Original => biome;

	public override string Name => biome.Name;
	public override string Key => biome.FullName;
	public override LocalizedText DisplayName => biome.DisplayName;
	private protected override bool HasScene => false;

	protected override Trait MakeTrait() => Trait.When(spot => spot.Player != null && biome.IsBiomeActive(spot.Player));
}

/// <summary>The biomes of the game. The limits come from the game itself, so they are right when other mods change them.</summary>
public static class VanillaBiomes
{
	public static Biome Snow => Find(nameof(Snow));
	public static Biome Desert => Find(nameof(Desert));
	public static Biome UndergroundDesert => Find(nameof(UndergroundDesert));
	public static Biome Jungle => Find(nameof(Jungle));
	public static Biome Mushroom => Find(nameof(Mushroom));
	public static Biome Corruption => Find(nameof(Corruption));
	public static Biome Crimson => Find(nameof(Crimson));
	public static Biome Hallow => Find(nameof(Hallow));
	public static Biome Meteor => Find(nameof(Meteor));
	public static Biome Aether => Find(nameof(Aether));
	public static Biome Graveyard => Find(nameof(Graveyard));
	public static Biome Ocean => Find(nameof(Ocean));
	public static Biome Dungeon => Find(nameof(Dungeon));
	public static Biome Temple => Find(nameof(Temple));
	public static Biome Granite => Find(nameof(Granite));
	public static Biome Marble => Find(nameof(Marble));
	public static Biome Hive => Find(nameof(Hive));
	public static Biome GemCave => Find(nameof(GemCave));
	public static Biome Sky => Find(nameof(Sky));
	public static Biome Surface => Find(nameof(Surface));
	public static Biome Underground => Find(nameof(Underground));
	public static Biome Caverns => Find(nameof(Caverns));
	public static Biome Underworld => Find(nameof(Underworld));
	public static Biome Forest => Find(nameof(Forest));

	private static readonly Dictionary<string, Biome> found = new();

	private static Biome Find(string name) => found.GetValueOrDefault(name);

	internal static IEnumerable<VanillaBiome> Make()
	{
		found.Clear();
		Trait below = Trait.Rows(() => Main.worldSurface, () => Main.maxTilesY);

		// The lists of tiles are only complete when all mods are loaded, so they are read later.
		// Good and evil work against each other.
		Add("Snow", "Bestiary_Biomes.Snow", () => Trait.Weighted(SceneMetrics.SnowTileThreshold, SceneMetrics.SnowTileMax, TileID.Sets.SnowBiome), player => player.ZoneSnow);
		Add("Desert", "Bestiary_Biomes.Desert", () => Trait.Weighted(SceneMetrics.DesertTileThreshold, 0, TileID.Sets.SandBiome) & !Trait.When(IsSea), player => player.ZoneDesert);
		Add("UndergroundDesert", "Bestiary_Biomes.UndergroundDesert", () => Trait.Weighted(SceneMetrics.DesertTileThreshold, 0, TileID.Sets.SandBiome) & below & Trait.Wall(wall => WallID.Sets.Conversion.Sandstone[wall] || WallID.Sets.Conversion.HardenedSand[wall]), player => player.ZoneUndergroundDesert);
		Add("Jungle", "Bestiary_Biomes.Jungle", () => Trait.Weighted(SceneMetrics.JungleTileThreshold, SceneMetrics.JungleTileMax, TileID.Sets.JungleBiome), player => player.ZoneJungle);
		Add("Mushroom", "Bestiary_Biomes.SurfaceMushroom", () => Trait.Weighted(SceneMetrics.MushroomTileThreshold, SceneMetrics.MushroomTileMax, TileID.Sets.MushroomBiome), player => player.ZoneGlowshroom);
		Add("Corruption", "Bestiary_Biomes.TheCorruption", () => Trait.Weighted(SceneMetrics.CorruptionTileThreshold, SceneMetrics.CorruptionTileMax, TileID.Sets.CorruptBiome, Against(TileID.Sets.HallowBiome)), player => player.ZoneCorrupt);
		Add("Crimson", "Bestiary_Biomes.Crimson", () => Trait.Weighted(SceneMetrics.CrimsonTileThreshold, SceneMetrics.CrimsonTileMax, TileID.Sets.CrimsonBiome, Against(TileID.Sets.HallowBiome)), player => player.ZoneCrimson);
		Add("Hallow", "Bestiary_Biomes.TheHallow", () => Trait.Weighted(SceneMetrics.HallowTileThreshold, SceneMetrics.HallowTileMax, TileID.Sets.HallowBiome, Against(TileID.Sets.CorruptBiome), Against(TileID.Sets.CrimsonBiome)), player => player.ZoneHallow);
		Add("Meteor", "Bestiary_Biomes.Meteor", () => Trait.Tiles(SceneMetrics.MeteorTileThreshold, 0, TileID.Meteorite), player => player.ZoneMeteor);
		Add("Aether", "Mods.BiomeKit.Biomes.Aether.DisplayName", () => Trait.Liquid(LiquidID.Shimmer, SceneMetrics.ShimmerTileThreshold, 0), player => player.ZoneShimmer);
		Add("Graveyard", "Bestiary_Biomes.Graveyard", () => Trait.Level(spot => Trait.Scale(spot.Count(TileID.Tombstones) - spot.Count(TileID.Sunflower) / 2, SceneMetrics.GraveyardTileThreshold, SceneMetrics.GraveyardTileMax)), player => player.ZoneGraveyard);
		Add("Ocean", "Bestiary_Biomes.Ocean", () => Trait.When(IsSea), player => player.ZoneBeach);
		Add("Dungeon", "Bestiary_Biomes.TheDungeon", () => Trait.Weighted(250, 0, TileID.Sets.DungeonBiome) & below & Trait.Wall(wall => Main.wallDungeon[wall]), player => player.ZoneDungeon);
		Add("Temple", "Bestiary_Biomes.TheTemple", () => Trait.Wall(wall => wall == WallID.LihzahrdBrickUnsafe), player => player.ZoneLihzhardTemple);
		Add("Granite", "Bestiary_Biomes.Granite", () => Trait.Wall(wall => wall is WallID.Granite or WallID.GraniteUnsafe), player => player.ZoneGranite);
		Add("Marble", "Bestiary_Biomes.Marble", () => Trait.Wall(wall => wall is WallID.Marble or WallID.MarbleUnsafe), player => player.ZoneMarble);
		Add("Hive", "Mods.BiomeKit.Biomes.Hive.DisplayName", () => Trait.Wall(wall => wall is WallID.Hive or WallID.HiveUnsafe), player => player.ZoneHive);
		Add("GemCave", "Mods.BiomeKit.Biomes.GemCave.DisplayName", () => Trait.Wall(wall => wall is >= WallID.AmethystUnsafe and <= WallID.DiamondUnsafe), player => player.ZoneGemCave);

		Add("Sky", "Bestiary_Biomes.Sky", () => Trait.Rows(() => 0, () => Main.worldSurface * 0.35), player => player.ZoneSkyHeight);
		Add("Surface", "Bestiary_Biomes.Surface", () => Trait.Rows(() => Main.worldSurface * 0.35, () => Main.worldSurface), player => player.ZoneOverworldHeight);
		Add("Underground", "Bestiary_Biomes.Underground", () => Trait.Rows(() => Main.worldSurface, () => Main.rockLayer), player => player.ZoneDirtLayerHeight);
		Add("Caverns", "Bestiary_Biomes.Caverns", () => Trait.Rows(() => Main.rockLayer, () => Main.UnderworldLayer), player => player.ZoneRockLayerHeight);
		Add("Underworld", "Bestiary_Biomes.TheUnderworld", () => Trait.Rows(() => Main.UnderworldLayer, () => Main.maxTilesY), player => player.ZoneUnderworldHeight);

		Add("Forest", "Mods.BiomeKit.Biomes.Forest.DisplayName", () => new[] { Snow, Desert, Jungle, Mushroom, Corruption, Crimson, Hallow, Ocean, Dungeon }.Aggregate(Trait.In(() => Surface), (all, other) => all & !Trait.In(() => other)), player => player.ZoneForest);
		return found.Values.Cast<VanillaBiome>();

		static void Add(string name, string text, Func<Trait> trait, Func<Player, bool> isIn) => found.Add(name, new VanillaBiome(name, text, trait, isIn));
		static int[] Against(int[] weights) => weights.Select(weight => -weight).ToArray();
	}

	private static bool IsSea(Spot spot) => WorldGen.oceanDepths(spot.Tile.X, spot.Tile.Y);
}
