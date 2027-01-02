using System.Collections.Generic;
using System.Linq;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Deals;

/// <summary>
/// Who + under which condition + the player says yes = something happens. Write a class for each, and say what happens with <see cref="Effect"/>.
/// The player is asked first and can say no. What it costs is given back when it cannot happen.
/// </summary>
public abstract class Deal : ServerTopic
{
	/// <summary>For <see cref="Rest"/>: a player can do it a single time with this person.</summary>
	protected const int Once = -1;

	/// <summary>Who offers it.</summary>
	public abstract bool IsFrom(Talk talk);

	public abstract Effect What(Talk talk);

	/// <summary>What else must be true, or null.</summary>
	public virtual Need When => null;

	/// <summary>Seconds until the same player can do it again with the same person, or <see cref="Once"/>.</summary>
	public virtual int Rest => 0;

	public override LocalizedText Question => Text(nameof(Question), () => "?");

	/// <summary>What is said when it happens.</summary>
	public virtual LocalizedText Agreed => Text(nameof(Agreed), () => "...");

	public override bool Fits(Talk talk) => base.Fits(talk) && IsFrom(talk) && When?.IsTrue(talk.Place) != false && !talk.Place.Get<DealMemory>().IsResting(this, talk);

	public sealed override NetworkText Serve(Talk talk, int price, out bool works)
	{
		Effect what = What(talk);
		LocalizedText no = talk.Place.Get<DealMemory>().IsResting(this, talk) ? Effect.Text("Again") : what.Hinders(talk);
		if (!(works = no == null))
			return no.ToNetworkText();
		what.Happen(talk);
		if (Rest != 0)
			talk.Place.Get<DealMemory>().Note(this, talk);
		return Agreed.ToNetworkText();
	}

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		_ = Agreed;
	}
}

/// <summary>Which players have done what with whom, for as long as it matters.</summary>
public class DealMemory : PlaceData
{
	private const int Most = 500;

	private readonly record struct Entry(string Deal, int Persona, string Player);

	private readonly Dictionary<Entry, int> all = new(); // Seconds left, or Once.

	private static Entry Of(Deal deal, Talk talk) => new(deal.FullName, talk.Persona.Id, talk.Player.name);

	public bool IsResting(Deal deal, Talk talk) => all.Count > 0 && all.ContainsKey(Of(deal, talk));

	internal void Note(Deal deal, Talk talk)
	{
		if (all.Count >= Most && all.Where(one => one.Value > 0).OrderBy(one => one.Value).Select(one => (Entry?)one.Key).FirstOrDefault() is Entry soonest)
			all.Remove(soonest);
		all[Of(deal, talk)] = deal.Rest;
		Sync();
	}

	public override void UpdateSecond()
	{
		if (all.Count == 0)
			return;
		bool isOver = false;
		foreach ((Entry key, int left) in all.ToList())
		{
			if (Place.Get<Population>().ById(key.Persona) == null)
				all.Remove(key); // They are gone.
			else if (left > 1)
				all[key] = left - 1;
			else if (left >= 0)
				isOver |= all.Remove(key);
		}
		if (isOver)
			Sync();
	}

	public override void Save(TagCompound tag) => Write(tag, all.ToList());

	/// <summary>Only about those who play now, so that it stays small.</summary>
	public override void Send(TagCompound tag) => Write(tag, all.Where(one => Main.player.Any(player => player.active && player.name == one.Key.Player)).ToList());

	private static void Write(TagCompound tag, List<KeyValuePair<Entry, int>> some)
	{
		if (some.Count > 0)
			(tag["deals"], tag["people"], tag["players"], tag["left"]) = (some.Select(one => one.Key.Deal).ToList(), some.Select(one => one.Key.Persona).ToList(), some.Select(one => one.Key.Player).ToList(), some.Select(one => one.Value).ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		(IList<string> deals, IList<int> people, IList<string> players, IList<int> left) = (tag.GetList<string>("deals"), tag.GetList<int>("people"), tag.GetList<string>("players"), tag.GetList<int>("left"));
		for (int i = 0; i < left.Count; i++)
			all[new Entry(deals[i], people[i], players[i])] = left[i];
	}
}
