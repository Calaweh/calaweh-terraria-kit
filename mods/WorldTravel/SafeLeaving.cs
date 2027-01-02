using System;
using System.Net.Sockets;
using System.Reflection;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel;

/// <summary>
/// Fixes mistakes in SubworldLibrary 2.3 that rarely show, and mostly on a slow network.
/// A player who leaves a world keeps sending for a moment, because the news has not reached them yet. The main server
/// still passed that on to the world they left, which saw a stranger and kicked them.
/// A player who quit while travelling blocked travel for whoever got their place next.
/// And who quit in another world gave their place away before the main server had forgotten that world. Whoever joined in that moment
/// got what the other world still sent, could not read it, and was stuck.
/// </summary>
public class SafeLeaving : ModSystem
{
	private const byte ModPacketId = 250;
	private const int Nowhere = -1;

	// For each player: where they are going, and in which world they are. Below 0: not travelling, and the main world.
	private static int[] destinations, locations;

	private static Action<int> forgetWorld;
	private static FieldInfo connection;

	private const int SurelyClosed = 4; // Two seconds.

	private static readonly (Socket Socket, int Times)[] closed = new (Socket, int)[Main.maxPlayers];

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
		forgetWorld = disconnect.CreateDelegate<Action<int>>();
		On_RemoteClient.Reset += ForgetWorldFirst;
		connection = typeof(Terraria.Net.Sockets.TcpSocket).GetField("_connection", BindingFlags.Instance | BindingFlags.NonPublic);
		if (connection?.FieldType != typeof(TcpClient))
			Mod.Logger.Warn("The game has changed: who quits while travelling keeps their place on the server for up to two minutes.");
	}

	/// <summary>
	/// The game notices that somebody has quit when it cannot send to them. Nothing is sent to those who are between two worlds,
	/// so they kept their place until the game had waited long enough, and a small server was full.
	/// </summary>
	public override void PostUpdateEverything()
	{
		if (destinations == null || Main.GameUpdateCount % 30 != 0)
			return;
		for (int i = 0; i < Main.maxPlayers; i++) // Also who has left this world but has not arrived in the other yet.
		{
			RemoteClient client = Netplay.Clients[i];
			if (client.PendingTermination || client.Socket is not Terraria.Net.Sockets.TcpSocket || !client.IsConnected() || connection?.GetValue(client.Socket) is not TcpClient { Client: Socket socket } || !HasClosed(socket))
				closed[i] = default;
			else if (closed[i].Socket != socket)
				closed[i] = (socket, 1);
			else if (++closed[i].Times >= SurelyClosed)
			{
				closed[i] = default;
				client.Socket.Close(); // The game sees this in the next update and cleans up as always.
			}
		}
	}

	/// <summary>
	/// True when the other side has closed it, and very rarely also when another thread reads what has arrived between the two questions.
	/// Only what is closed stays so, which is why it must be true <see cref="SurelyClosed"/> times in a row.
	/// </summary>
	private static bool HasClosed(Socket socket)
	{
		try
		{
			return socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0; // Something to read, but nothing in it.
		}
		catch (Exception error) when (error is SocketException or ObjectDisposedException)
		{
			return true;
		}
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

	/// <summary>Reset opens the place for somebody new, on another thread.</summary>
	private static void ForgetWorldFirst(On_RemoteClient.orig_Reset orig, RemoteClient client)
	{
		if (client.Id < locations.Length && (locations[client.Id] >= 0 || destinations[client.Id] >= 0))
			forgetWorld(client.Id);
		orig(client);
	}

	private static void ForgetDestination(Action<int> orig, int player)
	{
		orig(player);
		destinations[player] = Nowhere;
	}
}
