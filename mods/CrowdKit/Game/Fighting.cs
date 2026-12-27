using System;
using System.Collections.Generic;
using CrowdKit.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace CrowdKit.Game;

/// <summary>Weapons and shots of players hit the crowd, and the crowd hurts players. Each on the computer of that player, as in the game itself.</summary>
internal static class Fighting
{
	private const int MostNumbers = 12, Safe = 10; // Damage numbers in one update; updates between two hits of shots.

	private static readonly List<int> found = new();
	private static uint lastNumber;
	private static int numbers;

	/// <summary>All of the crowd whose body touches this rectangle.</summary>
	private static List<int> Touched(Rectangle area)
	{
		const int wide = 30, high = 60; // The largest that walk in crowds are not wider.
		Crowds.Herd.Find(area.Left - wide, area.Top, area.Right + wide, area.Bottom + high, found);
		found.RemoveAll(i => !BodyOf(i).Intersects(area));
		return found;
	}

	public static Rectangle BodyOf(int walker)
	{
		Herd herd = Crowds.Herd;
		Kind kind = Kind.Of(herd.BandOf(walker).Kind);
		return new Rectangle((int)herd.X[walker] - kind.Width / 2, (int)herd.Y[walker] - kind.Height, kind.Width, kind.Height);
	}

	/// <returns>How many were hit.</returns>
	public static int Strike(Player player, Rectangle area, int damage, float knockBack, int critical, int safe, int most)
	{
		Herd herd = Crowds.Herd;
		if (herd == null || herd.Alive == 0)
			return 0;
		int hits = 0;
		foreach (int walker in Touched(area))
		{
			Kind kind = Kind.Of(herd.BandOf(walker).Kind);
			if (hits >= most)
				break;
			if (kind.Damage == 0 || herd.SafeUntil[walker] > herd.Now)
				continue; // Friendly ones cannot be hit.
			herd.SafeUntil[walker] = herd.Now + (uint)safe;
			bool isCritical = Main.rand.Next(100) < critical;
			int taken = Math.Max(1, Main.DamageVar(damage, player.luck) - kind.Defense / 2) * (isCritical ? 2 : 1);
			ShowNumber(BodyOf(walker), taken, isCritical);
			Crowds.Strike(walker, taken, Math.Sign(herd.X[walker] - player.Center.X) * knockBack * kind.KnockBack, player);
			hits++;
		}
		return hits;
	}

	public static int Strike(Projectile projectile) => Strike(Main.player[projectile.owner], projectile.Hitbox, projectile.damage, projectile.knockBack, projectile.CritChance, Safe, projectile.penetrate < 0 ? int.MaxValue : projectile.penetrate);

	private static void ShowNumber(Rectangle body, int damage, bool isCritical)
	{
		if (lastNumber != Main.GameUpdateCount)
			(lastNumber, numbers) = (Main.GameUpdateCount, 0);
		if (numbers++ < MostNumbers && !Main.dedServ)
			CombatText.NewText(body, isCritical ? CombatText.DamagedHostileCrit : CombatText.DamagedHostile, damage, isCritical);
	}

	public static void TouchPlayer(Player player)
	{
		if (player.dead || player.immune || player.creativeGodMode)
			return;
		foreach (int walker in Touched(player.Hitbox))
		{
			Kind kind = Kind.Of(Crowds.Herd.BandOf(walker).Kind);
			if (kind.Damage == 0)
				continue;
			player.Hurt(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromKey("Mods.CrowdKit.Killed", player.name)), Main.DamageVar(kind.Damage), Math.Sign(player.Center.X - Crowds.Herd.X[walker]));
			return;
		}
	}
}

internal sealed class CrowdWeapons : GlobalItem
{
	public override void MeleeEffects(Item item, Player player, Rectangle hitbox)
	{
		if (player.whoAmI == Main.myPlayer && item.damage > 0 && !item.noMelee && Crowds.Count > 0)
			Fighting.Strike(player, hitbox, player.GetWeaponDamage(item), player.GetWeaponKnockback(item), player.GetWeaponCrit(item), Math.Max(2, player.itemAnimation), int.MaxValue);
	}
}

internal sealed class CrowdShots : GlobalProjectile
{
	public override void PostAI(Projectile projectile)
	{
		if (Crowds.Count == 0 || projectile.owner != Main.myPlayer || !projectile.friendly || projectile.damage <= 0 || projectile.penetrate == 0 || ProjectileLoader.CanDamage(projectile) == false)
			return;
		int hits = Fighting.Strike(projectile);
		if (hits == 0 || projectile.penetrate < 0)
			return;
		projectile.penetrate -= hits;
		if (projectile.penetrate <= 0)
			projectile.Kill();
	}
}
