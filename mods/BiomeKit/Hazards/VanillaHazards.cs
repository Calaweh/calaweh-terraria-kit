using BiomeKit.Biomes;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit.Hazards;

/// <summary>A little weather for the biomes of the game. Only when the host switches it on, see <see cref="BiomeRules.VanillaHazards"/>. Only the blizzard takes life.</summary>
internal static class VanillaHazards
{
	public static void Add()
	{
		(Cold cold, Heat heat) = (ModContent.GetInstance<Cold>(), ModContent.GetInstance<Heat>());
		VanillaBiomes.Snow.Exposures.Add(new Exposure(cold, 0.7f));
		VanillaBiomes.Snow.Exposures.Add(new Exposure(cold, 1) { When = tile => Main.raining && tile.Y < Main.worldSurface });
		VanillaBiomes.Desert.Exposures.Add(new Exposure(heat, 0.7f) { When = tile => Main.dayTime && !Main.raining && tile.Y < Main.worldSurface });
		VanillaBiomes.Underworld.Exposures.Add(new Exposure(heat, 0.8f));
	}
}
