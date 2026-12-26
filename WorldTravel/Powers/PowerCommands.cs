using Microsoft.Xna.Framework;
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
