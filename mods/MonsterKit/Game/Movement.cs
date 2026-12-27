using System;
using Microsoft.Xna.Framework;
using MonsterKit.Core;
using Terraria;
using Terraria.ID;

namespace MonsterKit.Game;

/// <summary>Carries out a monster's order. Call one of these from <c>ModNPC.AI</c>, or read the order and move it yourself.</summary>
public static class Movement
{
	private const float BulletSight = 400;
	private const float ReadyDistance = 48; // This close to its station a monster counts as ready.
	private const float ShortestShot = 120;
	private const int Patience = 110; // After this long any place from where it can hit the player will do. Less than Timing.GatherLimit.
	private const int BlinkDelay = 40, BlinkSearch = 7, BlinkHeight = 24;

	/// <summary>For monsters that fly or swim.</summary>
	public static void Fly(NPC npc, float maxSpeed, float acceleration)
	{
		CoordinatedNPC monster = npc.GetGlobalNPC<CoordinatedNPC>();
		if (IsLeftToAttack(npc, monster))
			return;
		if (StationOf(monster) is Vector2 station)
			monster.Ready = Vector2.Distance(npc.Center, station) < ReadyDistance || monster.OrderAge > Patience && CanHit(npc, npc.Center, Main.player[monster.Order.Target]);

		Vector2 change = WantedChange(npc, maxSpeed, acceleration) + FlockForce(npc);
		npc.velocity = Steering.Limit(npc.velocity + change, maxSpeed);
		npc.direction = npc.spriteDirection = npc.velocity.X >= 0 ? 1 : -1;
	}

	/// <summary>For monsters on the ground. They jump over obstacles but do not search for a path.</summary>
	public static void Walk(NPC npc, float maxSpeed, float acceleration, float jumpSpeed = 7)
	{
		CoordinatedNPC monster = npc.GetGlobalNPC<CoordinatedNPC>();
		if (monster.Order.Role is Role.Windup or Role.Strike && IsLeftToAttack(npc, monster, whileWindup: true))
		{
			npc.velocity.X *= 0.8f; // Stands still to aim.
			return;
		}
		if (StationOf(monster) is Vector2 station)
		{
			bool arrived = Math.Abs(npc.Center.X - station.X) < ReadyDistance;
			monster.Ready = npc.velocity.Y == 0 && (arrived || monster.OrderAge > Patience) && CanHit(npc, npc.Center, Main.player[monster.Order.Target]);
		}

		float change = WantedChange(npc, maxSpeed, acceleration).X + FlockForce(npc).X;
		npc.velocity.X = Math.Clamp(npc.velocity.X + change, -maxSpeed, maxSpeed);
		npc.direction = npc.spriteDirection = npc.velocity.X >= 0 ? 1 : -1;

		if (npc.collideX && npc.velocity.Y == 0)
			npc.velocity.Y = -jumpSpeed;
		Collision.StepUp(ref npc.position, ref npc.velocity, npc.width, npc.height, ref npc.stepSpeed, ref npc.gfxOffY);
	}

	/// <summary>For monsters that teleport to their station. They stand still otherwise, so they need a <see cref="Tactic"/>.</summary>
	public static void Blink(NPC npc)
	{
		CoordinatedNPC monster = npc.GetGlobalNPC<CoordinatedNPC>();
		npc.velocity.X *= 0.8f;
		Player player = Main.player[monster.Order.Role == Role.Follow ? npc.target : monster.Order.Target];
		bool gathers = StationOf(monster) != null;
		if ((StationOf(monster) ?? PlaceToKeepUp(npc, monster, player)) is not Vector2 station)
			return;

		npc.direction = npc.spriteDirection = player.Center.X >= npc.Center.X ? 1 : -1;
		if (gathers) // The player may have moved away, or closer to where it stands.
			monster.Ready = (monster.Ready || monster.OrderAge > Patience) && CanHit(npc, npc.Center, player);
		if (monster.Ready || monster.OrderAge % BlinkDelay != BlinkDelay - 1)
		{
			if (!monster.Ready && !Main.dedServ)
				Dust.NewDustDirect(npc.position, npc.width, npc.height, DustID.Shadowflame, 0, -2).noGravity = true;
			return;
		}
		// All members got this order in the same update, so they also teleport in the same update.
		if (Main.netMode != NetmodeID.MultiplayerClient && TryFindGround(npc, player, station, out Vector2 place))
		{
			npc.Teleport(place, TeleportationStyleID.RodOfDiscord);
			npc.velocity = Vector2.Zero;
			npc.netUpdate = true;
			monster.Ready = gathers;
		}
	}

