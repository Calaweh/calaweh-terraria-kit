using System.ComponentModel;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace MonsterKit;

public class MonsterKitConfig : ModConfig
{
	public override ConfigScope Mode => ConfigScope.ServerSide;

	// How many monsters under the director may attack one player at the same time.
	[DefaultValue(3)]
	[Range(1, 20)]
	[ReloadRequired]
	public int AttackersPerPlayer;

	// The game has room for 200 monsters in total. This leaves space for the others.
	[DefaultValue(100)]
	[Range(1, 200)]
	public int MaxMonsters;

	// In multiplayer the /monsters command is otherwise only available in the server console.
	[DefaultValue(false)]
	public bool PlayersMaySpawnMonsters;

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;

		message = NetworkText.FromLiteral("Only the host can change this, while in the main world.");
		return false;
	}
}
