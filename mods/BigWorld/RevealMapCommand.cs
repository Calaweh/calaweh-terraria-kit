using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BigWorld;

/// <summary><c>/revealmap</c> shows the whole world on the map. The game saves this for the current character and world.</summary>
public class RevealMapCommand : ModCommand
{
	public override string Command => "revealmap";
	public override CommandType Type => CommandType.Chat;
	public override string Description => Mod.GetLocalization("RevealMap.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		// In multiplayer the client only knows the parts of the world it has visited.
		if (Main.netMode != NetmodeID.SinglePlayer)
			throw new UsageException(Mod.GetLocalization("RevealMap.OnlyAlone").Value);

		Reveal();
		// Redraws the map section by section over the next seconds.
		Main.sectionManager.ClearMapDraw();
		caller.Reply(Mod.GetLocalization("RevealMap.Done").Value);
	}

	private static void Reveal()
	{
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			for (int y = 0; y < Main.maxTilesY; y++)
			{
				Main.Map.Update(x, y, byte.MaxValue);
				// Otherwise the game would also draw every tile separately, which takes minutes.
				Main.Map.ConsumeUpdate(x, y);
			}
		}
	}
}
