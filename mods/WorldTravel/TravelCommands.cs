using System;
using System.Linq;
using SubworldLibrary;
using Terraria.ModLoader;
using WorldTravel.Boats;
using WorldTravel.Worlds;

namespace WorldTravel;

// Both run on the client. In multiplayer SubworldLibrary asks the main server to move this player only.
/// <summary>Without a name to the island, otherwise to the world whose name contains the word. Every world of this mod is found by itself.</summary>
public class TravelCommand : ModCommand
{
	public override string Command => "travel";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/travel [name]";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = string.Join("", args);
		CustomWorld world = word == "" ? ModContent.GetInstance<Island.Island>() : Find(word);
		if (world == null)
			caller.Reply(Mod.GetLocalization("Travel.Unknown").Format(string.Join(", ", Mod.GetContent<CustomWorld>().Select(known => $"{known.DisplayName} ({known.Name})"))));
		else if (SubworldSystem.Current == world)
			caller.Reply(Mod.GetLocalization("Travel.Here").Format(world.DisplayName));
		else
			Sailor.SailTo(world);
	}

	/// <returns>Null when no world is called like that.</returns>
	public static CustomWorld Find(string word) => ModContent.GetInstance<WorldTravel>().GetContent<CustomWorld>()
		.FirstOrDefault(world => new[] { world.Name, world.DisplayName.Value }.Any(name => name.Replace(" ", "").Contains(word, StringComparison.OrdinalIgnoreCase)));
}

public class HomeCommand : ModCommand
{
	public override string Command => "home";
	public override CommandType Type => CommandType.Chat;
	public override void Action(CommandCaller caller, string input, string[] args) => SubworldSystem.Exit();
}
