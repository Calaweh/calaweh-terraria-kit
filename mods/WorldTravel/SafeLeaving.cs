using System;
using System.Reflection;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel;

/// <summary>
/// Fixes two mistakes in SubworldLibrary 2.3 that only show on a slow network.
/// A player who leaves a world keeps sending for a moment, because the news has not reached them yet. The main server
/// still passed that on to the world they left, which saw a stranger and kicked them.
/// And a player who quit while travelling blocked travel for whoever got their place next.
/// </summary>
public class SafeLeaving : ModSystem
{
	private const byte ModPacketId = 250;
	private const int Nowhere = -1;

	// For each player: where they are going, and in which world they are. Below 0: not travelling, and the main world.
	private static int[] destinations, locations;

	private delegate bool DenyRead(MessageBuffer buffer, int start, int length);

	public override void Load()
	{
		// Only the main server passes packets on.
		if (!Main.dedServ || Program.LaunchParameters.ContainsKey(WorldServers.MainServerArgument))
			return;

		const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		FieldInfo destinationsField = typeof(SubworldSystem).GetField("pendingMoves", any), locationsField = typeof(SubworldSystem).GetField("playerLocations", any);
		MethodInfo denyRead = typeof(SubworldLibrary.SubworldLibrary).GetMethod("DenyRead", any), disconnect = typeof(SubworldSystem).GetMethod("SyncDisconnect", any);
		if (destinationsField?.GetValue(null) is not int[] going || locationsField?.GetValue(null) is not int[] located || denyRead == null || disconnect == null)
		{
			Mod.Logger.Warn("SubworldLibrary has changed: players on a slow network may be kicked when they leave a world.");
			return;
		}

		destinations = going;
		locations = located;
		MonoModHooks.Add(denyRead, IgnoreLatePackets);
		MonoModHooks.Add(disconnect, ForgetDestination);
	}

	private static bool IgnoreLatePackets(DenyRead orig, MessageBuffer buffer, int start, int length)
	{
		int player = buffer.whoAmI;
		bool leavingAWorld = player < destinations.Length && destinations[player] >= 0 && locations[player] >= 0;
		// The answer that says the player has left must still reach the library.
		if (leavingAWorld && !IsAnswer(buffer.readBuffer, start))
		{
			Netplay.Clients[player].TimeOutTimer = 0;
			return true;
		}
		return orig(buffer, start, length);
	}

	private static bool IsAnswer(byte[] data, int start)
	{
		if (data[start + 2] != ModPacketId)
			return false;

		int mod = ModNet.NetModCount < 256 ? data[start + 3] : BitConverter.ToUInt16(data, start + 3);
		return mod == ModContent.GetInstance<SubworldLibrary.SubworldLibrary>().NetID;
	}

	private static void ForgetDestination(Action<int> orig, int player)
	{
		orig(player);
		destinations[player] = Nowhere;
	}
}
