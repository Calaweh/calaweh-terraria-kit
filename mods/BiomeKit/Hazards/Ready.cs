using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace BiomeKit.Hazards;

// Hazards that most mods need. None of them is anywhere until a biome says so. For other numbers or other effects, inherit from one of them.

/// <summary>The air runs out, with the bubbles of the game.</summary>
public class ThinAir : Hazard
{
	public override float LifeLoss => 10;
	public override Color Color => Color.SkyBlue;

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Player(player => player.gills, 1));
		Wards.Add(Ward.Player(player => player.accDivingHelm, 0.5f));
	}

	public override void OnPlayer(Player player, float level) => player.breath = System.Math.Min(player.breath, (int)(player.breathMax * (1 - level)));
}

/// <summary>It gets darker.</summary>
public class Gloom : Hazard
{
	/// <summary>So much of the light is gone when it is complete.</summary>
	public const float Most = 0.35f;

	public override float RisesIn => 6;
	public override float FallsIn => 4;
	public override Color Color => Color.MediumPurple;

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Buff(BuffID.Shine, 0.5f));
		Wards.Add(Ward.Buff(BuffID.NightOwl, 0.5f));
	}
}

/// <summary>Slow legs, and harm when it is complete.</summary>
public class Cold : Hazard
{
	public override float RisesIn => 40;
	public override float FallsIn => 12;
	public override float LifeLoss => 4;
	public override Color Color => Color.LightCyan;

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Buff(BuffID.Warmth, 0.7f));
		Wards.Add(Ward.Buff(BuffID.Campfire, 0.7f));
		Wards.Add(Ward.Player(player => player.buffImmune[BuffID.Chilled], 0.5f)); // Hand warmer.
	}

	public override void OnPlayer(Player player, float level) => player.moveSpeed *= 1 - 0.25f * level;
}

/// <summary>Weak arms, and harm when it is complete.</summary>
public class Heat : Hazard
{
	public override float RisesIn => 40;
	public override float FallsIn => 12;
	public override float LifeLoss => 4;
	public override Color Color => Color.OrangeRed;

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Player(player => player.wet && !player.lavaWet, 1));
		Wards.Add(Ward.Player(player => player.lavaImmune, 0.8f)); // Obsidian skin.
		Wards.Add(Ward.Player(player => player.fireWalk, 0.4f)); // Obsidian skull.
	}

	public override void OnPlayer(Player player, float level) => player.GetAttackSpeed(Terraria.ModLoader.DamageClass.Generic) -= 0.15f * level;
}

/// <summary>Higher jumps and slower falls.</summary>
public class LightGravity : Hazard
{
	public override float RisesIn => 1.5f;
	public override float FallsIn => 1.5f;
	public override Color Color => Color.Plum;

	public override void OnPlayer(Player player, float level) => player.gravity *= 1 - 0.6f * level;
}

/// <summary>Harmless until there is too much of it.</summary>
public class Toxin : Hazard
{
	public override float RisesIn => 15;
	public override float FallsIn => 20;
	public override float LifeLoss => 8;
	public override Color Color => Color.YellowGreen;

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Player(player => player.buffImmune[BuffID.Poisoned], 0.8f)); // Bezoar.
	}
}
