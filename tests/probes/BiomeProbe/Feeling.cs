using System;
using System.Collections.Generic;
using System.Linq;
using BiomeKit;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeProbe;

/// <summary>A hazard that the kit does not know.</summary>
public class Itch : Hazard
{
	public static int Felt, FeltByMonsters;
	public override float RisesIn => 10;
	public override float FallsIn => 5;
	public override float LifeLoss => 20;
	public override void OnPlayer(Player player, float level) => Felt++;
	public override void OnNPC(NPC npc, float level) => FeltByMonsters++;
	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Wards.Add(Ward.Buff(BuffID.Ironskin, 0.5f));
		Wards.Add(Ward.Buff(BuffID.Regeneration, 0.5f));
		Wards.Add(Ward.Worn(ItemID.Shackle, 1));
	}
}

/// <summary>Would hurt without a warning, so it must be refused.</summary>
[Autoload(false)]
public class Ambush : Hazard
{
	public override float RisesIn => 2;
	public override float LifeLoss => 50;
}

public class Thicket : Biome
{
	protected override Trait MakeTrait() => Trait.Tiles(100, 900, TileID.Asphalt);
	protected override IEnumerable<Exposure> MakeExposures() => new[] { new Exposure(ModContent.GetInstance<Itch>()) { To = Affected.Everybody }, new Exposure(ModContent.GetInstance<Cold>()) { When = _ => Main.raining } };
	public override bool IsHome(NPC npc) => npc.type == NPCID.BlueSlime;
}

public static class Feeling
{
	private static readonly Itch itch = ModContent.GetInstance<Itch>();

	/// <summary>Seconds for one player. The lists of the game are filled by hand, because nobody plays here.</summary>
	private static void Live(Player who, double seconds)
	{
		for (int i = 0; i < seconds * 60; i++)
		{
			if (i % 10 == 0)
				who.Hazards().Aim(who.Biomes(), who, Affected.Players);
			who.Hazards().Pass(1 / 60f);
		}
	}

