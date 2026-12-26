using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace BigWorld;

public class BigWorldConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ServerSide;

	// When on, choosing "Large" creates a world of the size below. Small and Medium are untouched.
	[DefaultValue(true)]
	public bool ReplaceLargeWorld;

	// Multiples of 200x150, the size of one network section.
	[DefaultValue(10000)]
	[Range(8400, 16800)]
	[Increment(200)]
	public int WorldWidth;

	// Kept below 3600: Main.DrawToMap appears to handle only two rows of 1800-tile map textures.
	[DefaultValue(3000)]
	[Range(2400, 3450)]
	[Increment(150)]
	public int WorldHeight;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;

		message = NetworkText.FromLiteral("Only the host can change this, while in the main world.");
		return false;
	}
}
