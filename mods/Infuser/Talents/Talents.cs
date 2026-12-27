using System.Collections.Generic;
using ClassKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Talents;

public class ThickBlood : SeatTalent
{
	public override void Update(Player player, float strength) => player.statLifeMax2 += (int)(20 * strength);
}

public class HardSkin : SeatTalent
{
	public override IReadOnlyList<Talent> Requires => new[] { Get<ThickBlood>() };
	public override int Grade => 2;
	public override void Update(Player player, float strength) => player.statDefense += (int)(6 * strength);
}

/// <summary>Releasing a bar heals.</summary>
public class SecondWind : SeatTalent
{
	public const int Life = 40;

	public override IReadOnlyList<Talent> Requires => new[] { Get<ThickBlood>() };
	public override int Grade => 2;
}

/// <summary>Fills all bars when the player is nearly dead, but not again and again.</summary>
public class LastStand : SeatTalent
{
	public const int Rest = 90 * 60;

	public override IReadOnlyList<Talent> Requires => new[] { Get<SecondWind>() };
	public override int Grade => 3;
	public override int Cost => 2;

	public override void Update(Player player, float strength)
	{
		if (player.whoAmI != Main.myPlayer || player.statLife > player.statLifeMax2 / 4 || !player.GetModPlayer<LastStandPlayer>().TryUse())
			return;
		foreach (Meter meter in player.Build().Meters)
			player.Build().Gauge(meter).Add(1);
	}
}

public class LastStandPlayer : ModPlayer
{
	private int rest;

	public bool TryUse()
	{
		if (rest > 0)
			return false;
		rest = LastStand.Rest;
		return true;
	}

	public override void PreUpdate()
	{
		if (rest > 0)
			rest--;
	}
}

public class QuickNerves : SeatTalent
{
	public override void Update(Player player, float strength)
	{
		player.moveSpeed += 0.08f * strength;
		player.GetAttackSpeed(DamageClass.Generic) += 0.06f * strength;
	}
}

/// <summary>Bars work longer.</summary>
public class SlowBurn : SeatTalent
{
	public const float Factor = 1.5f;

	public override IReadOnlyList<Talent> Requires => new[] { Get<QuickNerves>() };
	public override int Grade => 2;
}

/// <summary>Bars work more strongly.</summary>
public class Overdose : SeatTalent
{
	public const float Factor = 1.5f;

	public override IReadOnlyList<Talent> Requires => new[] { Get<SlowBurn>() };
	public override int Grade => 3;
	public override int Cost => 2;
}

public class SteadyHands : SeatTalent
{
	public override void Update(Player player, float strength) => player.GetCritChance(DamageClass.Generic) += 6 * strength;
}
