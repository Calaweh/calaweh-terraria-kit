using System.Collections.Generic;
using System.Linq;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Game;

/// <summary>Stops coordinated monsters from appearing naturally once <see cref="MonsterKitConfig.MaxMonsters"/> is reached.</summary>
public class MonsterLimit : GlobalNPC
{
	public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
	{
		if (Coordination.HasRoom)
			return;

		foreach (int type in pool.Keys.Where(type => type >= NPCID.Count && ContentSamples.NpcsByNetId[type].ModNPC is ICoordinatedMonster).ToArray())
			pool.Remove(type);
	}
}
