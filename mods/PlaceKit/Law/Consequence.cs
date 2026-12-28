using System.Collections.Generic;
using System.Linq;
using PlaceKit.Life;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Law;

/// <summary>
/// What follows when a place likes a player very little, or very much. It begins at one number and ends at another one, so that it does not flicker.
/// A new one is one more class. All of this runs only where the world is calculated, and only while the player is in the world.
/// </summary>
public abstract class Consequence : PlaceContent
{
	public LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Below 0: begins at this number or less. Above 0: at this number or more.</summary>
	public abstract int Begins { get; }

	/// <summary>Ends when the number has come back to this.</summary>
	public virtual int Ends => Begins / 2;

	public virtual bool Fits(Place place) => true;

	public virtual void OnBegin(Place place, Player player) { }

	/// <summary>Once a second while it lasts.</summary>
	public virtual void UpdateSecond(Place place, Player player) { }

	public virtual void OnEnd(Place place, Player player) { }

	public override void SetStaticDefaults() => _ = DisplayName;

	internal bool IsReached(int favour, bool isOn)
	{
		int limit = isOn ? Ends : Begins;
		return Begins < 0 ? isOn ? favour < limit : favour <= limit : isOn ? favour > limit : favour >= limit;
	}
}

/// <summary>Which consequences a place has for whom.</summary>
public class Conduct : PlaceData
{
	private sealed class Record
	{
		public readonly HashSet<Consequence> On = new();
		public readonly List<string> Missing = new(); // Names from mods that are not loaded. They stay.
		public int? Seen; // The number when nothing was on. Until it changes there is nothing to decide.
	}

	private readonly Dictionary<string, Record> all = new(); // By name of the player.

	public bool Has<T>(Player player) where T : Consequence => Has(ModContent.GetInstance<T>(), player);
	public bool Has(Consequence what, Player player) => all.TryGetValue(player.name, out Record mine) && mine.On.Contains(what);

	public IEnumerable<Consequence> Of(Player player) => all.TryGetValue(player.name, out Record mine) ? mine.On.OrderBy(what => what.Type) : Enumerable.Empty<Consequence>();

	public override void UpdateSecond()
	{
		var favour = Place.Get<Favour>();
		foreach (Player player in Main.ActivePlayers)
		{
			if (!all.TryGetValue(player.name, out Record mine))
			{
				if (!favour.Knows(player))
					continue;
				all[player.name] = mine = new Record();
			}
			int now = favour.Of(player);
			if (mine.On.Count == 0 && mine.Seen == now)
				continue;
			bool isWaiting = false; // Reached, but it does not fit now.
			foreach (Consequence what in All<Consequence>())
			{
				bool isOn = mine.On.Contains(what), isReached = what.IsReached(now, isOn), fits = isReached && what.Fits(Place);
				isWaiting |= isReached && !fits;
				if (fits && !isOn)
				{
					mine.On.Add(what);
					what.OnBegin(Place, player);
				}
				else if (fits)
					what.UpdateSecond(Place, player);
				else if (isOn)
				{
					mine.On.Remove(what);
					what.OnEnd(Place, player);
				}
			}
			mine.Seen = isWaiting ? null : now;
		}
	}

	public override void Save(TagCompound tag)
	{
		var some = all.Where(pair => pair.Value.On.Count + pair.Value.Missing.Count > 0).ToList();
		if (some.Count > 0)
			(tag["who"], tag["what"]) = (some.Select(pair => pair.Key).ToList(), some.Select(pair => string.Join('\n', pair.Value.On.Select(what => what.FullName).Concat(pair.Value.Missing))).ToList());
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		all.Clear();
		foreach ((string who, string what) in tag.GetList<string>("who").Zip(tag.GetList<string>("what")))
		{
			var mine = all[who] = new Record();
			foreach (string name in what.Split('\n'))
			{
				if (Find<Consequence>(name) is Consequence known)
					mine.On.Add(known);
				else
					mine.Missing.Add(name);
			}
		}
	}
}

/// <summary>They tell the player to stop.</summary>
public class Warned : Consequence
{
	public override int Begins => PlaceKitConfig.Rules.WarnAt;
	public override bool Fits(Place place) => PlaceKitConfig.Rules.PlacesPunish && place.Get<People.Population>().All.Count > 0;
	public override void OnBegin(Place place, Player player) => Packets.Tell(player, "Mods.PlaceKit.Law.Warned", place.Name);
}

/// <summary>The officials come for the player, see <see cref="Officials"/>. Without any, nothing happens.</summary>
public class Wanted : Consequence
{
	public override int Begins => PlaceKitConfig.Rules.PunishAt;
	public override bool Fits(Place place) => PlaceKitConfig.Rules.PlacesPunish && place.Get<Officials>().All.Any();
	public override void OnBegin(Place place, Player player) => Packets.Tell(player, "Mods.PlaceKit.Law.Wanted", place.Name);
	public override void UpdateSecond(Place place, Player player) => place.Get<Officials>().TrySend(player);
}

/// <summary>Everybody there is an enemy of the player, until they apologize or the number has risen again.</summary>
public class Outlawed : Consequence
{
	public override int Begins => PlaceKitConfig.Rules.OutlawAt;
	public override bool Fits(Place place) => PlaceKitConfig.Rules.PlacesPunish && PlaceKitConfig.Rules.PlayersMayAttack && place.Get<People.Population>().All.Count > 0;

	public override void OnBegin(Place place, Player player)
	{
		place.Get<Relations>().Declare(Side.Of(player), lasting: true);
		if (place.State.IsNormal && War.IsNear(player, place))
			Atlas.SetState<Alert>(place);
		Packets.Tell(player, "Mods.PlaceKit.Law.Outlawed", place.Name);
	}

	public override void OnEnd(Place place, Player player)
	{
		if (!War.IsAtWar(player, place))
			return; // They have made peace themselves.
		place.Get<Relations>().MakePeace(Side.Of(player), forgive: true);
		Packets.Tell(player, "Mods.PlaceKit.Law.Forgiven", place.Name);
	}
}
