using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>
/// A sheep in a village pasture. It stands, walks a little, grazes, and stays near home.
/// What it does is chosen only where the world is calculated and kept in <c>NPC.ai</c>;
/// every computer then walks it the same way.
/// </summary>
public class Sheep : ModNPC
{
	private const int Stand = 0, Left = 1, Right = 2, Graze = 3;
	private const float WalkSpeed = 0.6f; // Pixels per update.
	private const int HomeRange = 3 * 16; // Pixels from home it may walk.
	private const int StandLeast = 2 * 60, StandMost = 5 * 60, GrazeLeast = 3 * 60, GrazeMost = 7 * 60, WalkLeast = 2 * 60, WalkMost = 4 * 60;

	private float walked; // Pixels walked, for the walking frames.

	// NPC.ai[0]: what it does now (Stand, Left, Right or Graze).
	// NPC.ai[1], NPC.ai[2]: home, X of its middle and Y of the ground under it, in pixels.
	// NPC.ai[3]: updates left for what it does. Only the side that calculates the world changes it.

	public override void SetStaticDefaults()
	{
		Main.npcFrameCount[Type] = 7; // 0 stands; 1-4 walks; 5-6 grazes.
		NPCID.Sets.UsesMultiplayerProximitySyncing[Type] = false; // The ai tells all there is to know.
		NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
	}

	public override void SetDefaults()
	{
		(NPC.width, NPC.height) = (40, 28);
		(NPC.lifeMax, NPC.defense, NPC.damage, NPC.knockBackResist) = (5, 0, 0, 0f);
		(NPC.friendly, NPC.aiStyle, NPC.npcSlots) = (true, -1, 0);
		NPC.immortal = NPC.dontTakeDamage = NPC.dontTakeDamageFromHostiles = true;
		NPC.ShowNameOnHover = false;
		(NPC.HitSound, NPC.DeathSound) = (SoundID.NPCHit1, null);
	}

	public override bool CheckActive() => false;
	public override bool NeedSaving() => false; // The flock makes it again from the places.
	public override bool CanChat() => false;
	public override bool? CanBeHitByItem(Player player, Item item) => false;
	public override bool? CanBeHitByProjectile(Projectile projectile) => false;

	public override void AI()
	{
		if (NPC.ai[1] == 0) // Put down by hand: stay where it is.
			(NPC.ai[1], NPC.ai[2]) = (NPC.Center.X, NPC.Bottom.Y);
		if (Atlas.IsAuthority)
			Think();
		int action = (int)NPC.ai[0];
		if (action == Left || action == Right)
		{
			int direction = action == Left ? -1 : 1;
			NPC.direction = NPC.spriteDirection = direction;
			NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, direction * WalkSpeed, 0.1f);
		}
		else
		{
			NPC.velocity.X *= 0.8f;
			if (Math.Abs(NPC.velocity.X) < 0.05f)
				NPC.velocity.X = 0;
		}
		if (action == Left || action == Right)
			Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
	}

	/// <summary>Counts down what it does and chooses again when it is over or blocked. Only where the world is calculated.</summary>
	private void Think()
	{
		int action = (int)NPC.ai[0];
		bool walks = action == Left || action == Right;
		bool blocked = walks && !CanWalk(action == Left ? -1 : 1);
		if (!blocked && --NPC.ai[3] > 0)
			return;
		Choose(blocked ? (action == Left ? -1 : 1) : 0);
	}

	/// <summary>Chooses the next thing to do. <paramref name="turnedFrom"/> is the way it cannot walk, or 0.</summary>
	private void Choose(int turnedFrom)
	{
		int action = Main.rand.Next(4); // Stand, left, right or graze, each as often.
		if (action == Left || action == Right)
		{
			int direction = action == Left ? -1 : 1;
			if (direction == turnedFrom || !CanWalk(direction))
			{
				direction = -direction;
				if (CanWalk(direction))
					action = direction < 0 ? Left : Right;
				else
					action = Main.rand.Next(2) == 0 ? Stand : Graze; // Nowhere to walk.
			}
		}
		NPC.ai[3] = action switch
		{
			Stand => Main.rand.Next(StandLeast, StandMost),
			Graze => Main.rand.Next(GrazeLeast, GrazeMost),
			_ => Main.rand.Next(WalkLeast, WalkMost),
		};
		if (action != (int)NPC.ai[0]) // Only a change needs telling.
		{
			NPC.ai[0] = action;
			NPC.netUpdate = true;
		}
	}

	/// <summary>False when the way is out of home's reach, ends in a drop or goes into a wall it cannot step over.</summary>
	private bool CanWalk(int direction)
	{
		if (Math.Abs(NPC.Center.X + direction * 16 - NPC.ai[1]) > HomeRange)
			return false;
		float front = direction > 0 ? NPC.position.X + NPC.width : NPC.position.X;
		int x = (int)((front + direction * 4) / 16f), ground = (int)((NPC.Bottom.Y + 4) / 16f);
		if (!WorldGen.InWorld(x, ground, 10))
			return false;
		bool floor = Solid(x, ground) || Solid(x, ground - 1); // Flat ground or a step one tile high.
		return floor && !Solid(x, ground - 2); // Nothing taller and no wall.
	}

	private static bool Solid(int x, int y) => Main.tile[x, y].HasTile && Main.tileSolid[Main.tile[x, y].TileType] && !Main.tileSolidTop[Main.tile[x, y].TileType];

	public override void FindFrame(int frameHeight)
	{
		int action = (int)NPC.ai[0];
		if (action == Left || action == Right)
		{
			walked += Math.Abs(NPC.velocity.X);
			NPC.frame.Y = (1 + (int)(walked / 6f) % 4) * frameHeight; // Steps by distance walked, not by time.
		}
		else if (action == Graze)
		{
			walked = 0;
			NPC.frame.Y = (5 + (int)(Main.GameUpdateCount / 30 % 2)) * frameHeight;
		}
		else
		{
			walked = 0;
			NPC.frame.Y = 0;
		}
	}

	/// <summary>Called where the world is calculated when a sheep is no longer wanted.</summary>
	internal static void Vanish(NPC npc)
	{
		npc.active = false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
	}
}

