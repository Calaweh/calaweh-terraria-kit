using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Core;
using PlaceKit.Events;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Places;

/// <summary>
/// All places of the open world. They are changed only where the world is calculated, in single player or on the server; the players hear about it.
/// </summary>
public class Atlas : ModSystem
{
	private static readonly List<Place> all = new();
	private static readonly Dictionary<int, Place> byId = new();
	private static readonly AreaIndex<Place> index = new();
	private static readonly Dictionary<string, Place> byKey = new();
	private static readonly bool[] told = new bool[Main.maxPlayers]; // Players who know all places from afar.
	private static readonly Dictionary<Place, uint>[] near = Enumerable.Range(0, Main.maxPlayers).Select(_ => new Dictionary<Place, uint>()).ToArray(); // What each player knows in detail, and when it was last needed.
	private const int NearWithin = 200, FarBeyond = 300, ForgetAfter = 60 * 10; // Tiles; updates. Residents appear at 110.
	private const int Format = 1; // Of the places themselves. Everything inside them, such as data and orders, has its own version.
	private static TagCompound newer; // Saved by a newer version of the mod.
	private static int lastId;
	private static bool hasWorldPlaces;
	private static readonly HashSet<string> destroyed = new(); // Keys that do not come back.

	public static IReadOnlyList<Place> All => all;

	/// <summary>Name of this map for an <see cref="Address"/>. Empty for the main world. Set by the mod that makes the other maps, before the world is loaded.</summary>
	public static string Map { get; set; } = "";

	/// <summary>True where places may be changed.</summary>
	public static bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

	// Asking.

	/// <summary>The place at this tile, or the smallest when there are several. Null when there is none.</summary>
	public static Place At(int x, int y) => index.At(x, y);
	public static Place At(Vector2 world) => index.At((int)MathF.Floor(world.X / 16), (int)MathF.Floor(world.Y / 16));

	public static Place ById(int id) => byId.GetValueOrDefault(id);
	public static Place Find(string key) => key == null ? null : byKey.GetValueOrDefault(key);

	/// <param name="tag">For example "village". Null for any place that has ground.</param>
	/// <param name="distance">In tiles.</param>
	public static Place Nearest(Vector2 world, string tag = null, float distance = float.MaxValue)
	{
		Place found = null;
		foreach (Place place in all)
		{
			if (tag != null ? !place.Is(tag) : place.IsBand)
				continue;
			float now = place.DistanceTo(world);
			if (now <= distance && (found == null || now < distance))
				(found, distance) = (place, now);
		}
		return found;
	}

	// Changing.

	/// <summary>Works while a world is generated, when it is loaded, and at any time later.</summary>
	/// <returns>False when the key is taken.</returns>
	public static bool Add(Place place)
	{
		if (!IsAuthority || place.Area.Width <= 0 || place.Area.Height <= 0 || Find(place.Key) != null)
			return false;
		place.Id = ++lastId;
		Insert(place);
		if (!WorldGen.gen)
			Packets.SendPlace(place);
		return true;
	}

	public static bool Remove(Place place)
	{
		if (!IsAuthority || !all.Contains(place))
			return false;
		place.Get<Happening>().Stop();
		TakeOut(place);
		Packets.SendRemoved(place);
		return true;
	}

	/// <summary>Like <see cref="Remove"/>, and the <see cref="WorldPlace"/> that made it does not make it again.</summary>
	public static bool Destroy(Place place)
	{
		if (!Remove(place))
			return false;
		destroyed.Add(place.Key);
		return true;
	}

	/// <summary>Only for a <see cref="Bands.Band"/>; everything else stays where it is.</summary>
	/// <param name="feet">On the ground.</param>
	public static void Move(Place band, Point feet)
	{
		if (!IsAuthority || !band.IsBand)
			return;
		band.MoveTo(Bands.Band.CornerFor(feet));
		Packets.SendMoved(band);
	}

	public static void SetState<T>(Place place) where T : PlaceState => SetState(place, ModContent.GetInstance<T>());

	public static void SetState(Place place, PlaceState state)
	{
		if (!IsAuthority || place.State == state)
			return;
		Change(place, state);
		Packets.SendState(place);
	}

	internal static void Insert(Place place)
	{
		if (byId.TryGetValue(place.Id, out Place before))
			TakeOut(before);
		all.Add(place);
		byId[place.Id] = byKey[place.Key] = place;
		if (!place.IsBand) // They own no ground, so nothing that happens there is their business.
			index.Add(place.Area, place);
		ForGlobals(global => global.OnAdded(place));
	}

	internal static void TakeOut(Place place)
	{
		all.Remove(place);
		byId.Remove(place.Id);
		byKey.Remove(place.Key);
		foreach (Dictionary<Place, uint> known in near)
			known.Remove(place);
		index.Remove(place.Area, place);
		ForGlobals(global => global.OnRemoved(place));
	}

	internal static void Change(Place place, PlaceState state)
	{
		PlaceState before = place.State;
		place.Enter(state);
		ForGlobals(global => global.OnStateChanged(place, before));
	}

