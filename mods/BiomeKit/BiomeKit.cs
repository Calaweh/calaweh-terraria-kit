using System.IO;
using System.Runtime.CompilerServices;
using BiomeKit.Biomes;
using Terraria.ModLoader;

[assembly: InternalsVisibleTo("BiomeProbe")] // For the tests.

namespace BiomeKit;

public class BiomeKit : Mod
{
	public override void Load()
	{
		foreach (VanillaBiome biome in VanillaBiomes.Make())
			AddContent(biome);
	}

	/// <summary>For mods without a reference to this one. The commands are in <see cref="Calls"/>.</summary>
	public override object Call(params object[] args) => Calls.Answer(args);

	public override void HandlePacket(BinaryReader reader, int whoAmI) => Packets.Receive(reader, whoAmI);
}
