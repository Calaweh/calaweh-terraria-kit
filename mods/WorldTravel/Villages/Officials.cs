using System;
using System.Collections.Generic;
using PlaceKit.Law;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>The officials of our villages. A village has one, a town one of each.</summary>
public abstract class Official : Job
{
	public override bool IsOfficial => true;
	public override bool ServesAt(Place place) => place.Is("village");
	public override float Begins => 7;
	public override float Ends => 20;
	public override bool Swings => false;
	public override bool Fights => true;
	public override IEnumerable<Punishment> Punishments => new Punishment[] { ModContent.GetInstance<Fine>(), ModContent.GetInstance<Restraint>() };
}

public class Constable : Official
{
	public override string Spot => "gate";
	public override int Seniority => 10;
	public override int Experience => 500;
	public override int[] Weapons => new int[] { ItemID.PlatinumBroadsword };
	public override int Tool => ItemID.PlatinumBroadsword;
	public override int[] Gear => new int[] { ItemID.PlatinumHelmet, ItemID.PlatinumChainmail, ItemID.PlatinumGreaves };
}

public class Magistrate : Official
{
	public override string Spot => "hall";
	public override int Seniority => 20;
	public override int Experience => 800;
	public override int[] Weapons => new int[] { ItemID.EnchantedSword };
	public override int Tool => ItemID.Book;
	public override int[] Gear => new int[] { ItemID.ShadowHelmet, ItemID.ShadowScalemail, ItemID.ShadowGreaves };
}

public class Captain : Official
{
	public override string Spot => "square";
	public override int Seniority => 30;
	public override int Experience => 1200;
	public override int[] Weapons => new int[] { ItemID.NightsEdge };
	public override int Tool => ItemID.NightsEdge;
	public override int[] Gear => new int[] { ItemID.MoltenHelmet, ItemID.MoltenBreastplate, ItemID.MoltenGreaves };
}

/// <summary>Takes a part of the money that the player carries.</summary>
public class Fine : Punishment
{
	private const int Least = 50_00, Most = 10_00_00; // Copper.
	private const float Part = 0.2f;

	private static int Of(Player player) => (int)Math.Clamp(Mischief.PurseOf(player) * Part, Least, Most);

	public override float Weight(Place place, Player player, Persona official) => Mischief.PurseOf(player) >= Least ? 2 : 0;

	public override Progress Work(Duty duty, Worker worker, Player player)
	{
		if (duty.Worked != 1)
			return duty.Worked > 180 ? Progress.Impossible : Progress.GoesOn;
		string name = worker.Persona.Name;
		Takings.From(duty.Place, player, Of(player), taken =>
		{
			if (taken > 0)
				Tell(player, "Mods.WorldTravel.Law.Fined", name, Main.ValueToCoins(taken));
			duty.Place.Get<Economy>().Receive(taken);
			duty.Finish(taken > 0);
		});
		return Progress.GoesOn;
	}
}

/// <summary>For whoever has no money: they cannot use anything for a while.</summary>
public class Restraint : Punishment
{
	private const int Lasts = 60 * 12;

	public override int People => 2;

	public override Progress Work(Duty duty, Worker worker, Player player)
	{
		Hinder(player, BuffID.Cursed, Lasts);
		Hinder(player, BuffID.Slow, Lasts);
		Tell(player, "Mods.WorldTravel.Law.Restrained", worker.Persona.Name);
		return Progress.Done;
	}
}
