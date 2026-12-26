using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>Teleports the player in every way, then travels to the other world and back. Started with -probeteleport.</summary>
public static class TeleportProbe
{
	private const int Settle = 80, WorldTimeout = 45 * 60;
	private static readonly string[] Steps = { "potion", "recall", "conch", "rod", "demon", "recall", "potion", "rod", "conch", "recall", "travel", "home" };
	private static int step = -1, startedAt, together;
	private static Vector2 start;
	private static string world;
	private static int arrivedAt;

	public static bool Done => step >= Steps.Length;

	/// <summary>Returns lines for the result file.</summary>
	public static IEnumerable<string> Update(int ticks, long now)
	{
		Player player = Main.LocalPlayer;
		if (step < 0)
		{
			// Both players start at the same moment, so each can see the other.
			if (Main.CurrentFrameFlags.ActivePlayersCount >= 2 && ++together > 8 * 60)
				Begin(0, ticks, player);
			yield break;
		}
		if (Done)
			yield break;

		string kind = Steps[step];
		if (kind is "travel" or "home")
		{
			if (arrivedAt == 0 && Main.worldName != world)
				arrivedAt = ticks;
			bool arrived = arrivedAt != 0 && ticks - arrivedAt >= 5 * 60;
			if (!arrived && ticks - startedAt < WorldTimeout)
				yield break;
			float fromSpawn = Vector2.Distance(player.position, new Vector2(Main.spawnTileX, Main.spawnTileY) * 16);
			yield return string.Create(CultureInfo.InvariantCulture, $"trip {now} {kind} {(arrived ? 1 : 0)} {Main.maxTilesX}x{Main.maxTilesY} {fromSpawn:F0}");
			Begin(step + 1, ticks, player);
			yield break;
		}

		if (ticks - startedAt < Settle)
			yield break;
		yield return string.Create(CultureInfo.InvariantCulture, $"teleport {now} {kind} {Vector2.Distance(start, player.position):F0}");
		Begin(step + 1, ticks, player);
	}

	private static void Begin(int next, int ticks, Player player)
	{
		step = next;
		startedAt = ticks;
		arrivedAt = 0;
		start = player.position;
		world = Main.worldName;
		if (Done)
			return;

		switch (Steps[step])
		{
			// The server moves the player, as it does for these items and for pylons.
			case "potion":
				NetMessage.SendData(73, -1, -1, null, 0);
				break;
			case "conch":
				NetMessage.SendData(73, -1, -1, null, 1);
				break;
			case "demon":
				NetMessage.SendData(73, -1, -1, null, 2);
				break;
			case "recall":
				player.Spawn(PlayerSpawnContext.RecallFromItem);
				break;
			// The client moves the player and tells the others.
			case "rod":
				player.UnityTeleport(player.position + new Vector2(player.position.X > Main.maxTilesX * 8 ? -900 : 900, 0));
				break;
			case "travel":
				Call("Enter", "WorldTravel/Island");
				break;
			case "home":
				Call("Exit");
				break;
		}
	}

	private static void Call(string method, params object[] arguments)
		=> ModLoader.GetMod("SubworldLibrary").Code.GetType("SubworldLibrary.SubworldSystem", true)
			.GetMethod(method, Array.ConvertAll(arguments, a => a.GetType())).Invoke(null, arguments);
}
