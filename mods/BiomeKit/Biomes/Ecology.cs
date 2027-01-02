using System;
using System.Collections.Generic;
using BiomeKit.Hazards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit.Biomes;

/// <summary>Which biomes are where. Players are asked with <see cref="Biomes(Player)"/>, and any other place with <see cref="At"/>.</summary>
public sealed class Ecology : ModSystem
{
	private const int Cell = 16, Most = 512; // Tiles, answers.
	/// <summary>Updates for which an answer about a place is used again. Land changes slowly.</summary>
	public const int Lasts = 1200;

	private static readonly Dictionary<Point, (Reading Reading, uint Time)> known = new();

	/// <summary>How many places had to be looked at since the world was opened.</summary>
	public static int Looks { get; private set; }

	/// <summary>At a place, whether somebody is there or not. The answer is the same for 16 tiles and may be 20 seconds old. Do not keep it.</summary>
	public static Reading At(Point tile)
	{
		var cell = new Point(tile.X / Cell, tile.Y / Cell);
		bool isKnown = known.TryGetValue(cell, out (Reading Reading, uint Time) answer);
		if (isKnown && Main.GameUpdateCount - answer.Time < Lasts)
			return answer.Reading;
		if (!isKnown && known.Count >= Most)
			Forget();
		Reading reading = answer.Reading ?? new Reading();
		reading.Update(that => Spot.At(new Point(cell.X * Cell + Cell / 2, cell.Y * Cell + Cell / 2), that));
		known[cell] = (reading, Main.GameUpdateCount);
		Looks++;
		return reading;
	}

	private static void Forget()
	{
		foreach ((Point cell, (_, uint time)) in known)
		{
			if (Main.GameUpdateCount - time >= Lasts)
				known.Remove(cell);
		}
		if (known.Count >= Most)
			known.Clear();
	}

	/// <summary>After the land has changed a lot.</summary>
	public static void Renew() => known.Clear();

	public override void ClearWorld()
	{
		Renew();
		Looks = 0;
	}

	public override void PostSetupContent()
	{
		foreach (ModBiome biome in ModContent.GetContent<ModBiome>())
		{
			if (biome is not BiomeScene)
				new ForeignBiome(biome).Join();
		}
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			var biome = (Biome)one;
			_ = biome.Trait; // A mistake in it should be seen now, not in the world.
			_ = (biome.Exposures, biome.Origin, biome.Spread, biome.Look, biome.Dwellers, biome.Catches, biome.Treasures, biome.Sprouts);
			if (biome is Layer layer)
				_ = layer.Above;
		}
		VanillaHazards.Add();
	}

	public override void Unload() => Renew();
}

public static class EcologyOfPlayers
{
	private static readonly Reading nothing = new(); // For those who have never been in this world.

	/// <summary>The biomes around a player. Right on all computers: each player looks for themselves and tells the others.</summary>
	public static Reading Biomes(this Player player) => player.TryGetModPlayer(out BiomePlayer biomes) ? biomes.Reading : nothing;

	public static bool InBiome<T>(this Player player) where T : Biome => player.Biomes().In<T>();
}
