using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace PerfKit;

public class PerfKitConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ServerSide;

	// Turn off to get vanilla behaviour back, for example to check whether PerfKit causes a problem.
	[DefaultValue(true)]
	[ReloadRequired]
	public bool SmoothSectionSending;

	[DefaultValue(true)]
	[ReloadRequired]
	public bool CompileAheadOfTime;

	// Writes every update slower than SpikeThreshold to the log.
	[DefaultValue(false)]
	public bool LogSpikes;

	[DefaultValue(10)]
	[Range(2, 100)]
	public int SpikeThreshold;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;

		message = NetworkText.FromLiteral("Only the host can change this, while in the main world.");
		return false;
	}
}