/// <summary>
/// Keeps one sheep at every "sheep" spot of every place while a player is near.
/// Only runs in single player and on the server, once a second.
/// </summary>
public class Flock : ModSystem
{
	private const int ShowWithin = 150 * 16, HideBeyond = 200 * 16; // Pixels from the nearest player.

	// Every update.

	public override void PostUpdateWorld()
	{
		if (!Atlas.IsAuthority || Main.GameUpdateCount % 60 != 0)
			return;
		List<Vector2> homes = Homes();
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.type != ModContent.NPCType<Sheep>())
				continue;
			int at = homes.FindIndex(home => home.X == npc.ai[1] && home.Y == npc.ai[2]);
			if (at < 0 || NearestPlayer(new Vector2(npc.ai[1], npc.ai[2])) > HideBeyond)
			{
				Sheep.Vanish(npc);
				if (at >= 0)
					homes.RemoveAt(at); // Gone because nobody is near; comes back when somebody is.
				continue;
			}
			homes.RemoveAt(at); // Already there.
		}
		foreach (Vector2 home in homes)
		{
			if (NearestPlayer(home) > ShowWithin)
				continue;
			NPC npc = NPC.NewNPCDirect(null, (int)home.X, (int)home.Y, ModContent.NPCType<Sheep>());
			if (npc == null || npc.whoAmI == Main.maxNPCs)
				continue; // No room; tried again next second.
			(npc.ai[0], npc.ai[1], npc.ai[2], npc.ai[3]) = (0f, home.X, home.Y, 0f);
			npc.netUpdate = true;
		}
	}

	/// <summary>Where a sheep belongs at every "sheep" spot of every place, in pixels.</summary>
	private static List<Vector2> Homes()
	{
		var homes = new List<Vector2>();
		foreach (Place place in Atlas.All)
		{
			foreach (Spot spot in place.SpotsOf("sheep"))
				homes.Add(new Vector2(spot.Tile.X * 16 + 8, spot.Tile.Y * 16));
		}
		return homes;
	}

	private static float NearestPlayer(Vector2 home)
	{
		float nearest = float.MaxValue;
		foreach (Player player in Main.ActivePlayers)
			nearest = Math.Min(nearest, Vector2.Distance(player.Center, home));
		return nearest;
	}
}
