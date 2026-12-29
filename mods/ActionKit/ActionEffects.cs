using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace ActionKit;

/// <summary>What each player wants to see.</summary>
public class ActionEffects : ModConfig
{
	public static ActionEffects Choice => ModContent.GetInstance<ActionEffects>();

	public override ConfigScope Mode => ConfigScope.ClientSide;

	// Percent of the particles. 0 also leaves the ready-made effects away.
	[DefaultValue(100)]
	[Range(0, 100)]
	[Slider]
	public int Amount;

	[DefaultValue(true)]
	public bool Shakes;

	[DefaultValue(true)]
	public bool Canvas;
}
