using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace WindowKit.Words;

/// <summary>What each player wants to see.</summary>
public class WordSettings : ModConfig
{
	public static WordSettings Choice => ModContent.GetInstance<WordSettings>();

	public override ConfigScope Mode => ConfigScope.ClientSide;

	// Percent. At 0 the words have only their colors.
	[DefaultValue(100)]
	[Range(0, 100)]
	[Slider]
	public int Motion;
}
