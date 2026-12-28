using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace PathKit;

/// <summary>Whose way of walking PathKit takes over from the game. The server decides.</summary>
public class PathConfig : ModConfig
{
	public static PathConfig Rules => ModContent.GetInstance<PathConfig>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// The Guide, the Merchant and all others find the way home, over ropes too, and go for a walk now and then.
	[DefaultValue(true)]
	public bool TownPeopleFindWays;

	// Zombies, skeletons and all others that walk like them. The game becomes harder. Bosses never change.
	[DefaultValue(false)]
	public bool MonstersFindWays;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.PathKit.OnlyHost");
		return false;
	}
}
