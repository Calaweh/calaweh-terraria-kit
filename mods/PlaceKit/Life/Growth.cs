using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Orders;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>
/// A place with enough food and material builds one more house by itself, and then somebody moves in.
/// It needs a <see cref="Design"/> that fits, or a plan that a player has marked.
/// </summary>
public class Growth : PlaceData
{
	public override bool NeedsGround => true;

	/// <summary>For places without a <see cref="Rank"/>.</summary>
	public static int MostPeople => PlaceKitConfig.Rules.MostPeople;
	private const int Day = 1440, FoodPerPerson = 3, ArrivesAfter = 60;

	private int sinceHouse, sinceArrival;

	public override void UpdateSecond()
	{
		var people = Place.Get<Population>();
		if (!PlaceKitConfig.Rules.PlacesGrow || people.All.Count == 0 || !Place.State.IsNormal)
			return;
		int most = Place.Get<Standing>().MostPeople, beds = Place.SpotsOf("bed").Count();
		if (people.All.Count < beds && people.All.Count < most && HasFood(people.All.Count))
		{
			if (++sinceArrival < ArrivesAfter)
				return;
			sinceArrival = 0;
			Job[] jobs = people.All.Select(who => who.Job).Where(job => job is not Resting && !job.IsOfficial).GroupBy(job => job).OrderBy(group => group.Count()).Select(group => group.Key).ToArray();
			Persona added = people.Add(jobs.FirstOrDefault() ?? ModContent.GetInstance<Resting>());
			Packets.Tell(Place, "Mods.PlaceKit.Growth.Arrived", added.Name);
			return;
		}
		if (++sinceHouse % Day == 0)
			TryBuild();
	}

	/// <summary>Begins a house when there is a plan, enough of everything, and a free piece of ground.</summary>
	/// <param name="isWanted">Somebody has asked for it: then it begins also when material is missing.</param>
	public bool TryBuild(bool isWanted = false)
	{
		var people = Place.Get<Population>();
		var store = Place.Get<Storehouse>();
		var board = Place.Get<Board>();
		if (board.All.Any(order => order is Build { AddsSpots: true }))
			return false;
		if (!isWanted && (people.All.Count >= Place.Get<Standing>().MostPeople || !HasFood(people.All.Count)))
			return false;
		Blueprint plan = Place.Get<Buildings>().Library.LastOrDefault() ?? PlaceContent.All<Design>().Cast<Design>().FirstOrDefault(design => design.Fits(Place))?.Draw(Place);
		if (plan == null || !isWanted && !IsEnough(plan, store) || Place.Get<Buildings>().FindSite(plan) is not Point site)
			return false;
		Place.Get<Buildings>().LookOnce(); // Before there is half a house.
		board.Post(new Build { Plan = plan, At = site, AddsSpots = true });
		sinceHouse = 1;
		Packets.Tell(Place, "Mods.PlaceKit.Growth.Begins");
		return true;
	}

	private bool HasFood(int people) => Place.Get<Storehouse>().Count(Living.IsFood) >= people * FoodPerPerson;

	private static bool IsEnough(Blueprint plan, Storehouse store)
	{
		Dictionary<int, int> stock = store.Stock();
		foreach ((int item, int count) in plan.Needs(new Point(20, 20)).OrderByDescending(need => need.Value))
		{
			if (Crafts.Plan(item, count, stock) is not { } used)
				return false;
			foreach ((int type, int less) in used)
				stock[type] -= less;
		}
		return true;
	}

	public override void Save(TagCompound tag) => (tag["house"], tag["arrival"]) = (sinceHouse, sinceArrival);
	public override void Send(TagCompound tag) { }
	public override void Load(TagCompound tag) => (sinceHouse, sinceArrival) = (tag.GetInt("house"), tag.GetInt("arrival"));
}
