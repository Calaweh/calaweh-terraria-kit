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
	private static Vector2 target; // Where to stand now.
	private static int departureWorld;
	private static bool sailingHome;
	private static int arrival; // The end of the next map at which the boat arrives: -1 left, 1 right, 0 for none.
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

	/// <summary>Over the sea at the end of this map to the next one.</summary>
	/// <param name="side">Where it is left: whoever sails to the right arrives at the left.</param>
	public static void SailOn(Subworld world, int side)
	{
		arrival = -side;
		SubworldSystem.Enter(world.FullName);
	}

	public static void SailHome()
	{
		sailingHome = true;
		SubworldSystem.Exit();
	}

	public override void OnEnterWorld()
	{
		(wait, target) = (0, departure);
		int side = arrival;
		arrival = 0;
		if (side != 0 && SubworldSystem.Current is Lands.WideLands && Lands.Voyage.PierOn(side) is Point pier)
			(wait, target) = (LongestWait, pier.ToWorldCoordinates(8, 0) - new Vector2(Player.width / 2f, Player.height));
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
			Player.Teleport(target, TeleportationStyleID.TeleporterTile);
			if (Main.netMode == NetmodeID.MultiplayerClient)
				NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI, target.X, target.Y, TeleportationStyleID.TeleporterTile);
		}

		// In multiplayer the ground arrives a little later. Do not fall through it.
		Player.position = target;
		Player.velocity = Vector2.Zero;
		Player.fallStart = (int)(target.Y / 16);
		bool groundIsHere = Main.netMode == NetmodeID.SinglePlayer || Main.sectionManager.TileLoaded((int)(target.X / 16), (int)(target.Y / 16) + 4);
		wait = groundIsHere ? 0 : wait - 1;
	}
}
