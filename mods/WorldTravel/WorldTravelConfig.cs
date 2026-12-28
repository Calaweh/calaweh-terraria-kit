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

	// So many natural worlds lie beside each other on one map of the wide lands. Each takes about 20 seconds to make. Only with BigWorld, otherwise 2.
	[DefaultValue(3)]
	[Range(2, 7)]
	public int PartsOfWideLands;
}
