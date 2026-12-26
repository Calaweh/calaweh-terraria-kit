using System;
using System.Collections.Generic;
using System.Reflection;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel;

/// <summary>
/// Fixes a mistake in SubworldLibrary 2.3: the server of another world closes by itself the moment its last player leaves, and
/// the main server does not know. Somebody who was on the way there was sent home, or waited on the loading screen forever.
/// Now the main server closes it, because only that one knows who is on the way.
/// </summary>
public class WorldClosing : ModSystem
{
	private const int EmptyTime = 600; // Updates that a world stays open without players. The library itself closes it after 30 seconds.

	private static int[] destinations, locations;
	private static List<Subworld> worlds;
	private static FieldInfo link;
	private static int[] emptyFor;

	public override void Load()
	{
		if (!Main.dedServ)
			return;

		const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		Type system = typeof(SubworldSystem);
		if (Program.LaunchParameters.ContainsKey(WorldServers.MainServerArgument))
		{
			MethodInfo checkClients = typeof(SubworldLibrary.SubworldLibrary).GetMethod("CheckClients", any);
			if (checkClients == null)
				Warn("CheckClients");
			else
				MonoModHooks.Add(checkClients, StayOpen);
			return;
		}

		destinations = system.GetField("pendingMoves", any)?.GetValue(null) as int[];
		locations = system.GetField("playerLocations", any)?.GetValue(null) as int[];
		worlds = system.GetField("subworlds", any)?.GetValue(null) as List<Subworld>;
		link = typeof(Subworld).GetField("link", any);
		if (destinations == null || locations == null || worlds == null || link == null)
		{
			Warn($"{destinations != null} {locations != null} {worlds != null} {link != null}");
			link = null;
		}
	}

	private void Warn(string missing)
		=> Mod.Logger.Warn($"SubworldLibrary has changed ({missing}): a player who travels while the last one leaves the other world may have to wait forever.");

	/// <summary>Runs on the server of the other world. It closes when it had players in the last update and has none now.</summary>
	private static void StayOpen(Action orig)
	{
		Netplay.HasClients = false;
		orig();
	}

	/// <summary>Runs on the main server. Players start and finish their journeys in the same thread, so nobody can slip through.</summary>
	public override void PostUpdateEverything()
	{
		if (link == null || SubworldSystem.Current != null || Main.netMode != 2)
			return;

		emptyFor ??= new int[worlds.Count];
		for (int id = 0; id < worlds.Count; id++)
		{
			if (link.GetValue(worlds[id]) == null || Array.IndexOf(locations, id) >= 0 || Array.IndexOf(destinations, id) >= 0)
				emptyFor[id] = 0;
			else if (++emptyFor[id] == EmptyTime)
			{
				Mod.Logger.Info($"Closing {worlds[id].Name}, nobody has been there for {EmptyTime / 60} s");
				SubworldSystem.StopSubserver(id);
			}
		}
	}

	public override void Unload()
	{
		destinations = locations = emptyFor = null;
		worlds = null;
		link = null;
	}
}
