using BiomeKit.Looks;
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

	/// <summary>A biome that is covered by another is there, but not to be seen. The game asks only for the player of this computer.</summary>
	private Look Shown => IsCovered ? null : Biome.Look;
	private bool IsCovered => !Main.gameMenu && Main.LocalPlayer.Biomes().IsCovered(Biome);

	public override float GetWeight(Player player) => Air.WeightOf(Biome, player.Biomes());

	internal ModSurfaceBackgroundStyle Surface { get; set; }
	internal ModUndergroundBackgroundStyle Underground { get; set; }

	public override SceneEffectPriority Priority => Biome.Look?.Priority ?? SceneEffectPriority.BiomeMedium;
	public override int Music => Shown?.Music ?? -1;
	public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle => Shown?.Surface ?? (IsCovered ? null : Surface);
	public override ModUndergroundBackgroundStyle UndergroundBackgroundStyle => Shown?.Underground ?? (IsCovered ? null : Underground);
	public override ModWaterStyle WaterStyle => Shown?.Water;
	public override string MapBackground => Shown?.Map;
	public override int BiomeTorchItemType => Shown?.Torch ?? -1;
	public override int BiomeCampfireItemType => Shown?.Campfire ?? -1;
}
