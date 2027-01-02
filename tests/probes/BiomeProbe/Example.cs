using System.Collections.Generic;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using BiomeKit.Lands;
using BiomeKit.Life;
using BiomeKit.Looks;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

/// <summary>The example of docs/requirements/BIOMES.md. It is only here to see that it compiles.</summary>
[Autoload(false)]
public class Bog : Biome
{
	protected override Trait MakeTrait() => Trait.Tiles(300, 900, TileID.Mud)
		& Trait.Rows(() => Main.worldSurface, () => Main.rockLayer) & !Trait.In(() => VanillaBiomes.Jungle);

	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<Toxin>()) };

	protected override Origin MakeOrigin() => new(150, 60) { Count = 2, Where = Spots.Rows(() => Main.worldSurface + 60, () => Main.rockLayer), Build = Dig };

	protected override Spread MakeSpread() => new(2000, 10, new Dictionary<int, int> { [TileID.Dirt] = TileID.Mud }) { While = () => NPC.downedMechBossAny };

	protected override Look MakeLook() => new() { Music = MusicID.Eerie, Air = new[] { new Mote(DustID.Smoke, 10) } };
	protected override IEnumerable<Dweller> MakeDwellers() => new[] { new Dweller(NPCID.ManEater, 0.5f) };

	private static void Dig(Plot plot) => plot.Dig(plot.Area.Center.X, plot.Area.Center.Y, LiquidID.Water);
}
