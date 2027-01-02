using System;
using BiomeKit.Biomes;
using Terraria;
using Terraria.DataStructures;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BiomeKit.Hazards;

/// <summary>What the surroundings do to the player of this computer.</summary>
public sealed class HazardPlayer : ModPlayer
{
	private const int Pace = 10; // Updates between two looks at the surroundings.
	private const int OverTime = 8; // The game's number for who loses life slowly without a better reason.

	/// <summary>Only known on the computer of that player.</summary>
	public Levels Levels { get; } = new();

	private bool IsMine => Player.whoAmI == Main.myPlayer;

	public override void PostUpdateMiscEffects() // Everything that could protect is known by now.
	{
		if (!IsMine)
			return;
		if (Main.GameUpdateCount % Pace == 0)
			Levels.Aim(Player.Biomes(), Player, Affected.Players);
		Levels.Pass(1 / 60f, Warn);
		if (!Levels.Any)
			return;
		foreach (BiomeContent one in BiomeContent.All<Hazard>())
		{
			var hazard = (Hazard)one;
			if (Levels[hazard] > 0)
				hazard.OnPlayer(Player, Levels[hazard]);
		}
	}

	private void Warn(Hazard hazard)
	{
		if (!Main.dedServ && hazard.Warning.Value != "")
			CombatText.NewText(Player.Hitbox, hazard.Color, hazard.Warning.Value, true);
	}

	public override void UpdateBadLifeRegen()
	{
		if (!IsMine || !Levels.Any || Levels.Loss(out _) is not (> 0 and float loss))
			return;
		Player.lifeRegen = Math.Min(Player.lifeRegen, 0) - Math.Max(1, (int)MathF.Round(loss * 2)); // The game counts in halves.
		Player.lifeRegenTime = 0;
	}

	public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
	{
		if (IsMine && damageSource.SourceOtherIndex == OverTime && Levels.Loss(out Hazard worst) > 0)
			damageSource = PlayerDeathReason.ByCustomReason(NetworkText.FromKey(worst.Death.Key, Player.name));
		return true;
	}

	public override void UpdateDead() => Levels.Clear();
	public override void OnEnterWorld() => Levels.Clear();
}

/// <summary>Darkness is not about the player but about the picture.</summary>
internal sealed class HazardView : ModSystem
{
	public override void ModifyLightingBrightness(ref float scale)
	{
		if (!Main.gameMenu)
			scale *= 1 - Gloom.Most * Main.LocalPlayer.Hazards()[ModContent.GetInstance<Gloom>()];
	}
}

public static class HazardsOfPlayers
{
	private static readonly Levels nothing = new();

	/// <summary>Only known on the computer of that player.</summary>
	public static Levels Hazards(this Player player) => player.TryGetModPlayer(out HazardPlayer hazards) ? hazards.Levels : nothing;
}
