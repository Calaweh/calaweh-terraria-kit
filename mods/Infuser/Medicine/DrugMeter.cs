using System;
using ClassKit.Core;
using ClassKit.Game;
using Infuser.Talents;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Infuser.Medicine;

/// <summary>A bar that a drug gives. The talents of the chair work with every one of them.</summary>
public abstract class DrugMeter : Meter
{
	public abstract Drug Drug { get; }

	/// <summary>Updates, without talents.</summary>
	protected abstract int BaseDuration { get; }

	public sealed override bool StartsUnlocked => false;

	public sealed override int Duration(Player player) => (int)(BaseDuration * (player.Build().Has<SlowBurn>() ? SlowBurn.Factor : 1));

	/// <summary>How strongly it works, with talents.</summary>
	protected static float Power(Player player) => player.Build().Has<Overdose>() ? Overdose.Factor : 1;

	public override void OnRelease(Player player)
	{
		if (player.whoAmI == Main.myPlayer && player.Build().Has<SecondWind>())
			player.Heal(SecondWind.Life);
		if (Main.dedServ)
			return;
		SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.3f, Volume = 0.7f }, player.Center);
		for (int i = 0; i < 24; i++)
		{
			Vector2 side = (MathHelper.TwoPi * i / 24).ToRotationVector2();
			Dust.NewDustPerfect(player.Center + side * 12, DustID.TintableDustLighted, side * 4, 0, Drug.Colors[3], 1.2f).noGravity = true;
		}
	}
}

/// <summary>The first drug. Everybody gets it from the first chair.</summary>
public class Adrenaline : Drug
{
	private static readonly Color[] colors = { new(107, 47, 16), new(184, 97, 26), new(242, 154, 43), new(255, 208, 92), new(255, 246, 191) };

	public override Color[] Colors => colors;
	public override Meter Meter => ModContent.GetInstance<AdrenalineMeter>();
	public override bool GivenAtFirst => true;
}

/// <summary>Fills in a fight, by hitting and by being hit, and empties when it is quiet.</summary>
public class AdrenalineMeter : DrugMeter
{
	private const float PerHit = 0.02f, PerWound = 0.08f, Fading = 0.002f;

	public override Drug Drug => ModContent.GetInstance<Adrenaline>();
	protected override int BaseDuration => 6 * 60;

	public override void Charge(Player player, Gauge gauge)
	{
		if (!gauge.Full && player.GetModPlayer<Pulse>().IsCalm)
			gauge.Add(-Fading);
	}

	public override void OnHit(Player player, NPC target, Projectile projectile, NPC.HitInfo hit, int damage, float strength)
	{
		if (player.GetModPlayer<Pulse>().Counts(target))
			player.Build().Gauge(this).Add(PerHit);
	}

	public override void OnHurt(Player player, Player.HurtInfo hurt, float strength)
		=> player.Build().Gauge(this).Add(PerWound + Math.Min(0.3f, (float)hurt.Damage / player.statLifeMax2));

	public override void Update(Player player, float strength)
	{
		player.GetDamage(DamageClass.Generic) += 0.25f * strength * Power(player);
		player.moveSpeed += 0.2f * strength * Power(player);
		player.endurance += 0.1f * strength;
	}
}

/// <summary>How long ago the last fight was. Only on the computer of the player.</summary>
public class Pulse : ModPlayer
{
	private const int CalmAfter = 8 * 60;
	private const int BetweenHits = 8; // Fast weapons and pets do not fill a bar much faster than slow ones.

	private int sinceFight, sinceHit;

	public bool IsCalm => sinceFight > CalmAfter;

	public override void Initialize() => (sinceFight, sinceHit) = (CalmAfter + 1, BetweenHits);

	/// <summary>True for a real enemy, but not for each of many quick hits.</summary>
	public bool Counts(NPC target)
	{
		if (target.immortal || target.friendly || target.SpawnedFromStatue || target.lifeMax <= 5)
			return false;
		sinceFight = 0;
		if (sinceHit < BetweenHits)
			return false;
		sinceHit = 0;
		return true;
	}

	public override void OnHurt(Player.HurtInfo info) => sinceFight = 0;

	public override void PreUpdate()
	{
		sinceFight = Math.Min(sinceFight + 1, CalmAfter + 1);
		sinceHit = Math.Min(sinceHit + 1, BetweenHits);
	}
}
