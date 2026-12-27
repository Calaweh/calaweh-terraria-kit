using PlaceKit.Sides;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Worlds;

/// <summary>
/// The people of the main world stay there: town NPCs, pets, travelling merchants, and those who wait to be rescued.
/// Worlds of our own look like the main world to the game, with empty houses to move into. A world makes exceptions with <see cref="CustomWorld.Welcomes"/>.
/// </summary>
public class Guests : GlobalNPC
{
	private const int Waiting = 0; // The AI of somebody tied up or asleep, who only looks at the player.

	public override void Load()
	{
		On_Main.UpdateTime_SpawnTownNPCs += orig =>
		{
			if (SubworldSystem.Current is not CustomWorld { HasTownNPCs: false })
				orig();
		};
		On_WorldGen.SpawnTravelNPC += orig =>
		{
			if (SubworldSystem.Current is not CustomWorld { HasTownNPCs: false })
				orig();
		};
	}

	/// <summary>Whether somebody belongs to the main world. Whoever is at home in a place, such as a village, does not.</summary>
	public static bool IsFromMainWorld(NPC npc) =>
		(npc.townNPC || NPCID.Sets.ActsLikeTownNPC[npc.type] || npc.friendly && npc.aiStyle == Waiting && npc.ModNPC == null) && npc.GetGlobalNPC<Member>().Home == null;

	/// <summary>Also for those who moved in before this rule, or whom another mod brings.</summary>
	public override bool PreAI(NPC npc)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient || SubworldSystem.Current is not CustomWorld world || !IsFromMainWorld(npc) || world.Welcomes(npc))
			return true;
		npc.active = false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
		return false;
	}
}
