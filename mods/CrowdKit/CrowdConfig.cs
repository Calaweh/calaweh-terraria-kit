using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace CrowdKit;

/// <summary>The rules. The server decides.</summary>
public class CrowdConfig : ModConfig
{
	public static CrowdConfig Rules => ModContent.GetInstance<CrowdConfig>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// How many of a crowd may be real monsters at the same time: those closest to the players. The game has room for 200 in all.
	[DefaultValue(60)]
	[Range(0, 120)]
	public int MostRealOnes;

	// The dead of a crowd drop the same as real ones.
	[DefaultValue(true)]
	public bool DropsLoot;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.CrowdKit.OnlyHost");
		return false;
	}
}
