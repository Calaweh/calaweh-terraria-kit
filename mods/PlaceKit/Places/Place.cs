using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Places;

/// <summary>A point that matters, such as "entrance", "square", "bed", "post" or "treasure". Any word is allowed.</summary>
public readonly record struct Spot(string Kind, Point Tile)
{
	public Vector2 World => Tile.ToWorldCoordinates(8, 16); // On the ground.
}

/// <summary>Any part of a world with a name and a state: a village, a camp, a mine, the base of a player. Make one and give it to <see cref="Atlas.Add"/>.</summary>
public sealed class Place
{
	/// <summary>Never changes and is different from all others in this world.</summary>
	public string Key { get; }

	/// <summary>A text, or a key in the language files.</summary>
	public string Name { get; init; } = "";

	/// <summary>In tiles.</summary>
	public Rectangle Area { get; init; }

	/// <summary>Free words such as "village". Events can ask for them.</summary>
	public HashSet<string> Tags { get; init; } = new();

	public List<Spot> Spots { get; init; } = new();

	/// <summary>Short number for messages. Only valid until the world is closed.</summary>
	public int Id { get; internal set; }

	/// <summary>Change it with <see cref="Atlas.SetState"/>.</summary>
	public PlaceState State { get; internal set; }

	/// <summary>Seconds since the state began.</summary>
	public int StateTime { get; internal set; }

	private readonly Dictionary<int, PlaceData> data = new(); // By type.
	private TagCompound unread = new(); // Of data that nobody asked for yet, or of mods that are not loaded.
	private string missingState;

	public Place(string key)
	{
		Key = key;
		State = ModContent.GetInstance<Calm>();
	}

	public string DisplayName => Language.Exists(Name) ? Language.GetTextValue(Name) : Name;
	public Vector2 Center => Area.Center.ToWorldCoordinates();

	public bool Is(string tag) => Tags.Contains(tag);

	/// <summary>In tiles, 0 inside.</summary>
	public float DistanceTo(Vector2 world) => AreaIndex<Place>.Distance(Area, world.X / 16, world.Y / 16);

	public IEnumerable<Spot> SpotsOf(string kind) => Spots.Where(spot => spot.Kind == kind);

	/// <summary>The players for whom this is <see cref="PlacePlayer.Here"/>.</summary>
	public IEnumerable<Player> Players
	{
		get
		{
			foreach (Player player in Main.player)
			{
				if (player.active && player.GetModPlayer<PlacePlayer>().Here == this)
					yield return player;
			}
		}
	}

	public T Get<T>() where T : PlaceData => (T)Get(ModContent.GetInstance<T>());

	internal PlaceData Get(PlaceData kind)
	{
		if (data.TryGetValue(kind.Type, out PlaceData found) && found.GetType() == kind.GetType())
			return found;
		TagCompound saved = unread.GetCompound(kind.FullName);
		found?.Save(saved); // HotReload has brought a new version of the class.
		data[kind.Type] = found = kind.For(this);
		found.Load(saved);
		unread.Remove(kind.FullName);
		return found;
	}

	/// <param name="toPlayers">For a message instead of the world file.</param>
	internal TagCompound Save(bool toPlayers = false)
	{
		var all = (TagCompound)unread.Clone();
		foreach ((int type, PlaceData kept) in data)
		{
			var one = new TagCompound();
			if (toPlayers)
				kept.Send(one);
			else
				kept.Save(one);
			if (one.Count > 0)
				all[PlaceContent.Get<PlaceData>(type).FullName] = one;
		}
		return new TagCompound
		{
			["key"] = Key,
			["name"] = Name,
			["area"] = Area,
			["tags"] = Tags.ToList(),
			["kinds"] = Spots.Select(spot => spot.Kind).ToList(),
			["spots"] = Spots.Select(spot => spot.Tile.ToVector2()).ToList(),
			["state"] = missingState ?? State.FullName,
			["time"] = StateTime,
			["data"] = all,
		};
	}

	internal static Place Load(TagCompound tag)
	{
		string state = tag.GetString("state");
		var place = new Place(tag.GetString("key"))
		{
			Name = tag.GetString("name"),
			Area = tag.Get<Rectangle>("area"),
			Tags = tag.GetList<string>("tags").ToHashSet(),
			Spots = tag.GetList<string>("kinds").Zip(tag.GetList<Vector2>("spots"), (kind, tile) => new Spot(kind, tile.ToPoint())).ToList(),
			StateTime = tag.GetInt("time"),
			unread = tag.GetCompound("data"),
		};
		if (PlaceContent.Find<PlaceState>(state) is PlaceState known)
			place.State = known;
		else
			place.missingState = state; // Calm until its mod is back.
		return place;
	}

	internal void Enter(PlaceState state)
	{
		(State, StateTime, missingState) = (state, 0, null);
	}
}
