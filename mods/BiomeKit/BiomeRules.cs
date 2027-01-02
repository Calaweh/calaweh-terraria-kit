using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace BiomeKit;

/// <summary>The rules. The server decides.</summary>
public class BiomeRules : ModConfig
{
	public static BiomeRules Now => ModContent.GetInstance<BiomeRules>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// Cold, heat and what other mods add to the biomes of the game.
	[DefaultValue(false)]
	public bool VanillaHazards;

	// Biomes that belong to new worlds come into this one as well.
	[DefaultValue(false)]
	public bool AddToOldWorlds;

	// At 0 surroundings never take life.
	[DefaultValue(100)]
	[Range(0, 200)]
	[Slider]
	public int HarmPercent;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.BiomeKit.OnlyHost");
		return false;
	}
}
