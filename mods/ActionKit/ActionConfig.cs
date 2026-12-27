using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace ActionKit;

/// <summary>The rules. The server decides.</summary>
public class ActionConfig : ModConfig
{
	public static ActionConfig Rules => ModContent.GetInstance<ActionConfig>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// Certain monsters break natural ground. Vanilla monsters never do.
	[DefaultValue(true)]
	public bool MonstersBreakBlocks;

	// They also break what players have built. Never chests, altars and temples.
	[DefaultValue(false)]
	public bool AlsoBuildings;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.ActionKit.OnlyHost");
		return false;
	}
}
