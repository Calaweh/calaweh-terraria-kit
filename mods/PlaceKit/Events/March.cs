using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Events;

/// <summary>
/// Tells attackers where to go. Monsters with an AI of their own may ignore it and chase players as always;
/// those made for attacks call <see cref="Walk"/> or read <see cref="GoalOf"/>.
/// </summary>
public class March : GlobalNPC
{
	private const float Enough = 48; // Smaller changes of the goal are not worth a message.
	private const float Sight = 18 * 16;
	private const float Near = 10 * 16; // Straight on from here, when nothing is between.

	private const float Close = 24 * 16; // From here on it takes part in the fight.
	private const float Seen = 60 * 16;
	private const int StuckAfter = 15; // Seconds.

	private Vector2? goal;
	private float closest = float.MaxValue;
	private int stuck;
	private readonly Route route = new();

	public override bool InstancePerEntity => true;

	public static Vector2? GoalOf(NPC npc) => npc.GetGlobalNPC<March>().goal;

	internal static void Send(NPC npc, Vector2 goal)
	{
		March march = npc.GetGlobalNPC<March>();
		if (march.goal is Vector2 before && Vector2.DistanceSquared(before, goal) < Enough * Enough)
			return;
		(march.goal, march.closest, march.stuck) = (goal, float.MaxValue, 0);
		npc.netUpdate = true;
	}

	/// <summary>Once per second. Whoever does not get closer for a long time is brought to the edge of the fight, if possible while nobody looks. Otherwise an attack could never end.</summary>
	internal static void HelpIfStuck(NPC npc)
	{
		March march = npc.GetGlobalNPC<March>();
		if (march.goal is not Vector2 goal)
			return;
		float distance = npc.Distance(goal);
		if (distance < Close || distance < march.closest - 16)
		{
			(march.closest, march.stuck) = (distance, 0);
			return;
		}
		if (++march.stuck < StuckAfter || march.stuck < StuckAfter * 3 && Main.player.Any(player => player.active && player.Distance(npc.Center) < Seen))
			return;
		int side = Math.Sign(npc.Center.X - goal.X);
		for (float away = Close; away >= 0; away -= 64)
		{
			if (Resident.GroundAt((goal + new Vector2(side * away, -16)).ToTileCoordinates()) is not Point ground)
				continue;
			npc.Bottom = ground.ToWorldCoordinates(8, 0);
			(npc.velocity, npc.netUpdate) = (Vector2.Zero, true);
			break;
		}
		(march.closest, march.stuck) = (float.MaxValue, 0);
	}

	public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
	{
		bitWriter.WriteBit(goal != null);
		if (goal is Vector2 there)
			binaryWriter.WriteVector2(there);
	}

	public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
		=> goal = bitReader.ReadBit() ? binaryReader.ReadVector2() : null;

	/// <summary>For the AI of a monster on the ground: goes to the nearest enemy in sight, otherwise to the goal, finds the way over steps and ropes, opens doors and jumps over what is in the way.</summary>
	/// <returns>The enemy, or null.</returns>
	public static Entity Walk(NPC npc, float speed, float jump = 7)
	{
		Entity enemy = NearestEnemy(npc);
		if ((enemy?.Center ?? GoalOf(npc)) is not Vector2 target)
			return null;
		float away = target.X - npc.Center.X;
		Route route = npc.GetGlobalNPC<March>().route;
		bool isNear = Math.Abs(away) < Near && Math.Abs(target.Y - npc.Center.Y) < 48, isTooBig = npc.width > 40 || npc.height > 58;
		if (isNear && !route.IsClimbing || isTooBig)
			route.Stop();
		else if (route.Follow(npc, target.ToTileCoordinates(), out int direction))
		{
			if (route.IsClimbing)
				return enemy;
			away = direction * 16;
		}
		if (Math.Abs(away) > 12)
		{
			npc.direction = npc.spriteDirection = Math.Sign(away);
			npc.velocity.X = MathHelper.Clamp(npc.velocity.X + npc.direction * 0.15f, -speed, speed);
		}
		else
			npc.velocity.X *= 0.8f;
		if (npc.collideX && npc.velocity.Y == 0 && !(Atlas.IsAuthority && Resident.OpenDoor(npc, npc.direction) != null))
			npc.velocity.Y = -jump;
		Collision.StepUp(ref npc.position, ref npc.velocity, npc.width, npc.height, ref npc.stepSpeed, ref npc.gfxOffY);
		return enemy;
	}

	public override bool? CanFallThroughPlatforms(NPC npc) => route.IsGoingDown ? true : null;

	private static Entity NearestEnemy(NPC npc)
	{
		string side = Side.Of(npc);
		Entity nearest = null;
		float best = Sight;
		foreach (Player player in Main.ActivePlayers)
			Offer(player, !player.dead);
		foreach (NPC other in Main.ActiveNPCs)
			Offer(other, other.ModNPC is Resident { IsDown: false } && Side.AreEnemies(side, Side.Of(other)));
		return nearest;

		void Offer(Entity entity, bool isEnemy)
		{
			if (isEnemy && entity.Distance(npc.Center) is float distance && distance < best)
				(nearest, best) = (entity, distance);
		}
	}
}