	/// <summary>The free floor nearest to a station from where the player can be hit.</summary>
	private static bool TryFindGround(NPC npc, Player player, Vector2 station, out Vector2 place)
	{
		int centerX = (int)(station.X / 16), feet = (int)(player.Bottom.Y / 16);
		for (int i = 0; i <= 2 * BlinkSearch; i++)
		{
			int x = centerX + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
			for (int j = 0; j <= 2 * BlinkHeight; j++)
			{
				int y = feet + (j % 2 == 0 ? j / 2 : -(j + 1) / 2);
				place = new Vector2(x * 16 + 8 - npc.width / 2f, y * 16 - npc.height);
				if (WorldGen.InWorld(x, y, 45) && WorldGen.SolidOrSlopedTile(x, y) && !Collision.SolidCollision(place, npc.width, npc.height)
					&& CanHit(npc, place + npc.Size / 2, player))
					return true;
			}
		}
		place = default;
		return false;
	}

	/// <summary>Where to go when it fell behind while others attack, or null.</summary>
	private static Vector2? PlaceToKeepUp(NPC npc, CoordinatedNPC monster, Player player)
		=> monster.Order.Role is Role.Surround or Role.Follow && player is { active: true, dead: false } && !CanHit(npc, npc.Center, player)
			? player.Center + Formation.AroundPlayer(monster.Order.Place)
			: null;

	private static bool CanHit(NPC npc, Vector2 from, Player player)
		=> Vector2.Distance(from, player.Center) is > ShortestShot and float distance && distance < (TraitsOf(npc).Attack?.Range ?? float.MaxValue) && Collision.CanHitLine(from, 1, 1, player.Center, 1, 1);

	/// <summary>Where the monster should wait now, or null when it has no such order.</summary>
	private static Vector2? StationOf(CoordinatedNPC monster)
		=> monster.Order.Role is Role.Gather && Main.player[monster.Order.Target] is { active: true, dead: false } player && StationList.Get(monster.Order.Place) is Station station
			? player.Center + station.Offset
			: null;

	/// <summary>During a strike the attack moves the monster.</summary>
	private static bool IsLeftToAttack(NPC npc, CoordinatedNPC monster, bool whileWindup = false)
		=> (monster.Order.Role == Role.Strike || whileWindup) && TraitsOf(npc).Attack != null;

	private static MonsterTraits TraitsOf(NPC npc) => npc.GetGlobalNPC<CoordinatedNPC>().TraitsNow(npc);

	private static Vector2 WantedChange(NPC npc, float maxSpeed, float acceleration)
	{
		Order order = npc.GetGlobalNPC<CoordinatedNPC>().Order;
		switch (order.Role)
		{
			case Role.Follow when Main.npc[order.Target] is { active: true } leader:
				return Steering.Arrive(leader.Center + Formation.BehindLeader(order.Place, leader.direction) - npc.Center, leader.velocity, npc.velocity, maxSpeed, acceleration);

			case Role.Surround when Main.player[order.Target] is { active: true, dead: false } player:
				return Steering.Arrive(player.Center + Formation.AroundPlayer(order.Place) - npc.Center, player.velocity, npc.velocity, maxSpeed, acceleration);

			case Role.Gather or Role.Windup or Role.Rest when Main.player[order.Target] is { active: true, dead: false } player && StationList.Get(order.Place) is Station station:
				return Steering.Arrive(player.Center + station.Offset - npc.Center, player.velocity, npc.velocity, maxSpeed, acceleration);

			case Role.Attack or Role.Strike when Main.player[order.Target] is { active: true, dead: false } player:
				return Hunt(npc, player, maxSpeed, acceleration);
		}

		if (npc.HasValidTarget)
			return Hunt(npc, Main.player[npc.target], maxSpeed, acceleration);

		npc.EncourageDespawn(60);
		return Vector2.Zero;
	}

	private static Vector2 Hunt(NPC npc, Player player, float maxSpeed, float acceleration)
	{
		if (TraitsOf(npc).Brain?.Invoke() is Brain brain)
		{
			Projectile bullet = NearestBullet(npc);
			return brain.Decide(new Senses(npc.velocity, player.Center - npc.Center, player.velocity,
				bullet?.Center - npc.Center, bullet?.velocity ?? Vector2.Zero)) * acceleration;
		}

		return Steering.Chase(player.Center - npc.Center, npc.velocity, maxSpeed, acceleration);
	}

	private static Vector2 FlockForce(NPC npc)
	{
		int index = Coordination.IndexOf(npc);
		return index >= 0 && TraitsOf(npc).Flock is FlockRules rules
			? Flock.Steer(Coordination.Snapshot, index, rules)
			: Vector2.Zero;
	}

	private static Projectile NearestBullet(NPC npc)
	{
		Projectile nearest = null;
		float best = BulletSight * BulletSight;
		foreach (Projectile projectile in Main.ActiveProjectiles)
		{
			if (!projectile.friendly || projectile.damage <= 0)
				continue;

			float distance = Vector2.DistanceSquared(projectile.Center, npc.Center);
			if (distance < best)
			{
				best = distance;
				nearest = projectile;
			}
		}
		return nearest;
	}
}
