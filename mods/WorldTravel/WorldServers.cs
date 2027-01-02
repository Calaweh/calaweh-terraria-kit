using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using MonoMod.Cil;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel;

/// <summary>
/// SubworldLibrary runs one server per world. This hides their windows, and stops the ones
/// that would otherwise wait forever because the main server closed while they were starting.
/// Players who wait for a world that is still being made are not thrown out.
/// </summary>
public class WorldServers : ModSystem
{
	internal const string MainServerArgument = "-mainserver";
	private const string CountsCalls = "DOTNET_TieredPGO";

	public override void Load()
	{
		if (!Main.dedServ)
			return;

		if (Program.LaunchParameters.TryGetValue(MainServerArgument, out string id))
			StopWithMainServer(int.Parse(id));

		// The servers of the other worlds get what this one has. They make their worlds in code that runs only once, and .NET would count
		// how often each part of it runs: without that the wide lands are ready in five sixths of the time.
		if (Environment.GetEnvironmentVariable(CountsCalls) == null)
			Environment.SetEnvironmentVariable(CountsCalls, "0");

		MethodInfo start = typeof(SubworldSystem).GetMethod(nameof(SubworldSystem.PreloadSubserver));
		MonoModHooks.Modify(start, PrepareBeforeStart);
	}

	public override void PostSetupContent() // The library has its list only now.
	{
		if (Main.dedServ)
			WaitForNewWorlds();
	}

	/// <summary>The game disconnects whoever is silent for two minutes, but a large new world can take longer, and the player says nothing until it is ready.</summary>
	private void WaitForNewWorlds()
	{
		const int patience = 10 * 60 * 60, held = 1000; // Updates. While waiting, the time of the game stands still at `held`.
		FieldInfo known = typeof(SubworldSystem).GetField("playerLocations", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		if (known?.FieldType != typeof(int[]))
		{
			Mod.Logger.Warn("SubworldLibrary has changed: players may be disconnected while a large world is made.");
			return;
		}
		if (known.GetValue(null) is not int[] places)
			return; // Only the main server knows where everybody is.
		var silent = new int[places.Length];
		On_Netplay.UpdateServerInMainThread += update =>
		{
			for (int i = 0; i < Main.maxPlayers; i++)
			{
				RemoteClient client = Netplay.Clients[i];
				bool isWaiting = client != null && places[i] >= 0 && client.TimeOutTimer >= held;
				silent[i] = isWaiting ? silent[i] + 1 : 0;
				if (isWaiting && silent[i] < patience)
					client.TimeOutTimer = held;
			}
			update();
		};
	}

	private void PrepareBeforeStart(ILContext il)
	{
		var cursor = new ILCursor(il);
		if (!cursor.TryGotoNext(i => i.MatchCallOrCallvirt<Process>(nameof(Process.Start))))
		{
			Mod.Logger.Warn("SubworldLibrary has changed: the windows of world servers stay visible.");
			return;
		}
		cursor.EmitDelegate(Prepare);
	}

	private static Process Prepare(Process server)
	{
		// With this argument the server opens a window of its own, even when started hidden.
		string arguments = server.StartInfo.Arguments.Replace(" -showserverconsole", "");
		server.StartInfo.Arguments = $"{arguments} {MainServerArgument} {Environment.ProcessId}";
		server.StartInfo.WindowStyle = ProcessWindowStyle.Hidden;
		return server;
	}

	private static void StopWithMainServer(int id)
	{
		new Thread(() =>
		{
			try
			{
				Process.GetProcessById(id).WaitForExit();
			}
			catch (ArgumentException)
			{
				// It has already closed.
			}

			// A server that has a world saves it and closes by itself. The others have nothing to save.
			if (SubworldSystem.Current == null)
				Environment.Exit(0);
		}) { IsBackground = true, Name = "Wait for main server" }.Start();
	}
}
