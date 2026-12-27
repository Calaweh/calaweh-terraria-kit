using System;
using System.IO;
using Microsoft.Xna.Framework;
using PathKit.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PathKit.Game;

/// <summary>
/// Takes over the walking of the game's own town people and ground monsters, and leaves everything else to the game: what they say, sell and attack, when they jump, and doors.
/// Nothing in the files of the game changes. Each half has its own switch in <see cref="PathConfig"/>.
/// </summary>
internal sealed class OldWalkers : GlobalNPC
{
	private const float Standing = 0, Walking = 1; // What the game writes into ai[0] of town people.
	private const float TownSpeed = 1.1f, TownPush = 0.12f, Push = 0.15f;
	private const int Around = 25, HomeRange = 40; // Tiles.
	private const int Patience = 60 * 60, LeastRest = 60 * 40, MostRest = 60 * 150; // Updates.
	private const int Together = 6; // Tiles: monsters that hunt the same player share a way.
	private const float Reach = 100 * 16, FastestMonster = 4;

	private Point? goal;
	private int time, rest = LeastRest / 2;
	private float speed = 1, before; // Of a monster: how fast the game lets it run, and its last real speed.

	public override bool InstancePerEntity => true;

	public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => lateInstantiation && !npc.boss && (npc.townNPC && npc.aiStyle == NPCAIStyleID.Passive || npc.type < NPCID.Count && npc.aiStyle == NPCAIStyleID.Fighter);

	public override void PostAI(NPC npc)
	{
		if (npc.aiStyle == NPCAIStyleID.Passive && PathConfig.Rules.TownPeopleFindWays)
			WalkInTown(npc);
		else if (npc.aiStyle == NPCAIStyleID.Fighter && PathConfig.Rules.MonstersFindWays)
			Hunt(npc);
	}

	// Town people.

	private void WalkInTown(NPC npc)
	{
		if (npc.ai[0] is not (Standing or Walking) || npc.wet || IsTalking(npc))
		{
			if (goal != null)
				Walker.Of(npc).Stop();
			return; // The game knows better: they sit, fight, swim or talk.
		}
		if (Main.netMode != NetmodeID.MultiplayerClient)
			Decide(npc);
		if (goal is not Point there)
			return;
		Walker walker = Walker.Of(npc);
		if (!walker.Follow(npc, there, out int direction))
		{
			SetGoal(npc, null);
			return;
		}
		if (walker.IsClimbing)
		{
			npc.ai[0] = Standing;
			return;
		}
		if (direction == 0)
			return;
		(npc.ai[0], npc.ai[1]) = (Walking, Math.Max(npc.ai[1], 30));
		npc.direction = npc.spriteDirection = direction;
		npc.velocity.X = Math.Clamp(before + direction * TownPush, -TownSpeed, TownSpeed);
		before = npc.velocity.X;
	}

	private static bool IsTalking(NPC npc)
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.talkNPC == npc.whoAmI)
				return true;
		}
		return false;
	}

	/// <summary>Home at night and in the rain. Otherwise they stay for a while, and then go to some place nearby.</summary>
	private void Decide(NPC npc)
	{
		var home = new Point(npc.homeTileX, npc.homeTileY);
		bool hasHome = !npc.homeless && home.X > 0 && home.Y > 0, staysIn = !Main.dayTime || Main.raining || Main.eclipse || Main.slimeRain;
		time++;
		if (staysIn && hasHome)
		{
			bool isThere = Math.Abs(npc.Center.X / 16 - home.X) < 3 && Math.Abs(npc.Bottom.Y / 16 - home.Y) < 3;
			SetGoal(npc, isThere ? null : home);
			return;
		}
		if (goal != null)
		{
			if (time > Patience || staysIn || Walker.Of(npc).IsBlocked)
				SetGoal(npc, null);
			return;
		}
		if (staysIn || --rest > 0)
			return;
		rest = Main.rand.Next(LeastRest, MostRest);
		Point middle = hasHome ? home : npc.Bottom.ToTileCoordinates();
		var steps = new Steps(Paths.Ground, Walker.BodyOf(npc));
		for (int tries = 0; tries < 8; tries++)
		{
			if (steps.Below(new Spot(middle.X + Main.rand.Next(-Around, Around + 1), middle.Y + Main.rand.Next(-Around / 2, Around / 2)), Around) is not Spot spot || Main.tile[spot.X, spot.Y - 1].LiquidAmount > 0 || Math.Abs(spot.X - npc.Center.X / 16) > HomeRange)
				continue;
			SetGoal(npc, new Point(spot.X, spot.Y));
			return;
		}
	}

	private void SetGoal(NPC npc, Point? wanted)
	{
		if (goal == wanted)
			return;
		(goal, time, before) = (wanted, 0, npc.velocity.X);
		if (wanted == null)
			Walker.Of(npc).Stop();
		if (Main.netMode == NetmodeID.Server)
			npc.netUpdate = true;
	}

	// Only the server chooses the goal of town people. Monsters hunt their target, which all computers know.

	public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
	{
		bits.WriteBit(goal != null);
		if (goal is not Point there)
			return;
		writer.Write((short)there.X);
		writer.Write((short)there.Y);
	}

	public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader) => goal = bits.ReadBit() ? new Point(reader.ReadInt16(), reader.ReadInt16()) : null;

	// Monsters.

	/// <summary>The game runs straight at the player. This only helps where that is the wrong direction, or where a rope or a platform leads on.</summary>
	private void Hunt(NPC npc)
	{
		if (!npc.HasValidTarget || npc.noTileCollide || npc.noGravity || npc.wet)
			return;
		Player player = Main.player[npc.target];
		Walker walker = Walker.Of(npc);
		if (player.dead || npc.Distance(player.Center) > Reach || !NPC.DespawnEncouragement_AIStyle3_Fighters_NotDiscouraged(npc.type, npc.position, npc))
		{
			walker.Stop(); // Such as a zombie in the morning: it goes away.
			return;
		}
		bool isStraight = Math.Abs(npc.Bottom.Y - player.Bottom.Y) < 24 && !walker.IsClimbing && Collision.CanHit(npc.position, npc.width, npc.height, player.position, player.width, player.height);
		if (isStraight || !walker.Follow(npc, player.Bottom.ToTileCoordinates(), out int direction, Together) || walker.IsBlocked)
		{
			speed = Math.Clamp(Math.Max(speed * 0.995f, Math.Abs(npc.velocity.X)), 1, FastestMonster);
			before = npc.velocity.X;
			return;
		}
		npc.ai[3] = 0; // The game counts how long it is stuck, and then turns it round.
		if (walker.IsClimbing || direction == 0)
			return;
		if (npc.velocity.Y == 0 || Math.Sign(npc.velocity.X) != direction)
			npc.velocity.X = Math.Clamp(before + direction * Push, -speed, speed);
		npc.direction = npc.spriteDirection = direction;
		before = npc.velocity.X;
	}
}
