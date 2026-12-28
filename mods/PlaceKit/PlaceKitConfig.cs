using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace PlaceKit;

/// <summary>The rules. The server decides.</summary>
public class PlaceKitConfig : ModConfig
{
	public static PlaceKitConfig Rules => ModContent.GetInstance<PlaceKitConfig>();

	public override ConfigScope Mode => ConfigScope.ServerSide;

	// Whether players may attack the people of a place at all.
	[DefaultValue(true)]
	public bool PlayersMayAttack;

	// Seconds that an attacker has to stay away until there is peace again.
	[DefaultValue(120)]
	[Range(10, 3600)]
	public int PeaceAfter;

	// Seconds that people are angry afterwards. A day has 1440.
	[DefaultValue(1440)]
	[Range(0, 14400)]
	public int GrudgeSeconds;

	// What an apology costs, in silver coins.
	[DefaultValue(200)]
	[Range(0, 10000)]
	public int ApologySilver;

	// When off, people are only knocked out and stand up again.
	[DefaultValue(false)]
	public bool PeopleCanDie;

	// People dig through natural ground when there is no other way, and when somebody pays them for it.
	[DefaultValue(true)]
	public bool PeopleMayDig;

	// People repair their buildings, with material out of their storehouse.
	[DefaultValue(true)]
	public bool PeopleRepair;

	[DefaultValue(true)]
	public bool PeopleCanBeHired;

	// Places with enough food and material build new houses, and somebody moves in.
	[DefaultValue(true)]
	public bool PlacesGrow;

	// Places send goods to each other, and guards to friends in danger.
	[DefaultValue(true)]
	public bool PlacesTrade;

	// The flag also takes back the blocks that players dug out themselves during the danger, and the people put them back.
	[DefaultValue(false)]
	public bool TakeBackOwnDigging;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.PlaceKit.OnlyHost");
		return false;
	}
}
