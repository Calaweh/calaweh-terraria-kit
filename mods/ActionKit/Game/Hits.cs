using System;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>Who is hit by a move. Everybody only once in each performance. Call it in every update of the strike, on all computers.</summary>
public static class Hits
{
	/// <summary>A monster hits players. As usual in this game, each player decides about themselves.</summary>
	/// <param name="damage">For normal difficulty; the game makes it more for harder ones.</param>
	public static void OnPlayers(Run<NPC> run, Rectangle area, int damage, Action<Player> then = null)
	{
		if (Main.netMode == NetmodeID.Server)
			return;
		Player player = Main.LocalPlayer;
		if (!player.active || player.dead || player.immune || !player.Hitbox.Intersects(area) || !run.FirstTouch(player.whoAmI))
			return;
		NPC npc = run.Body;
		player.Hurt(PlayerDeathReason.ByNPC(npc.whoAmI), npc.GetAttackDamage_ScaledByStrength(damage), player.Center.X > npc.Center.X ? 1 : -1);
		then?.Invoke(player);
	}

	/// <summary>A player hits monsters, on the computer of that player.</summary>
	public static void OnMonsters(Run<Player> run, Rectangle area, int damage, float knockback = 4, DamageClass kind = null, Action<NPC> then = null)
	{
		Player player = run.Body;
		if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
			return;
		kind ??= DamageClass.Melee;
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.friendly || npc.dontTakeDamage || !npc.Hitbox.Intersects(area) || !run.FirstTouch(npc.whoAmI))
				continue;
			bool isCritical = Main.rand.Next(100) < player.GetTotalCritChance(kind);
			player.ApplyDamageToNPC(npc, (int)player.GetTotalDamage(kind).ApplyTo(damage), knockback, npc.Center.X > player.Center.X ? 1 : -1, isCritical, kind, true);
			then?.Invoke(npc);
		}
	}

	/// <summary>A box in front of somebody.</summary>
	public static Rectangle InFront(Entity body, int width, int height) => new((int)body.Center.X - (body.direction < 0 ? width : 0), (int)body.Center.Y - height / 2, width, height);

	public static Rectangle Around(Vector2 middle, int width, int height) => new((int)middle.X - width / 2, (int)middle.Y - height / 2, width, height);
}
