using System.ComponentModel;
using PlaceKit;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace WorldTravel;

/// <summary>What happens in our own villages. The rules for all places are in PlaceKit.</summary>
public class WorldTravelConfig : Settings
{
	public static WorldTravelConfig Rules => ModContent.GetInstance<WorldTravelConfig>();

	// Chance in percent for each village and day.
	[DefaultValue(25)]
	[Range(0, 100)]
	public int RaidsPerDay;

	[DefaultValue(20)]
	[Range(0, 100)]
	public int FestivalsPerDay;
}
