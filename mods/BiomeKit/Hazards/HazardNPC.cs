using System;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeKit.Hazards;

/// <summary>What the surroundings do to monsters and residents. Costs nothing as long as no biome wants it.</summary>
public sealed class HazardNPC : GlobalNPC
{
	private const int Pace = 30; // Updates between two looks at one of them.

	private static readonly Levels[] levels = new Levels[Main.maxNPCs];
	private static Affected wanted;
	private static uint asked;

	/// <summary>Null when nothing affects them. Only where the world is calculated.</summary>
	public static Levels Of(NPC npc) => npc.whoAmI < levels.Length ? levels[npc.whoAmI] : null;

	/// <summary>Who can be affected at all.</summary>
	private static Affected Wanted()
	{
		if (Main.GameUpdateCount - asked < 60 && asked != 0)
			return wanted;
		(asked, wanted) = (Math.Max(1, Main.GameUpdateCount), 0);
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			if (one is Biome { HasHazards: true } biome)
			{
				foreach (Exposure exposure in biome.Exposures)
					wanted |= exposure.To;
			}
		}
		return wanted;
	}

	public override void OnSpawn(NPC npc, IEntitySource source)
	{
		if (npc.whoAmI < levels.Length)
			levels[npc.whoAmI] = null;
	}

	public override void PostAI(NPC npc)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return;
		Affected kind = npc.isLikeATownNPC ? Affected.Residents : Affected.Monsters;
		ref Levels mine = ref levels[npc.whoAmI];
		if ((Wanted() & kind) == 0 || npc.immortal || npc.dontTakeDamage)
		{
			mine = null;
			return;
		}
		if ((Main.GameUpdateCount + (uint)npc.whoAmI) % Pace == 0)
		{
			mine ??= new Levels();
			mine.Aim(Ecology.At(npc.Center.ToTileCoordinates()), npc, kind);
			mine.Pass(Pace / 60f);
		}
		if (mine?.Any != true)
			return;
		foreach (BiomeContent one in BiomeContent.All<Hazard>())
		{
			var hazard = (Hazard)one;
			if (mine[hazard] > 0)
				hazard.OnNPC(npc, mine[hazard]);
		}
	}

	public override void UpdateLifeRegen(NPC npc, ref int damage)
	{
		if (Of(npc) is not { Any: true } mine || mine.Loss(out _) is not (> 0 and float loss))
			return;
		npc.lifeRegen = Math.Min(npc.lifeRegen, 0) - Math.Max(1, (int)MathF.Round(loss * 2));
		damage = Math.Max(damage, (int)MathF.Ceiling(loss / 2)); // Shown about twice in a second.
	}

	internal static void Clear()
	{
		Array.Clear(levels);
		asked = 0;
	}

	private sealed class Cleaner : ModSystem
	{
		public override void ClearWorld() => Clear();
		public override void Unload() => Clear();
	}
}
