using System;
using System.Collections.Generic;
using BiomeKit.Biomes;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace BiomeKit.Life;

/// <summary>Lets the creatures of a biome come, by the rules of the game for places, numbers and distances.</summary>
public sealed class Dwellers : GlobalNPC
{
	private static bool IsBusy(Player player) => player.ZoneTowerSolar || player.ZoneTowerVortex || player.ZoneTowerNebula || player.ZoneTowerStardust || player.ZoneOldOneArmy;

	public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
	{
		if (IsBusy(player))
			return;
		Reading here = player.Biomes();
		float crowd = 1;
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			var biome = (Biome)one;
			if (biome.Crowd != 1 && here.Active(biome) is > 0 and float strength)
				crowd *= 1 + (Math.Max(0, biome.Crowd) - 1) * strength;
		}
		if (crowd == 1)
			return;
		crowd = Math.Clamp(crowd, 0.01f, 10);
		spawnRate = Math.Max(1, (int)(spawnRate / crowd));
		maxSpawns = (int)MathF.Round(maxSpawns * crowd);
	}

	public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
	{
		if (spawnInfo.Invasion || spawnInfo.PlayerInTown || IsBusy(spawnInfo.Player))
			return;
		Reading here = spawnInfo.Player.Biomes();
		foreach (BiomeContent one in BiomeContent.All<Biome>())
		{
			var biome = (Biome)one;
			if (biome.Dwellers.Count == 0 && !biome.KeepsOthersOut || here.Active(biome) is not (> 0 and float strength))
				continue;
			if (biome.KeepsOthersOut)
			{
				foreach (int type in new List<int>(pool.Keys))
					pool[type] *= 1 - strength;
			}
			foreach (Dweller dweller in biome.Dwellers)
			{
				if (dweller.When?.Invoke(spawnInfo) != false && (dweller.Most <= 0 || NPC.CountNPCS(dweller.Type) < dweller.Most))
					pool[dweller.Type] = pool.TryGetValue(dweller.Type, out float other) ? other + dweller.Weight * strength : dweller.Weight * strength;
			}
		}
	}
}

/// <summary>What is caught with a rod. On the computer of that player, as in the game.</summary>
public sealed class Fishing : ModPlayer
{
	public override void CatchFish(FishingAttempt attempt, ref int itemDrop, ref int npcSpawn, ref AdvancedPopupRequest sonar, ref Microsoft.Xna.Framework.Vector2 sonarPosition)
	{
		if (npcSpawn > 0 || attempt.questFish > 0 && itemDrop == attempt.questFish)
			return;
		Reading here = Player.Biomes();
		foreach (Biome biome in here.All)
		{
			foreach (Catch one in biome.Catches)
			{
				if (one.When?.Invoke(attempt) == false || Main.rand.NextFloat() >= one.Chance * here.Active(biome))
					continue;
				itemDrop = one.Item;
				return;
			}
		}
	}
}