	internal static void ForGlobals(Action<GlobalPlace> action)
	{
		foreach (PlaceContent global in PlaceContent.All<GlobalPlace>())
			action((GlobalPlace)global);
	}

	// Every update.

	public override void PostUpdateWorld()
	{
		if (!IsAuthority)
			return;
		if (Main.netMode == NetmodeID.Server)
			TellNewPlayers();
		// Not all in the same update.
		for (int i = (int)(Main.GameUpdateCount % 60); i < all.Count; i += 60)
			UpdateSecond(all[i]);
	}

	private static void TellNewPlayers()
	{
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			bool plays = Netplay.Clients[i].State == 10;
			if (!plays)
				near[i].Clear();
			if (plays && !told[i])
			{
				foreach (Place place in all)
					Packets.SendPlace(place, i);
			}
			told[i] = plays;
		}
	}

	// Who knows what.

	/// <summary>True for players who hear about every change of this place.</summary>
	internal static bool Knows(int player, Place place) => near[player].ContainsKey(place);

	/// <summary>This player needs to know the place in detail now: they are near it, or near somebody who lives there.</summary>
	internal static void Need(int player, Place place)
	{
		if (Main.netMode != NetmodeID.Server || !told[player])
			return;
		if (!near[player].ContainsKey(place))
			Packets.SendNear(place, player);
		near[player][place] = Main.GameUpdateCount;
	}

	/// <summary>Something that is only sent in detail has changed, such as the spots.</summary>
	internal static void TellAgain(Place place)
	{
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			if (Main.netMode == NetmodeID.Server && Knows(i, place))
				Packets.SendNear(place, i);
		}
	}

	private static void LookWhoIsNear(Place place)
	{
		foreach (Player player in Main.ActivePlayers)
		{
			bool isKnown = near[player.whoAmI].TryGetValue(place, out uint needed);
			if (place.DistanceTo(player.Center) < (isKnown ? FarBeyond : NearWithin))
				Need(player.whoAmI, place);
			else if (isKnown && Main.GameUpdateCount - needed > ForgetAfter)
				near[player.whoAmI].Remove(place);
		}
	}

	/// <summary>Runs by itself; only tests need to call it.</summary>
	public static void UpdateSecond(Place place)
	{
		if (Main.netMode == NetmodeID.Server)
			LookWhoIsNear(place);
		place.StateTime++;
		if (place.State.Seconds > 0 && place.StateTime >= place.State.Seconds)
			SetState(place, place.State.Next);
		foreach (PlaceContent kind in PlaceContent.All<PlaceData>())
		{
			if (!place.IsBand || !((PlaceData)kind).NeedsGround)
				place.Get((PlaceData)kind).UpdateSecond();
		}
		ForGlobals(global => global.UpdateSecond(place));
	}

	// Saving.

	public override void ClearWorld()
	{
		all.Clear();
		byId.Clear();
		byKey.Clear();
		destroyed.Clear();
		newer = null;
		Array.Clear(told);
		foreach (Dictionary<Place, uint> known in near)
			known.Clear();
		index.Clear();
		lastId = 0;
		hasWorldPlaces = false;
	}

	public override void SaveWorldData(TagCompound tag)
	{
		if (newer != null)
		{
			foreach ((string key, object value) in newer)
				tag[key] = value;
			return;
		}
		tag["places"] = all.Select(place => place.Save()).ToList();
		tag["format"] = Format;
		if (destroyed.Count > 0)
			tag["destroyed"] = destroyed.ToList();
	}

	public override void LoadWorldData(TagCompound tag)
	{
		if (tag.GetInt("format") > Format)
		{
			newer = tag; // Written back unchanged.
			Mod.Logger.Warn("The places of this world were saved by a newer version of PlaceKit. They are kept, but cannot be used.");
			return;
		}
		destroyed.UnionWith(tag.GetList<string>("destroyed"));
		foreach (TagCompound saved in tag.GetList<TagCompound>("places"))
		{
			Place place = Place.Load(saved);
			place.Id = ++lastId;
			Insert(place);
		}
	}

	public override void PreUpdateWorld()
	{
		if (hasWorldPlaces || !IsAuthority)
			return;
		hasWorldPlaces = true; // Now everything has been loaded, also by other mods.
		foreach (PlaceContent maker in PlaceContent.All<WorldPlace>())
		{
			if (((WorldPlace)maker).Create() is Place place && !destroyed.Contains(place.Key))
				Add(place);
		}
	}
}

/// <summary>Knows where the player is.</summary>
public class PlacePlayer : ModPlayer
{
	/// <summary>The smallest place around this player, or null. Known on all computers.</summary>
	public Place Here { get; private set; }

	public override void PostUpdate()
	{
		Place now = Atlas.At(Player.Center);
		if (now == Here)
			return;
		Place before = Here;
		Here = now;
		if (before != null)
			Atlas.ForGlobals(global => global.OnLeft(before, Player));
		if (now != null)
			Atlas.ForGlobals(global => global.OnEntered(now, Player));
	}

	public override void OnEnterWorld() => Here = null;
}
