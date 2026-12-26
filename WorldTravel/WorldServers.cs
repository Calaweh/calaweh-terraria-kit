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
/// </summary>
public class WorldServers : ModSystem
{
	internal const string MainServerArgument = "-mainserver";

	public override void Load()
	{
		if (!Main.dedServ)
			return;

		if (Program.LaunchParameters.TryGetValue(MainServerArgument, out string id))
			StopWithMainServer(int.Parse(id));

		MethodInfo start = typeof(SubworldSystem).GetMethod(nameof(SubworldSystem.PreloadSubserver));
		MonoModHooks.Modify(start, PrepareBeforeStart);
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
