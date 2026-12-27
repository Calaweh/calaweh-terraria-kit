using ClassKit.Core;
using ClassKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace ClassProbe;

public class ClassProbe : Mod;

// Only for the tests: another mod adds everything here without a change in ClassKit.

public class Gadget : DamageClass;

public class Mage : CharacterClass
{
	public override string[] Tags => new[] { "magic" };
	public override void Update(Player player, float strength) => player.GetDamage(DamageClass.Magic) += 0.2f * strength;
}

public class Summoner : CharacterClass
{
	public override string[] Tags => new[] { "summon" };
}

/// <summary>A class that the game does not have, with a kind of damage of its own.</summary>
public class Tinkerer : CharacterClass
{
	public override string[] Tags => new[] { "machine" };
	public override void Update(Player player, float strength) => player.GetDamage<Gadget>() += 0.2f * strength;
}

public class Tough : Talent
{
	public override int Cost => 2;
	public override void Update(Player player, float strength) => player.statDefense += 10;
}

public class Quick : Talent
{
	public override int Cost => 4;
}

public class Secret : Talent
{
	public override bool StartsUnlocked => false;
}

public class Fury : Meter
{
	public override int Duration(Player player) => 120;
	public override void Charge(Player player, Gauge gauge) => gauge.Add(-0.01f);
	public override void OnHit(Player player, NPC target, Projectile projectile, NPC.HitInfo hit, int damage, float strength) => player.Build().Gauge(this).Add(0.5f);
	public override void Update(Player player, float strength) => player.GetDamage(DamageClass.Generic) += 1;
	public override void ModifyHit(Player player, NPC target, Projectile projectile, ref NPC.HitModifiers modifiers, float strength) => modifiers.FinalDamage *= 3;
	public override void OnRelease(Player player) => Recorder.Releases++;
}

/// <summary>Always works. A class of any mod can take part through its tags.</summary>
public class ManaFlow : Bond
{
	public override bool Connects(CharacterClass giver, CharacterClass receiver) => giver.Is("summon") && receiver.Is("magic");
	public override void Update(Player player, float strength) => player.statManaMax2 += (int)(100 * strength);
}

/// <summary>The other direction: works for a while after the mage used mana.</summary>
public class Spark : Bond
{
	public override int Duration => 180;
	public override bool Connects(CharacterClass giver, CharacterClass receiver) => giver.Is("magic") && receiver.Is("summon");
	public override void Update(Player player, float strength) => player.maxMinions += 2;
}

/// <summary>One bond for both directions.</summary>
public class Workshop : Bond
{
	public override bool Connects(CharacterClass giver, CharacterClass receiver) => giver.Is("machine") != receiver.Is("machine");
	public override void Update(Player player, float strength) => player.statDefense += (int)(8 * strength);
}

/// <summary>Uses a hook that ClassKit does not pass on.</summary>
public class OwnHook : ModPlayer
{
	public override void OnConsumeMana(Item item, int manaConsumed)
	{
		if (Player.whoAmI == Main.myPlayer && Player.Build().Has<Mage>())
			Player.Build().Trigger(ModContent.GetInstance<Spark>());
	}
}
