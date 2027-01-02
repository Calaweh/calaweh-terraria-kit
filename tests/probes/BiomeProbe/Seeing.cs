using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BiomeKit;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

/// <summary>The smallest biome that is possible.</summary>
public class Garden : Biome
{
	public static int Entered, Left;
	protected override Trait MakeTrait() => Trait.Tiles(200, 1000, TileID.Pumpkins, TileID.HayBlock);
	public override void OnEnter(Player player) => Entered++;
	public override void OnLeave(Player player) => Left++;
}

/// <summary>A trait of its own: a class that BiomeKit does not know.</summary>
public class NearTheSpawn(int tiles) : Trait
{
	public override float At(Spot spot) => 1 - Math.Min(1, Math.Abs(spot.Tile.X - Main.spawnTileX) / (float)tiles / 2);
}

/// <summary>Put together from several traits.</summary>
public class NightGarden : Biome
{
	protected override Trait MakeTrait() => Trait.In<Garden>() & Trait.When(_ => !Main.dayTime) & !(new NearTheSpawn(50) | Trait.In(() => VanillaBiomes.Underworld));
}

/// <summary>Of a mod that does not use BiomeKit.</summary>
public class Stranger : ModBiome
{
	public override string BestiaryIcon => null;
	public override string BackgroundPath => null;
	public override bool IsBiomeActive(Player player) => player.statLifeMax == 123;
}

public static class Seeing
{
	/// <summary>What the computer of a player would see there. The server can count tiles as well.</summary>
	public static Player Visitor(Point tile, Player visitor = null)
	{
		visitor ??= new Player { whoAmI = Main.maxPlayers, active = true };
		visitor.Center = tile.ToWorldCoordinates();
		Main.SceneMetrics.ScanAndExportToMain(new SceneMetricsScanSettings { BiomeScanCenterPositionInWorld = visitor.Center });
		visitor.UpdateBiomes();
		return visitor;
	}

