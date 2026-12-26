using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Boats;

/// <summary>Brings a player who sails home back to the boat they left from, instead of the spawn point. Runs on that player's own computer.</summary>
public class Sailor : ModPlayer
{
	private const int LongestWait = 10 * 60;

	private static Vector2 departure;
	private static int departureWorld;
	private static bool sailingHome;
	private static int wait;

	public static void SailTo(Subworld world)
	{
		if (SubworldSystem.Current == null)
		{
			departure = Main.LocalPlayer.position;
			departureWorld = Main.worldID;
		}
		SubworldSystem.Enter(world.FullName);
	}

	public static void SailHome()
	{
		sailingHome = true;
		SubworldSystem.Exit();
	}

	public override void OnEnterWorld()
	{
		wait = 0;
		if (SubworldSystem.Current != null)
			return;

		if (sailingHome && departureWorld == Main.worldID)
			wait = LongestWait;
		sailingHome = false;
	}

	public override void PreUpdate()
	{
		if (wait == 0 || Player.whoAmI != Main.myPlayer)
			return;

		if (wait == LongestWait)
		{
			Player.Teleport(departure, TeleportationStyleID.TeleporterTile);
			if (Main.netMode == NetmodeID.MultiplayerClient)
				NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI, departure.X, departure.Y, TeleportationStyleID.TeleporterTile);
		}

		// In multiplayer the ground arrives a little later. Do not fall through it.
		Player.position = departure;
		Player.velocity = Vector2.Zero;
		Player.fallStart = (int)(departure.Y / 16);
		bool groundIsHere = Main.netMode == NetmodeID.SinglePlayer || Main.sectionManager.TileLoaded((int)(departure.X / 16), (int)(departure.Y / 16) + 4);
		wait = groundIsHere ? 0 : wait - 1;
	}
}
