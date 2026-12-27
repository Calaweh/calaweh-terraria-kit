using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace MonsterKit.Game;

/// <summary>
/// What a monster does when its tactic says strike. Choose one in <see cref="MonsterTraits.Attack"/>, or write a new one.
/// Both methods run on all computers after the monster's own AI. <c>age</c> is 0 in the first update. Use no fields: all monsters share one object.
/// </summary>
public interface IAttack
{
	/// <summary>From how far away it can hit, in pixels.</summary>
	float Range => 640;

	/// <summary>Shows the players what is coming.</summary>
	void Windup(NPC npc, Player player, int age);

	void Strike(NPC npc, Player player, int age);
}

/// <summary>Fires at the player.</summary>
/// <param name="projectile">For example <c>ModContent.ProjectileType&lt;HexBolt&gt;</c>.</param>
/// <param name="damage">The game doubles this for hostile projectiles.</param>
/// <param name="shots">Fired one after another, <paramref name="interval"/> updates apart.</param>
/// <param name="fall">How much the projectile falls per update. The aim is raised to make up for it.</param>
public sealed class Shoot(Func<int> projectile, float speed, int damage, int shots = 1, int interval = 12, float fall = 0, int dust = DustID.Shadowflame) : IAttack
{
	public void Windup(NPC npc, Player player, int age)
	{
		npc.direction = npc.spriteDirection = player.Center.X >= npc.Center.X ? 1 : -1;
		if (Main.dedServ)
			return;
		// A ring that closes around the monster.
		float radius = Math.Max(6, 44 - age);
		for (int i = 0; i < 2; i++)
		{
			Vector2 side = Main.rand.NextVector2Unit();
			Dust spark = Dust.NewDustPerfect(npc.Center + side * radius, dust, -side * 1.5f, Scale: 1.1f);
			spark.noGravity = true;
		}
	}

	public void Strike(NPC npc, Player player, int age)
	{
		if (age % interval != 0 || age / interval >= shots)
			return;
		SoundEngine.PlaySound(fall > 0 ? SoundID.Item5 : SoundID.Item8, npc.Center);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return;

		Vector2 aim = player.Center - npc.Center;
		float flight = aim.Length() / speed;
		aim.Y -= fall * flight * flight / 2;
		Projectile.NewProjectile(npc.GetSource_FromAI(), npc.Center, aim.SafeNormalize(Vector2.UnitX) * speed, projectile(), damage, 2);
	}
}

/// <summary>Dives through the place where the player was at the start.</summary>
public sealed class Dive(float speed, int duration = 38) : IAttack
{
	public float Range => speed * duration;

	public void Windup(NPC npc, Player player, int age)
	{
		npc.direction = npc.spriteDirection = player.Center.X >= npc.Center.X ? 1 : -1;
		if (!Main.dedServ && age % 3 == 0)
			Dust.NewDustPerfect(npc.Center + new Vector2(-npc.direction * 14, 8), DustID.Smoke, new Vector2(-npc.direction * 2, 0.5f)).noGravity = true;
	}

	public void Strike(NPC npc, Player player, int age)
	{
		if (age == 0)
		{
			SoundEngine.PlaySound(SoundID.Item32, npc.Center);
			// The message with this order already holds the server's direction.
			if (Main.netMode != NetmodeID.MultiplayerClient)
				npc.velocity = (player.Center - npc.Center).SafeNormalize(Vector2.UnitY) * speed;
		}
		else if (age > duration)
			npc.velocity *= 0.92f;
		if (Math.Abs(npc.velocity.X) > 0.5f)
			npc.direction = npc.spriteDirection = npc.velocity.X >= 0 ? 1 : -1;
	}
}
