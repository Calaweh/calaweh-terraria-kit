using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PlaceKit.Law;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Villages;

namespace VillageProbe;

/// <summary>The officials of the real villages, and what they do to a player.</summary>
public partial class Recorder
{
	private IEnumerable<int> LookAtLaw(Place place)
	{
		place.Get<Standing>().Rank = ModContent.GetInstance<Town>();
		var officials = place.Get<Officials>();
		int before = officials.All.Count();
		while (officials.TryAppoint() != null) { }
		Persona[] all = officials.All.ToArray();
		Say("LA11", "officials of a town, less than one of each", 3 - all.Select(who => who.Job).Distinct().Count());
		Say("LA11", "officials that are too many", Math.Max(0, all.Length - 3));
		Say("LA11", "officials that can be hired, or wear no armour", all.Count(who => who.Job.CanBeHired || who.Outfit.Defense < 15));
		Say("LA11", "a village that has another number than one", ModContent.GetInstance<SmallVillage>().MostOfficials - 1);
		Player player = Visitor;
		Visit(place);
		for (int i = 0; i < 300 && all.Any(who => place.Get<Population>().BodyOf(who) == null); i++)
		{
			Visit(place);
			yield return 1;
		}
		(Fine fine, Restraint restraint) = (ModContent.GetInstance<Fine>(), ModContent.GetInstance<Restraint>());
		Item[] bag = player.inventory.Select(item => item.Clone()).ToArray();
		foreach (Item item in player.inventory)
			item.TurnToAir();
		Say("LA11", "a fine for somebody without money", fine.Weight(place, player, all[0]) == 0 && restraint.Weight(place, player, all[0]) > 0 ? 0 : 1);
		player.inventory[50] = new Item(ItemID.GoldCoin, 10);
		Say("LA11", "no fine for somebody with money", fine.Weight(place, player, all[0]) > restraint.Weight(place, player, all[0]) ? 0 : 1);

		Say("LA11", "nobody can be sent", officials.Send(player, fine, new[] { all[0] }) ? 0 : 1);
		Duty duty = place.Get<Board>().All.OfType<Duty>().First();
		typeof(Duty).GetProperty("Worked").SetValue(duty, 1);
		var worker = new Worker((Resident)place.Get<Population>().BodyOf(all[0]).ModNPC);
		int treasury = place.Get<Economy>().Treasury, favour = place.Get<Favour>().Of(player);
		fine.Work(duty, worker, player);
		typeof(Takings).GetMethod("Answer", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { player, 9_999_999 }); // More than was asked for.
		Say("LA11", $"the fine is not a fifth of 10 gold: {place.Get<Economy>().Treasury - treasury}", place.Get<Economy>().Treasury - treasury == 20000 ? 0 : 1);
		Say("LA11", "the fine is not the end of it", duty.Work(worker) == Progress.Done ? 0 : 1);
		place.Get<Board>().End(duty, true);
		Say("LA11", "nothing is settled", place.Get<Favour>().Of(player) - favour == fine.Settles ? 0 : 1);
		for (int i = 0; i < bag.Length; i++)
			player.inventory[i] = bag[i];
		foreach (Persona who in officials.All.Skip(before).ToArray())
			place.Get<Population>().Remove(who);
	}
}
