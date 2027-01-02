using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Roles;

/// <summary>Who has which <see cref="Office"/> at a place. Free ones are filled by themselves, the most important first, and only while there is enough to eat.</summary>
public class Offices : PlaceData
{
	private const int Every = 10; // Seconds.

	private readonly Dictionary<string, List<int>> holders = new(); // Office to people, by name, so that those of missing mods stay.
	private readonly Dictionary<string, int> vacant = new(); // Seconds until it is filled again.
	private int time;

	private Population People => Place.Get<Population>();

	public IEnumerable<Persona> HoldersOf(Office office) => holders.TryGetValue(office.FullName, out List<int> ids) ? ids.Select(People.ById).Where(who => who != null) : Array.Empty<Persona>();
	public IEnumerable<Persona> HoldersOf<T>() where T : Office => HoldersOf(ModContent.GetInstance<T>());

	public IEnumerable<Office> Of(Persona who)
	{
		foreach ((string name, List<int> ids) in holders)
		{
			if (ids.Contains(who.Id) && Find<Office>(name) is Office office)
				yield return office;
		}
	}

	/// <summary>How well it is done now: 1 by somebody who has it, less by a deputy, 0 by nobody.</summary>
	public float Strength(Office office)
	{
		foreach (Persona who in HoldersOf(office))
		{
			if (IsThere(who))
				return 1;
		}
		return office.DeputyStrength > 0 && office.Fits(Place) && People.All.Any(who => IsThere(who) && office.Suits(Place, who) > 0) ? office.DeputyStrength : 0;
	}

	public float Strength<T>() where T : Office => Strength(ModContent.GetInstance<T>());

	private static bool IsThere(Persona who) => who.Down == 0 && !who.IsAway;

	/// <summary>Gives it to this person now, whoever they are.</summary>
	/// <returns>False when everybody who can have it is there already, or this person is.</returns>
	public bool Appoint(Office office, Persona who)
	{
		if (!Atlas.IsAuthority || People.ById(who.Id) != who)
			return false;
		if (!holders.TryGetValue(office.FullName, out List<int> ids))
			holders[office.FullName] = ids = new();
		if (ids.Contains(who.Id) || ids.Count >= office.MostHolders(Place))
			return false;
		ids.Add(who.Id);
		vacant.Remove(office.FullName);
		office.OnAppointed(Place, who);
		Sync();
		return true;
	}

	/// <summary>Somebody new is found for it later.</summary>
	public void Dismiss(Office office, Persona who)
	{
		if (!Atlas.IsAuthority || !holders.TryGetValue(office.FullName, out List<int> ids) || !ids.Remove(who.Id))
			return;
		vacant[office.FullName] = office.VacantFor;
		Sync();
	}

	public override void UpdateSecond()
	{
		if (All<Office>().Count == 0 || People.All.Count == 0 && holders.Count == 0)
			return;
		foreach (string name in vacant.Keys.ToList())
		{
			if (--vacant[name] <= 0)
				vacant.Remove(name);
		}
		if (RemoveLost())
			Sync();
		if (++time % Every == 0 && Place.State.IsNormal)
			Fill();
	}

	private bool RemoveLost()
	{
		bool isNew = false;
		foreach ((string name, List<int> ids) in holders)
		{
			if (Find<Office>(name) is not Office office)
				continue;
			if (ids.RemoveAll(id => People.ById(id) == null) > 0)
				(isNew, vacant[name]) = (true, office.VacantFor);
			if (ids.Count > 0 && !office.Fits(Place)) // Too few are left. They have other worries now.
			{
				ids.Clear();
				isNew = true;
			}
		}
		return isNew;
	}

	/// <summary>Runs by itself every ten seconds.</summary>
	public void Fill()
	{
		const int starving = 4; // One of so many is hungry.
		if (People.All.Count(who => who.Trouble.HasFlag(Trouble.Hungry)) * starving > People.All.Count)
			return;
		foreach (Office office in All<Office>().Cast<Office>().OrderBy(office => office.Order))
		{
			if (vacant.ContainsKey(office.FullName) || !office.Fits(Place))
				continue;
			for (int free = office.MostHolders(Place) - HoldersOf(office).Count(); free > 0 && Best(office) is Persona who; free--)
				Appoint(office, who);
		}
	}

	private Persona Best(Office office)
	{
		const float alreadyBusy = 0.01f; // Among equals, whoever has less to do.
		Persona best = null;
		float highest = 0;
		foreach (Persona who in People.All)
		{
			if (!IsThere(who) || who.IsHired)
				continue;
			int has = 0;
			bool isBound = false;
			foreach (Office other in Of(who))
			{
				has++;
				isBound |= other == office || other.IsFullTime || office.IsFullTime;
			}
			float suits = isBound ? 0 : office.Suits(Place, who);
			if (suits > 0 && (suits -= has * alreadyBusy) > highest)
				(best, highest) = (who, suits);
		}
		return best;
	}

	public override void Save(TagCompound tag)
	{
		Send(tag);
		if (vacant.Count > 0)
			(tag["vacant"], tag["left"]) = (vacant.Keys.ToList(), vacant.Values.ToList());
	}

	public override void Send(TagCompound tag)
	{
		var held = holders.Where(one => one.Value.Count > 0).ToList();
		if (held.Count > 0)
			(tag["offices"], tag["people"]) = (held.Select(one => one.Key).ToList(), held.Select(one => one.Value.ToArray()).ToList());
	}

	public override void Load(TagCompound tag)
	{
		holders.Clear();
		vacant.Clear();
		foreach ((string name, int[] ids) in tag.GetList<string>("offices").Zip(tag.GetList<int[]>("people")))
			holders[name] = ids.ToList();
		foreach ((string name, int left) in tag.GetList<string>("vacant").Zip(tag.GetList<int>("left")))
			vacant[name] = left;
	}
}
