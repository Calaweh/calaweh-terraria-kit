using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Powers;

/// <summary>Applies the powers. Each player's own computer decides about their damage, movement and digging, so the server needs no part of this.</summary>
public class PowerPlayer : ModPlayer
{
	private const float RunSpeed = 14f, RunAcceleration = 0.6f, RiseSpeed = 12f, RiseAcceleration = 1.1f;
	private const float DigTime = 0.2f; // Share of the normal time for each swing.
	private const int DigReach = 6, FullDamage = 100, SyncInterval = 10;

	private bool IsLocal => Player.whoAmI == Main.myPlayer && !Main.dedServ;

	public override void Load() => On_Player.GetPickaxeDamage += BreakAtOnce;

	private static int BreakAtOnce(On_Player.orig_GetPickaxeDamage original, Player self, int x, int y, int pickPower, int hitBufferIndex, Tile tileTarget)
	{
		int damage = original(self, x, y, pickPower, hitBufferIndex, tileTarget);
		// 0 means that this pickaxe is too weak for the block. That rule stays.
		return ActivePowers.Dig && damage > 0 && self.whoAmI == Main.myPlayer ? Math.Max(damage, FullDamage) : damage;
	}

	public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) => ActivePowers.God && IsLocal;

	public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
	{
		if (!ActivePowers.God || !IsLocal)
			return true;
		Player.statLife = Player.statLifeMax2;
		return false;
	}

	public override void PostUpdateMiscEffects()
	{
		if (!IsLocal)
			return;
		if (ActivePowers.Fast || ActivePowers.Fly)
		{
			Player.noFallDmg = true;
			Player.ignoreWater = true;
		}
		if (ActivePowers.Dig)
		{
			Player.pickSpeed *= DigTime;
			Player.tileRangeX += DigReach;
			Player.tileRangeY += DigReach;
		}
	}

	public override void PostUpdateRunSpeeds()
	{
		if (!ActivePowers.Fast || !IsLocal || Player.mount.Active)
			return;
		Player.maxRunSpeed = Math.Max(Player.maxRunSpeed, RunSpeed);
		Player.accRunSpeed = Math.Max(Player.accRunSpeed, RunSpeed);
		Player.runAcceleration = Math.Max(Player.runAcceleration, RunAcceleration);
		Player.runSlowdown = Math.Max(Player.runSlowdown, RunAcceleration); // Stops as quickly as it starts.
	}

	public override void PreUpdateMovement()
	{
		if (!ActivePowers.Fly || !IsLocal || Player.mount.Active || !Player.controlJump)
			return;
		float up = -Player.gravDir;
		if (Player.velocity.Y * up < RiseSpeed)
			Player.velocity.Y += up * RiseAcceleration;
		Player.fallStart = (int)(Player.position.Y / 16);
	}

	public override void PostUpdate()
	{
		if (!IsLocal || Player.dead)
			return;
		if (ActivePowers.God)
		{
			// Drowning, lava and poison take life without a hit.
			Player.statLife = Player.statLifeMax2;
			Player.statMana = Player.statManaMax2;
			Player.breath = Player.breathMax;
		}

		// Other computers do not know about the higher speed, so they get the real position more often.
		bool unusual = ActivePowers.Fast && Math.Abs(Player.velocity.X) > 6 || ActivePowers.Fly && Player.controlJump;
		if (unusual && Main.netMode == NetmodeID.MultiplayerClient && Main.GameUpdateCount % SyncInterval == 0)
			NetMessage.SendData(MessageID.PlayerControls, number: Player.whoAmI);
	}
}
