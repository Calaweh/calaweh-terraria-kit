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
	private static readonly bool[] told = new bool[Main.maxPlayers]; // Players who know all places.
	private static int lastId;
	private static bool hasWorldPlaces;

	public static IReadOnlyList<Place> All => all;

	/// <summary>True where places may be changed.</summary>
	public static bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;

	// Asking.

	/// <summary>The place at this tile, or the smallest when there are several. Null when there is none.</summary>
	public static Place At(int x, int y) => index.At(x, y);
	public static Place At(Vector2 world) => index.At((int)MathF.Floor(world.X / 16), (int)MathF.Floor(world.Y / 16));

	public static Place ById(int id) => byId.GetValueOrDefault(id);
	public static Place Find(string key) => all.Find(place => place.Key == key);

	/// <param name="tag">For example "village". Null for any place.</param>
	/// <param name="distance">In tiles.</param>
	public static Place Nearest(Vector2 world, string tag = null, float distance = float.MaxValue)
	{
		Place found = null;
		foreach (Place place in all)
		{
			if (tag != null && !place.Is(tag))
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
		byId[place.Id] = place;
		index.Add(place.Area, place);
		ForGlobals(global => global.OnAdded(place));
	}

	internal static void TakeOut(Place place)
	{
		all.Remove(place);
		byId.Remove(place.Id);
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
			if (plays && !told[i])
			{
				foreach (Place place in all)
					Packets.SendPlace(place, i);
			}
			told[i] = plays;
		}
	}

	/// <summary>Runs by itself; only tests need to call it.</summary>
	public static void UpdateSecond(Place place)
	{
		place.StateTime++;
		if (place.State.Seconds > 0 && place.StateTime >= place.State.Seconds)
			SetState(place, place.State.Next);
		foreach (PlaceContent kind in PlaceContent.All<PlaceData>())
			place.Get((PlaceData)kind).UpdateSecond();
		ForGlobals(global => global.UpdateSecond(place));
	}

	// Saving.

	public override void ClearWorld()
	{
		all.Clear();
		byId.Clear();
		index.Clear();
		lastId = 0;
		hasWorldPlaces = false;
	}

	public override void SaveWorldData(TagCompound tag) => tag["places"] = all.Select(place => place.Save()).ToList();

	public override void LoadWorldData(TagCompound tag)
	{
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
			if (((WorldPlace)maker).Create() is Place place)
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
