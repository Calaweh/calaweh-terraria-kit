using System.Collections.Generic;
using System.Linq;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Places;

/// <summary>How large and important a place is, such as a village or a town. There is none until a mod writes a class for it.</summary>
public abstract class Rank : PlaceContent
{
	public LocalizedText DisplayName => Text("DisplayName", () => Name);

	/// <summary>The larger the number, the higher the rank.</summary>
	public abstract int Height { get; }

	/// <summary>A place with this rank grows until so many people live there. Then it can rise.</summary>
	public abstract int MostPeople { get; }

	/// <summary>How many <see cref="Law.Officials"/> such a place has. A few are enough.</summary>
	public virtual int MostOfficials => 0;

	/// <summary>Spots that a place must have before it rises to this rank, and how many of them.</summary>
	public virtual IReadOnlyDictionary<string, int> Needs => new Dictionary<string, int>();

	/// <summary>What must be true in the world before a place rises to this rank, for example that a boss is beaten. It keeps the rank when that changes.</summary>
	public virtual Events.Need When => null;

	/// <summary>Whether this kind of place can ever have the rank. A camp of miners need not become a town.</summary>
	public virtual bool Fits(Place place) => true;

	/// <summary>In multiplayer only on the server.</summary>
	public virtual void OnReached(Place place) { }

	/// <summary>The lowest rank above this one that fits, or null.</summary>
	public Rank Above(Place place) => All<Rank>().Cast<Rank>().Where(rank => rank.Height > Height && rank.Fits(place)).MinBy(rank => rank.Height);
}

/// <summary>The <see cref="Rank"/> of a place. Known to all players, however far away.</summary>
public class Standing : PlaceData
{
	public override bool NeedsGround => true;

	private const int Every = 60, FoodPerPerson = 3; // Seconds.

	private Rank rank;
	private string missing; // Of a mod that is not loaded.
	private int time;

	/// <summary>Null when it has none.</summary>
	public Rank Rank
	{
		get => rank;
		set
		{
			if (!Atlas.IsAuthority || rank == value)
				return;
			(rank, missing) = (value, null);
			SyncFar();
			value?.OnReached(Place);
		}
	}

	/// <summary>How many people a place grows to by itself.</summary>
	public int MostPeople => rank?.MostPeople ?? Growth.MostPeople;

	/// <summary>What is still missing before it rises: spots and how many, and "people", "food" and "world". Empty when it can rise now.</summary>
	public Dictionary<string, int> Lacks(Rank next)
	{
		var lacks = new Dictionary<string, int>();
		void Need(string what, int wanted, int there)
		{
			if (there < wanted)
				lacks[what] = wanted - there;
		}
		int people = Place.Get<Population>().All.Count;
		Need("people", MostPeople, people);
		Need("food", people * FoodPerPerson, Place.Get<Storehouse>().Count(Living.IsFood));
		foreach ((string spot, int count) in next.Needs)
			Need(spot, count, Place.SpotsOf(spot).Count());
		Need("world", 1, next.When?.IsTrue(Place) == false ? 0 : 1);
		return lacks;
	}

	public override void UpdateSecond()
	{
		if (++time % Every == 0)
			TryRise();
	}

	/// <summary>Runs by itself once a minute.</summary>
	public bool TryRise()
	{
		if (rank?.Above(Place) is not Rank next || !PlaceKitConfig.Rules.PlacesGrow || !Place.State.IsNormal || Lacks(next).Count > 0)
			return false;
		Rank = next;
		Packets.Tell(Place, "Mods.PlaceKit.Growth.Rises", next.DisplayName.Key);
		return true;
	}

	public override void Save(TagCompound tag)
	{
		if ((missing ?? rank?.FullName) is string name)
			tag["rank"] = name;
	}

	public override void Load(TagCompound tag)
	{
		string name = tag.ContainsKey("rank") ? tag.GetString("rank") : null;
		rank = Find<Rank>(name);
		missing = rank == null ? name : null;
	}

	public override void SendFar(TagCompound tag)
	{
		if (rank != null)
			tag["r"] = (short)rank.Type;
	}

	public override void LoadFar(TagCompound tag) => rank = tag.ContainsKey("r") ? Get<Rank>(tag.GetShort("r")) : null;
}
