using System.IO;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PlaceKit.Sides;

/// <summary>
/// How a player begins and ends a war. Nobody guesses from a hit what somebody wanted: a weapon that swings by itself,
/// pierces or explodes hits anybody. So the player has to say it, and until then weapons go through the people.
/// </summary>
public static class War
{
	/// <summary>Tiles around the area that still belong to the fight.</summary>
	public const int Reach = 60;

	public static bool IsAtWar(Player player, Place place) => place != null && place.Get<Relations>().IsEnemy(Side.Of(player));

	/// <summary>The player on this computer has said clearly that they want to fight. Other ways to say it can call this too.</summary>
	public static void Ask(Place place)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.SendDeclare(place);
		else
			Declare(place, Main.LocalPlayer);
	}

	/// <summary>Ends the war by paying. In multiplayer the server decides first; the money is taken when it answers.</summary>
	/// <returns>False without enough money.</returns>
	public static bool Apologize(Place place)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
		{
			if (!Main.LocalPlayer.CanAfford(Price))
				return false;
			Packets.SendApologize(place);
			return true;
		}
		if (!Main.LocalPlayer.BuyItem(Price))
			return false;
		MakePeace(place, Main.LocalPlayer);
		return true;
	}

	public static int Price => (int)System.Math.Min(int.MaxValue, Item.buyPrice(silver: 1) * (long)PlaceKitConfig.Rules.ApologySilver);

	/// <summary>Near the place, or near somebody who lives there and is on the way.</summary>
	internal static bool IsNear(Player player, Place place)
	{
		if (place.DistanceTo(player.Center) <= Reach)
			return true;
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.GetGlobalNPC<Member>().Home == place && player.Distance(npc.Center) < Reach * 16)
				return true;
		}
		return false;
	}

	// Where the world is calculated.

	internal static bool Declare(Place place, Player player)
	{
		if (!PlaceKitConfig.Rules.PlayersMayAttack)
		{
			Say(player, "Forbidden", place);
			return false;
		}
		if (player.dead || !IsNear(player, place) || IsAtWar(player, place))
			return false;
		place.Get<Relations>().Declare(Side.Of(player));
		place.Get<Life.Favour>().Do<Law.AttackedUs>(player);
		if (place.State.IsNormal)
			Atlas.SetState<Alert>(place);
		Say(player, "Declared", place);
		return true;
	}

	internal static void MakePeace(Place place, Player player)
	{
		place.Get<Relations>().MakePeace(Side.Of(player), forgive: true);
		if (PlaceKitConfig.Rules.PlacesPunish)
			place.Get<Life.Favour>().RaiseTo<Law.Apologized>(player, PlaceKitConfig.Rules.PunishAt / 2 + 1); // Or everything would begin again at once.
		Say(player, "Peace", place);
	}

	/// <summary>Where the world is calculated: only a living player who is near and has something to apologize for is heard.</summary>
	internal static void AcceptApology(Place place, Player player)
	{
		if (player.dead || place.DistanceTo(player.Center) > Reach || !(IsAtWar(player, place) || place.Get<Relations>().HoldsGrudge(Side.Of(player))))
			return;
		MakePeace(place, player);
		Packets.SendPay(place, player);
	}

	private static void Say(Player player, string key, Place place)
	{
		key = "Mods.PlaceKit.War." + key;
		var color = new Color(255, 120, 100);
		if (Main.netMode == NetmodeID.Server)
			Terraria.Chat.ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key, Language.Exists(place.Name) ? NetworkText.FromKey(place.Name) : place.Name), color, player.whoAmI);
		else
			Main.NewText(Language.GetTextValue(key, place.DisplayName), color);
	}
}

/// <summary>To begin a war with a key: hold it for a second while the mouse is on somebody who lives there.</summary>
public class WarKey : ModPlayer
{
	private static int HoldFor => PlaceKitConfig.Rules.HoldSquareFor;

	/// <summary>From 0 to 1.</summary>
	public float Held => (float)held / HoldFor;

	/// <summary>Whose people the mouse points at while the key is down.</summary>
	public Place Target { get; private set; }

	private int held;

	public override void PostUpdate()
	{
		if (Player.whoAmI != Main.myPlayer)
			return;
		Place now = PlaceKit.AttackKey?.Current == true ? Member.UnderMouse()?.GetGlobalNPC<Member>().Home : null;
		if (now == null || now != Target || War.IsAtWar(Player, now))
			held = 0;
		else if (++held == HoldFor)
			War.Ask(now);
		Target = now;
	}
}
