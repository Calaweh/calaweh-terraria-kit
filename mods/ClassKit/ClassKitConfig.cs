using System.Collections.Generic;
using System.ComponentModel;
using ClassKit.Game;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace ClassKit;

/// <summary>The rules of the whole system. The server decides, and everything can be changed while playing, to find a good balance.</summary>
public class ClassKitConfig : ModConfig
{
	public static ClassKitConfig Rules => ModContent.GetInstance<ClassKitConfig>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// How strongly each chosen class works. The length of the list is the number of classes a player may have at the same time.
	[Range(0f, 2f)]
	public List<float> ClassStrengths = new() { 1f, 0.5f };

	// Each talent takes as many points as it costs.
	[DefaultValue(5)]
	[Range(0, 50)]
	public int TalentPoints;

	[DefaultValue(2)]
	[Range(0, 4)]
	public int Meters;

	// How many different bonds may help one player at the same time.
	[DefaultValue(3)]
	[Range(0, 20)]
	public int BondsPerPlayer;

	// How near the other player has to be, in tiles.
	[DefaultValue(100)]
	[Range(0, 1000)]
	public int BondRange;

	// The two classes of one player help each other too.
	[DefaultValue(true)]
	public bool BondsWithOneself;

	// Seconds after a hit in which choices cannot be changed. Never possible during a boss fight, except with 0.
	[DefaultValue(5)]
	[Range(0, 60)]
	public int CalmSeconds;

	public override void OnChanged()
	{
		if (!Main.gameMenu && !Main.dedServ)
			Main.LocalPlayer.Build().Refresh();
	}

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;

		message = NetworkText.FromKey("Mods.ClassKit.OnlyHost");
		return false;
	}
}
