using System;
using System.Collections.Generic;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel.Island;

/// <summary>Lets MonsterKit's monsters live on the island, when that mod is loaded. The pier stays safe.</summary>
public class IslandMonsters : GlobalNPC
{
	private const int SafeDistance = 60;
	private const float VanillaShare = 0.5f;

	private static readonly (string Name, float Chance, bool OnlyOne)[] Inhabitants =
	{
		("Captain", 0.15f, true), // Brings its own squad.
		("PackHunter", 0.08f, true), // Brings its own pack.
		("Hunter", 0.12f, false),
		("Loner", 0.2f, false),
	};

	public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
	{
		if (!SubworldSystem.IsActive<Island>())
			return;

		if (Math.Abs(spawnInfo.SpawnTileX - Main.spawnTileX) < SafeDistance)
		{
			pool.Clear();
			return;
		}

		if (pool.ContainsKey(0))
			pool[0] *= VanillaShare; // 0 stands for everything the game itself would choose.
		foreach ((string name, float chance, bool onlyOne) in Inhabitants)
		{
			if (ModContent.TryFind("MonsterKit", name, out ModNPC monster) && !(onlyOne && NPC.AnyNPCs(monster.Type)))
				pool[monster.Type] = chance;
		}
	}
}
