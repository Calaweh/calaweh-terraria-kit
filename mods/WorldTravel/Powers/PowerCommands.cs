using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Powers;

/// <summary>What is switched on for the player at this computer. Static, so it stays on when travelling to another world.</summary>
public static class ActivePowers
{
	public static bool God, Fast, Fly, Dig, Teleport;
}

/// <summary>A chat command that switches one power on or off.</summary>
public abstract class PowerCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;

	protected abstract ref bool Power { get; }

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		Power = !Power;
		string key = $"Powers.{Command}." + (Power ? "On" : "Off");
		caller.Reply(Mod.GetLocalization(key).Value, Power ? Color.Gold : Color.LightGray);
	}
}

public class GodCommand : PowerCommand
{
	public override string Command => "god";
	protected override ref bool Power => ref ActivePowers.God;
}

public class FastCommand : PowerCommand
{
	public override string Command => "fast";
	protected override ref bool Power => ref ActivePowers.Fast;
}

public class FlyCommand : PowerCommand
{
	public override string Command => "fly";
	protected override ref bool Power => ref ActivePowers.Fly;
}

public class DigCommand : PowerCommand
{
	public override string Command => "dig";
	protected override ref bool Power => ref ActivePowers.Dig;
}

public class TeleportCommand : PowerCommand
{
	public override string Command => "tp";
	protected override ref bool Power => ref ActivePowers.Teleport;
}

/// <summary>Gives gold coins, for trying things that cost money. Not a switch: every use gives them once.</summary>
public class MoneyCommand : ModCommand
{
	private const int Usual = 100, Most = 100_000;

	public override string Command => "money";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/money [gold]";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		int gold = Usual;
		if (args.Length > 0 && (!int.TryParse(args[0], out gold) || gold < 1 || gold > Most))
		{
			caller.Reply(Mod.GetLocalization("Powers.money.Which").Format(Most), Color.LightGray);
			return;
		}
		Give(caller.Player, gold);
		caller.Reply(Mod.GetLocalization("Powers.money.Given").Format(gold), Color.Gold);
	}

	internal static void Give(Player player, int gold)
	{
		int[] coins = Utils.CoinsSplit((long)gold * Item.buyPrice(gold: 1)); // Copper, silver, gold, platinum.
		for (int i = 0; i < coins.Length; i++)
		{
			if (coins[i] > 0)
				player.QuickSpawnItem(player.GetSource_Misc("Money"), ItemID.CopperCoin + i, coins[i]);
		}
	}
}
