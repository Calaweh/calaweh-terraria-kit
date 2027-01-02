using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit.Biomes;

/// <summary>A <see cref="Biomes.Biome"/> as the game knows it. Give its Type to NPC.SpawnModBiomes, or ask with Player.InModBiome.</summary>
[Autoload(false)]
public sealed class BiomeScene : ModBiome
{
	public Biome Biome { get; private set; }

	internal BiomeScene(Biome biome) => Biome = biome;

	internal void Show(Biome biome) => Biome = biome;

	public override string Name => Biome.Name;
	public override string BestiaryIcon => Biome.Icon;
	public override string BackgroundPath => Biome.Backdrop;
	public override Color? BackgroundColor => Biome.BackdropColor;

	/// <summary>Only asked on the computer of that player. The game tells the others.</summary>
	public override bool IsBiomeActive(Player player) => player.GetModPlayer<BiomePlayer>().Look().In(Biome);

	public override float GetWeight(Player player) => player.Biomes()[Biome];
}