	public static IEnumerable<int> Run()
	{
		Rectangle sky = Probe.Clear(Main.maxTilesX / 2 + 300, 60, 200, 140);
		Point middle = sky.Center;
		Probe.Fill(new Rectangle(middle.X - 15, middle.Y + 3, 30, 30), TileID.Asphalt);
		Player who = Seeing.Visitor(middle);
		who.statLife = who.statLifeMax2 = 400;
		Seeing.Look(who);
		Ecology.Renew();

		// BI8: builds up, warns, then hurts, and goes away.
		Live(who, 4.5);
		Probe.Is("BI8", "after a while it is felt but not dangerous", who.Hazards()[itch] is > 0.4f and < 0.5f && who.Hazards().Loss(out _) == 0);
		int warnings = 0;
		float warnedAt = -1, hurtAt = -1;
		who.Hazards().Clear();
		who.Hazards().Aim(who.Biomes(), who, Affected.Players);
		for (int i = 0; i < 1200; i++)
		{
			who.Hazards().Pass(1 / 60f, _ => { warnings++; warnedAt = i / 60f; });
			if (hurtAt < 0 && who.Hazards().Loss(out _) > 0)
				hurtAt = i / 60f;
		}
		Probe.Check("BI8", "warnings", Math.Abs(warnings - 1));
		Probe.Check("BI8", "seconds missing between the warning and the first harm", Math.Max(0, Hazard.Notice - (hurtAt - warnedAt)));
		who.Hazards().Loss(out Hazard worst);
		Probe.Is("BI8", "when it is complete it takes what it says, and the reason is known", worst == itch && who.Hazards().Loss(out _) == 20);
		who.lifeRegen = 5;
		who.GetModPlayer<HazardPlayer>().UpdateBadLifeRegen();
		Probe.Check("BI8", "life per second by the rules of the game", Math.Abs(-who.lifeRegen / 2.0 - 20));
		PlayerDeathReason reason = PlayerDeathReason.ByOther(8);
		bool sound = true, dust = true;
		who.GetModPlayer<HazardPlayer>().PreKill(1, 0, false, ref sound, ref dust, ref reason);
		Probe.Is("BI8", "the reason of a death is the hazard", reason.SourceOtherIndex != 8 && reason.GetDeathText("Ann").ToString().Contains("Itch.Death") | reason.GetDeathText("Ann").ToString().Contains("did not survive"));

		// Protection.
		who.Hazards().Clear();
		who.AddBuff(BuffID.Ironskin, 600);
		Live(who, 20);
		Probe.Check("BI8", "half protected: difference from a half", Math.Abs(who.Hazards()[itch] - 0.5), 0.01);
		who.AddBuff(BuffID.Regeneration, 600);
		Live(who, 20);
		Probe.Check("BI8", "two protections: difference from a quarter", Math.Abs(who.Hazards()[itch] - 0.25), 0.01);
		who.armor[3].SetDefaults(ItemID.Shackle);
		Live(who, 20);
		Probe.Check("BI8", "something worn protects completely", who.Hazards()[itch]);
		who.armor[3].TurnToAir();
		Array.Clear(who.buffType);
		Array.Clear(who.buffTime);

		// Weaker at the edge, only when it rains, and gone outside.
		bool rain = Main.raining;
		Main.raining = false;
		Live(who, 60);
		bool dry = who.Hazards()[ModContent.GetInstance<Cold>()] == 0;
		Main.raining = true;
		Live(who, 60);
		Probe.Is("BI8", "one that only comes with the rain", dry && who.Hazards()[ModContent.GetInstance<Cold>()] == 1);
		Main.raining = rain;
		Probe.Clear(middle.X - 15, middle.Y + 3, 30, 20); // A third is left.
		Seeing.Look(who);
		Live(who, 60);
		Probe.Is("BI3", "where the biome is weak its hazards are weak", who.Hazards()[itch] is > 0.1f and < 0.5f);
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Seeing.Look(who);
		Live(who, 6);
		Probe.Check("BI8", "left of it some seconds after leaving", who.Hazards()[itch]);

		// The ready ones do what they say.
		foreach ((Hazard hazard, Func<Player, bool> works) in new (Hazard, Func<Player, bool>)[]
		{
			(ModContent.GetInstance<ThinAir>(), player => player.breath <= player.breathMax / 2),
			(ModContent.GetInstance<Cold>(), player => player.moveSpeed < 1),
			(ModContent.GetInstance<Heat>(), player => player.GetAttackSpeed(DamageClass.Generic) < 1),
			(ModContent.GetInstance<LightGravity>(), player => player.gravity < Player.defaultGravity),
		})
		{
			(who.breath, who.moveSpeed, who.gravity) = (who.breathMax, 1, Player.defaultGravity);
			hazard.OnPlayer(who, 0.5f);
			Probe.Is("BI8", $"{hazard.Name} has an effect", works(who));
		}
		string refused = null;
		try
		{
			new Ambush().SetStaticDefaults();
		}
		catch (ArgumentException error)
		{
			refused = error.Message;
		}
		Probe.Is("BI8", "a hazard that hurts without a warning is refused", refused?.Contains("seconds between") == true);

		// BI15: the biomes of the game stay as they are until the host wants it.
		Probe.Is("BI15", "no hazards in the biomes of the game by itself", !VanillaBiomes.Snow.HasHazards && !BiomeRules.Now.VanillaHazards);
		BiomeRules.Now.VanillaHazards = true;
		Probe.Is("BI15", "the host can switch them on", VanillaBiomes.Snow.HasHazards && VanillaBiomes.Desert.HasHazards && VanillaBiomes.Underworld.HasHazards);
		BiomeRules.Now.VanillaHazards = false;
		NPC model = new();
		model.SetDefaults(NPCID.IceSlime);
		bool atHome = VanillaBiomes.Snow.IsHome(model) && !VanillaBiomes.Desert.IsHome(model);
		model.SetDefaults(NPCID.Antlion);
		Probe.Is("BI9", "the bestiary says who is at home in a biome of the game", atHome && VanillaBiomes.Desert.IsHome(model) && !VanillaBiomes.Snow.IsHome(model));

		// BI9: a stranger suffers, who lives here does not.
		Probe.Fill(new Rectangle(middle.X - 30, middle.Y + 3, 60, 30), TileID.Asphalt);
		Ecology.Renew();
		NPC stranger = Main.npc[NPC.NewNPC(null, middle.X * 16, middle.Y * 16, NPCID.Zombie)], native = Main.npc[NPC.NewNPC(null, middle.X * 16 + 60, middle.Y * 16, NPCID.BlueSlime)], guide = Main.npc[NPC.NewNPC(null, middle.X * 16 - 60, middle.Y * 16, NPCID.Guide)];
		foreach (NPC one in new[] { stranger, native, guide })
			one.life = one.lifeMax = 5000;
		for (int i = 0; i < 56; i++) // They stay where they are.
		{
			foreach (NPC one in new[] { stranger, native, guide })
				one.Center = (middle.ToVector2() + new Vector2(one == native ? 4 : one == guide ? -4 : 0, 0)) * 16;
			yield return 12;
		}
		Probe.Check("BI9", "a monster from elsewhere loses life", stranger.life < 4990 ? 0 : 1);
		Probe.Check("BI9", "life that one from here has lost", 5000 - native.life);
		Probe.Check("BI9", "a resident is affected when the biome wants it", guide.life < 4990 ? 0 : 1);
		Probe.Is("BI9", "the class of the hazard is told about monsters", Itch.FeltByMonsters > 100);
		foreach (NPC one in new[] { stranger, native, guide })
			one.active = false;

		Seeing.Look(who);
		double time = Probe.Time(2000, () => { who.Hazards().Aim(who.Biomes(), who, Affected.Players); who.Hazards().Pass(1 / 60f); });
		Probe.Check("BI18", "hazards of one player in an update", time, 0.01, "ms");
		Probe.Clear(sky.X, sky.Y, sky.Width, sky.Height);
		Ecology.Renew();
	}
}
