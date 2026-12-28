using System;
using System.Collections.Generic;
using PlaceKit.Life;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Law;

/// <summary>Takes coins from a player. In multiplayer only their own computer can do that, so the answer comes a moment later.</summary>
public sealed class Takings : ModSystem
{
	private static readonly Dictionary<int, (int Most, Action<int> Then)> asked = new(); // By number of the player.

	/// <param name="then">Gets what was really taken, in copper. Never called when the player leaves.</param>
	public static void From(Place place, Player player, int copper, Action<int> then)
	{
		if (Main.netMode != NetmodeID.Server)
		{
			then(Coins.Take(player.inventory, Main.InventoryAmmoSlotsStart, copper));
			return;
		}
		asked[player.whoAmI] = (copper, then);
		Packets.SendRob(place, player, copper);
	}

	internal static void Answer(Player player, int copper)
	{
		if (asked.Remove(player.whoAmI, out var question))
			question.Then(Math.Clamp(copper, 0, question.Most));
	}

	public override void ClearWorld() => asked.Clear();
	public override void Unload() => asked.Clear();
}
