using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BiomeKit.Hazards;

/// <summary>
/// Something that the surroundings do to who is in them, such as cold. One class for one kind; biomes say with an <see cref="Exposure"/> how much of it they have.
/// It builds up slowly from 0 to 1 and goes away slowly outside. A hazard that hurts always warns first, and there are at least three seconds between the two.
/// </summary>
public abstract class Hazard : BiomeContent
{
	/// <summary>Least seconds from the warning to the first loss of life.</summary>
	public const float Notice = 3;

	/// <summary>Seconds until it is complete at full strength.</summary>
	public virtual float RisesIn => 20;

	/// <summary>Seconds from complete to nothing outside.</summary>
	public virtual float FallsIn => 8;

	/// <summary>From this level on the player is warned.</summary>
	public virtual float WarnAt => 0.5f;

	/// <summary>From this level on it takes life.</summary>
	public virtual float HurtAt => 0.9f;

	/// <summary>Life per second when it is complete. 0 for one that does no harm.</summary>
	public virtual float LifeLoss => 0;

	public virtual Color Color => Color.Orange;

	/// <summary>What protects from it. Other mods may add more.</summary>
	public List<Ward> Wards { get; } = new();

	public LocalizedText Warning { get; private set; }

	/// <summary>{0} is the name of the player.</summary>
	public LocalizedText Death { get; private set; }

	/// <summary>In every update while there is some of it, on the computer of that player.</summary>
	public virtual void OnPlayer(Player player, float level) { }

	/// <summary>The same for monsters and residents. Only where the world is calculated.</summary>
	public virtual void OnNPC(NPC npc, float level) { }

	public override void SetStaticDefaults()
	{
		if (WarnAt <= 0 || RisesIn <= 0 || FallsIn <= 0)
			throw new ArgumentException($"{GetType().Name}: {nameof(WarnAt)}, {nameof(RisesIn)} and {nameof(FallsIn)} must be more than 0.");
		if (LifeLoss > 0 && (HurtAt - WarnAt) * RisesIn < Notice)
			throw new ArgumentException($"{GetType().Name}: there are only {(HurtAt - WarnAt) * RisesIn:0.0} seconds between the warning and the first harm, but {Notice} are needed. Raise {nameof(RisesIn)} or lower {nameof(WarnAt)}.");
		Warning = this.GetLocalization(nameof(Warning), () => "");
		Death = this.GetLocalization(nameof(Death), () => "{0} did not survive this place.");
	}

	/// <summary>How much of it does not reach them, from 0 to 1. Two that hold back a half each leave a quarter.</summary>
	public float ResistanceOf(Entity who)
	{
		float rest = 1;
		foreach (Ward ward in Wards)
			rest *= 1 - Math.Clamp(ward.Of(who), 0, 1);
		return 1 - rest;
	}

	/// <summary>Life that it takes each second at this level.</summary>
	public float LossAt(float level) => level < HurtAt ? 0 : LifeLoss * level * BiomeRules.Now.HarmPercent / 100f;
}

/// <summary>Something that protects from a <see cref="Hazard"/>.</summary>
/// <param name="amount">From 0 to 1, asked for a player or a creature.</param>
public sealed class Ward(Func<Entity, float> amount)
{
	public float Of(Entity who) => amount(who);

	public static Ward Player(Func<Player, bool> has, float amount) => new(who => who is Player player && has(player) ? amount : 0);

	/// <summary>A potion, a campfire and the like.</summary>
	public static Ward Buff(int type, float amount) => new(who => (who is Player player ? player.HasBuff(type) : who is NPC npc && npc.HasBuff(type)) ? amount : 0);

	/// <summary>Worn as armor or accessory, not only for looks.</summary>
	public static Ward Worn(int item, float amount) => Player(player =>
	{
		for (int i = 0; i < 10; i++)
		{
			if (player.armor[i].type == item && player.IsItemSlotUnlockedAndUsable(i))
				return true;
		}
		return false;
	}, amount);
}

[Flags]
public enum Affected { Players = 1, Residents = 2, Monsters = 4, Everybody = 7 }

/// <summary>That a biome has a hazard.</summary>
/// <param name="Amount">The level it reaches where the biome is strongest. Below <see cref="Hazard.HurtAt"/> it never hurts; above 1 it is complete before the biome is at its strongest.</param>
public sealed record Exposure(Hazard Hazard, float Amount = 1)
{
	/// <summary>Monsters that live in the biome are never affected.</summary>
	public Affected To { get; init; } = Affected.Players;

	/// <summary>Only there and then, for example only in the rain. Gets the tile where somebody is.</summary>
	public Func<Point, bool> When { get; init; }
}
