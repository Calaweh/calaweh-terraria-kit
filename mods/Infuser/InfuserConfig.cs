using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Infuser;

/// <summary>For people who get a headache from flashes. Each player decides for their own screen.</summary>
public class InfuserConfig : ModConfig
{
	public static InfuserConfig Mine => ModContent.GetInstance<InfuserConfig>();

	public override ConfigScope Mode => ConfigScope.ClientSide;

	[DefaultValue(true)]
	public bool Flash;

	[DefaultValue(true)]
	public bool Shake;
}
