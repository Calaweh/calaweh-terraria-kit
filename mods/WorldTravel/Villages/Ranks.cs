using System.Collections.Generic;
using System.Linq;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>A few houses. Everybody knows everybody.</summary>
public class SmallVillage : Rank
{
	public override int Height => 10;
	public override int MostPeople => 20;
	public override int MostOfficials => 1;
	public override bool Fits(Place place) => place.Is("village");
}

/// <summary>Has a market, a storehouse and more people than one can remember.</summary>
public class Town : Rank
{
	public override int Height => 20;
	public override int MostPeople => 50;
	public override int MostOfficials => 3;
	public override bool Fits(Place place) => place.Is("village");
	public override IReadOnlyDictionary<string, int> Needs { get; } = new Dictionary<string, int> { ["square"] = 1, ["store"] = 1, ["bed"] = 20 };
}

/// <summary>Gives every village of this mod its first rank, also in worlds that were made before there were any.</summary>
public class FirstRank : GlobalPlace
{
	public override void UpdateSecond(Place place)
	{
		if (!place.Is("village") || place.Get<Standing>().Rank != null || place.Get<Population>().All.Count == 0)
			return;
		place.Get<Standing>().Rank = place.Get<Population>().All.Count > ModContent.GetInstance<SmallVillage>().MostPeople ? ModContent.GetInstance<Town>() : ModContent.GetInstance<SmallVillage>();
	}
}
