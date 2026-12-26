using SubworldLibrary;
using Terraria.ModLoader;

namespace WorldTravel;

// Both run on the client. In multiplayer SubworldLibrary asks the main server to move this player only.
public class TravelCommand : ModCommand
{
	public override string Command => "travel";
	public override CommandType Type => CommandType.Chat;
	public override void Action(CommandCaller caller, string input, string[] args) => SubworldSystem.Enter<Island.Island>();
}

public class HomeCommand : ModCommand
{
	public override string Command => "home";
	public override CommandType Type => CommandType.Chat;
	public override void Action(CommandCaller caller, string input, string[] args) => SubworldSystem.Exit();
}