	/// <summary>On the server players are not looked at, so the probe does it for a moment as single player.</summary>
	public static Reading Look(Player visitor)
	{
		int mode = Main.netMode;
		Main.netMode = NetmodeID.SinglePlayer;
		try
		{
			typeof(BiomePlayer).GetField("looked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(visitor.GetModPlayer<BiomePlayer>(), uint.MaxValue);
			Visitor(visitor.Center.ToTileCoordinates(), visitor);
			return visitor.Biomes();
		}
		finally
		{
			Main.netMode = mode;
		}
	}

	public static IEnumerable<int> Run()
	{
		var garden = ModContent.GetInstance<Garden>();
		var night = ModContent.GetInstance<NightGarden>();
		Rectangle sky = Probe.Clear(Main.maxTilesX / 2 + 300, 60, 200, 140);
		Point middle = sky.Center;
		var visitor = Visitor(middle);

		// BI1, BI2, BI3: recognised, stronger with more, and not in and out at the edge.
		Ecology.Renew();
		Probe.Is("BI1", "a biome of one line is not there without its tiles", !Ecology.At(middle).In(garden));
		float last = 0;
		int wrong = 0;
		foreach (int rows in new[] { 4, 7, 15, 40 })
		{
			Probe.Fill(new Rectangle(middle.X - 15, middle.Y, 30, rows), TileID.HayBlock);
			float here = Look(visitor)[garden];
			wrong += (rows * 30 >= 200) == here > 0 && here >= last ? 0 : 1;
			last = here;
		}
		Probe.Check("BI3", "times a biome was not stronger with more tiles", wrong);
		Probe.Is("BI3", "it is as strong as possible with enough tiles", last == 1);
		Ecology.Renew();
		Probe.Is("BI1", "the same place is recognised where nobody is", Ecology.At(middle).In(garden));

		int entered = Garden.Entered, changes = 0;
		bool was = true;
		for (int i = 0; i < 40; i++)
		{
			Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
			Probe.Fill(new Rectangle(middle.X - 15, middle.Y, 30, 6), TileID.HayBlock);
			Probe.Fill(new Rectangle(middle.X - 15, middle.Y + 6, i % 2 == 0 ? 10 : 25, 1), TileID.HayBlock); // 190 and 205, the border is 200.
			bool isIn = Look(visitor).In(garden);
			changes += isIn != was ? 1 : 0;
			was = isIn;
		}
		Probe.Check("BI2", "times somebody at the edge went in or out", changes);
		Probe.Check("BI2", "times it was entered meanwhile", Garden.Entered - entered);
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Probe.Is("BI2", "it is over when the tiles are gone, and the biome was told once", !Look(visitor).In(garden) && Garden.Left == 1);

		Probe.Fill(new Rectangle(middle.X - 15, middle.Y, 30, 40), TileID.HayBlock);
		bool day = Main.dayTime;
		Main.dayTime = true;
		bool atDay = Look(visitor).In(night);
		Main.dayTime = false;
		bool atNight = Look(visitor).In(night);
		Main.dayTime = day;
		Probe.Is("BI2", "traits put together with and, or, not, with one that the kit does not know", !atDay && atNight);
		Probe.Is("BI20", "the reasons are numbers a player can read", Look(visitor) is { } seen && typeof(Reading).GetMethod("Explain", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(seen, new object[] { garden, visitor }) is "1200/200");

		// BI4: the strength goes to the others, and wrong messages do no harm.
		Player real = Main.player.First(player => player.active);
		int errors = 0;
		Receive(writer => { writer.Write((byte)0); writer.Write((byte)99); writer.Write7BitEncodedInt(1); writer.Write7BitEncodedInt(garden.Type); writer.Write((byte)128); }, real.whoAmI);
		Probe.Is("BI4", "the server knows what the player has told", Math.Abs(real.Biomes()[garden] - 0.5f) < 0.01f);
		Probe.Is("BI4", "nobody can tell it for somebody else", !Main.player[99].Biomes().In(garden));
		foreach (Action<BinaryWriter> bad in new Action<BinaryWriter>[]
		{
			writer => { writer.Write((byte)0); writer.Write((byte)0); writer.Write7BitEncodedInt(1); writer.Write7BitEncodedInt(99999); writer.Write((byte)9); },
			writer => { writer.Write((byte)0); writer.Write((byte)0); writer.Write7BitEncodedInt(int.MaxValue); },
			writer => { writer.Write((byte)0); writer.Write((byte)0); writer.Write7BitEncodedInt(-5); },
		})
		{
			try
			{
				Receive(bad, real.whoAmI);
			}
			catch (Exception)
			{
				errors++;
			}
		}
		Probe.Check("BI4", "wrong messages that caused an error", errors);
		int looks = Ecology.Looks;
		for (int i = 0; i < 1000; i++)
			_ = Ecology.At(middle);
		Probe.Check("BI4", "times a known place was counted again", Ecology.Looks - looks, 1);

		// BI15: as in the game, for a player and for a place.
		var zones = new (Biome Biome, Func<Player, bool> Zone)[]
		{
			(VanillaBiomes.Snow, p => p.ZoneSnow), (VanillaBiomes.Desert, p => p.ZoneDesert), (VanillaBiomes.Jungle, p => p.ZoneJungle), (VanillaBiomes.Mushroom, p => p.ZoneGlowshroom),
			(VanillaBiomes.Corruption, p => p.ZoneCorrupt), (VanillaBiomes.Crimson, p => p.ZoneCrimson), (VanillaBiomes.Hallow, p => p.ZoneHallow), (VanillaBiomes.Ocean, p => p.ZoneBeach),
			(VanillaBiomes.Dungeon, p => p.ZoneDungeon), (VanillaBiomes.Temple, p => p.ZoneLihzhardTemple), (VanillaBiomes.Granite, p => p.ZoneGranite), (VanillaBiomes.Marble, p => p.ZoneMarble),
			(VanillaBiomes.UndergroundDesert, p => p.ZoneUndergroundDesert), (VanillaBiomes.Hive, p => p.ZoneHive), (VanillaBiomes.Aether, p => p.ZoneShimmer),
			(VanillaBiomes.Sky, p => p.ZoneSkyHeight), (VanillaBiomes.Surface, p => p.ZoneOverworldHeight), (VanillaBiomes.Underground, p => p.ZoneDirtLayerHeight), (VanillaBiomes.Caverns, p => p.ZoneRockLayerHeight), (VanillaBiomes.Underworld, p => p.ZoneUnderworldHeight), (VanillaBiomes.Forest, p => p.ZoneForest),
		};
		int points = 0, wrongPlayer = 0, wrongPlace = 0;
		var met = new HashSet<Biome>();
		var misses = new Dictionary<Biome, int>();
		for (int x = 120; x < Main.maxTilesX - 120; x += 176)
		{
			for (int y = 104; y < Main.maxTilesY - 80; y += 80)
			{
				var at = new Point(x / 16 * 16 + 8, y / 16 * 16 + 8);
				visitor.Center = at.ToWorldCoordinates();
				Reading player = Look(visitor), place = Ecology.At(at);
				foreach ((Biome biome, Func<Player, bool> zone) in zones)
				{
					bool isIn = zone(visitor);
					points++;
					if (isIn)
						met.Add(biome);
					wrongPlayer += player.In(biome) != isIn ? 1 : 0;
					if (place.In(biome) != isIn)
					{
						wrongPlace++;
						misses[biome] = misses.GetValueOrDefault(biome) + 1;
					}
				}
			}
			yield return 0;
		}
		Probe.Say($"{points} questions, {met.Count} biomes of the game met. Different from the game without a player: {string.Join(", ", misses.Select(pair => $"{pair.Key.Name} {pair.Value}"))}");
		Probe.Check("BI15", "answers for a player that differ from the game", wrongPlayer);
		Probe.Check("BI15", "answers for a place that differ from the game", 100.0 * wrongPlace / points, 1.5, "%");
		Probe.Is("BI15", "at least 10 biomes of the game were met", met.Count >= 10);

		// BI16: the game and other mods.
		visitor.Center = middle.ToWorldCoordinates();
		visitor.statLifeMax = 123;
		Reading all = Look(visitor);
		Probe.Is("BI16", "the game knows a biome of the kit", visitor.InModBiome(garden.Scene) && garden.Scene.FullName == "BiomeProbe/Garden");
		Probe.Is("BI16", "a biome of another mod is known by its name", all.In(BiomeContent.Find<Biome>("BiomeProbe/Stranger")) && all.In(BiomeContent.All<Biome>().OfType<ForeignBiome>().Single(one => one.Name == "Stranger")));
		Mod kit = ModLoader.GetMod("BiomeKit");
		Probe.Is("BI16", "Mod.Call answers for a player and for a place", kit.Call("Biomes", visitor) is Dictionary<string, float> one && one.ContainsKey("BiomeProbe/Garden") && kit.Call("BiomesAt", visitor.Center) is Dictionary<string, float> two && two.ContainsKey("BiomeProbe/Garden"));
		visitor.statLifeMax = 100;

		// BI18: 24 of the game and those of this probe.
		Main.netMode = NetmodeID.SinglePlayer;
		Reading again = visitor.Biomes();
		var update = typeof(Reading).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var of = typeof(Spot).GetMethod("Of", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		Func<Reading, Spot> look = (Func<Reading, Spot>)(that => (Spot)of.Invoke(null, new object[] { visitor, that }));
		double time = Probe.Time(500, () => update.Invoke(again, new object[] { look }));
		Main.netMode = NetmodeID.Server;
		Probe.Check("BI18", $"one look of a player at {BiomeContent.All<Biome>().Count} biomes", time, 0.05, "ms");
		Probe.Check("BI18", "one look at a place where nobody is", Probe.Time(50, () => { Ecology.Renew(); _ = Ecology.At(middle); }), 0.5, "ms");
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Ecology.Renew();
	}

	private static void Receive(Action<BinaryWriter> write, int from)
	{
		var bytes = new MemoryStream();
		var writer = new BinaryWriter(bytes);
		write(writer);
		bytes.Position = 0;
		ModLoader.GetMod("BiomeKit").HandlePacket(new BinaryReader(bytes), from);
	}
}
