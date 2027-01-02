using System.Collections.Generic;
using System.IO;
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

	/// <summary>Different from all others in all worlds that belong together.</summary>
	public Address Address => new(Key, Atlas.Map);

	/// <summary>A text, or a key in the language files.</summary>
	public string Name { get; init; } = "";

	/// <summary>In tiles.</summary>
	public Rectangle Area { get => area; init => area = value; }

	private Rectangle area;

	/// <summary>Owns no ground and moves with its people, see <see cref="Bands.Band"/>.</summary>
	public bool IsBand => Is(Bands.Band.Tag);

	/// <summary>Use <see cref="Atlas.Move"/>.</summary>
	internal void MoveTo(Point corner) => area.Location = corner;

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
		TagCompound saved = found?.Write() ?? TakeUnread(kind); // Found but another class: HotReload has brought a new version of it.
		data[kind.Type] = found = kind.For(this);
		found.Read(saved);
		return found;
	}

	private TagCompound TakeUnread(PlaceData kind)
	{
		foreach (string name in kind.FormerNames.Prepend(kind.FullName))
		{
			if (!unread.ContainsKey(name))
				continue;
			TagCompound saved = unread.GetCompound(name);
			unread.Remove(name);
			return saved;
		}
		return new TagCompound();
	}

	/// <summary>What everybody knows about a place, however far away: enough for a map, and to hear who fights whom.</summary>
	internal void WriteFar(BinaryWriter writer)
	{
		writer.Write(Key);
		writer.Write(Name);
		foreach (int number in new[] { Area.X, Area.Y, Area.Width, Area.Height, Tags.Count })
			writer.Write7BitEncodedInt(number);
		foreach (string tag in Tags)
			writer.Write(tag);
		writer.Write7BitEncodedInt(State.Type);
		writer.Write7BitEncodedInt(StateTime);
		var all = new TagCompound();
		foreach (PlaceContent kind in PlaceContent.All<PlaceData>())
		{
			var one = new TagCompound();
			Get((PlaceData)kind).SendFar(one);
			if (one.Count > 0)
				all[kind.FullName] = one;
		}
		writer.Write(all.Count > 0);
		if (all.Count > 0)
			TagIO.Write(all, writer);
	}

	internal static Place ReadFar(BinaryReader reader)
	{
		(string key, string name) = (reader.ReadString(), reader.ReadString());
		var area = new Rectangle(reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
		var tags = new HashSet<string>();
		for (int left = reader.Read7BitEncodedInt(); left > 0; left--)
			tags.Add(reader.ReadString());
		var place = new Place(key) { Name = name, Area = area, Tags = tags };
		if (PlaceContent.Get<PlaceState>(reader.Read7BitEncodedInt()) is PlaceState state)
			place.State = state;
		place.StateTime = reader.Read7BitEncodedInt();
		if (reader.ReadBoolean())
		{
			foreach ((string kind, object far) in TagIO.Read(reader))
			{
				if (PlaceContent.Find<PlaceData>(kind) is PlaceData known)
					place.Get(known).LoadFar((TagCompound)far);
			}
		}
		return place;
	}

	/// <summary>The rest, for players who come near.</summary>
	internal TagCompound SaveNear()
	{
		var all = new TagCompound();
		foreach (PlaceContent kind in PlaceContent.All<PlaceData>())
		{
			TagCompound one = Get((PlaceData)kind).Write(toPlayers: true);
			if (one.Count > 0)
				all[kind.FullName] = one;
		}
		var tag = new TagCompound { ["kinds"] = Spots.Select(spot => spot.Kind).ToList(), ["spots"] = Spots.Select(spot => spot.Tile.ToVector2()).ToList(), ["data"] = all };
		if (IsBand)
			tag["corner"] = Area.Location.ToVector2(); // It has moved since this player heard of it.
		return tag;
	}

	internal void LoadNear(TagCompound tag)
	{
		if (IsBand && tag.ContainsKey("corner"))
			MoveTo(tag.Get<Vector2>("corner").ToPoint());
		Spots.Clear();
		Spots.AddRange(ReadSpots(tag));
		TagCompound all = tag.GetCompound("data");
		foreach (PlaceContent kind in PlaceContent.All<PlaceData>())
			Get((PlaceData)kind).Read(all.GetCompound(kind.FullName));
	}

	private static IEnumerable<Spot> ReadSpots(TagCompound tag) => tag.GetList<string>("kinds").Zip(tag.GetList<Vector2>("spots"), (kind, tile) => new Spot(kind, tile.ToPoint()));

	internal TagCompound Save()
	{
		var all = (TagCompound)unread.Clone();
		foreach ((int type, PlaceData kept) in data)
		{
			TagCompound one = kept.Write();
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
			Spots = ReadSpots(tag).ToList(),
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
