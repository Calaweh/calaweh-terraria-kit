using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Realms;

/// <summary>All realms of this world. A place belongs to one of them or to none. Changed only where the world is calculated; the players hear about it.</summary>
public class RealmAtlas : ModSystem
{
	private const int Format = 1; // Of what is saved.

	private static readonly Dictionary<string, Realm> all = new();
	private static readonly Dictionary<string, Realm> byPlace = new(); // By the key of a place on this map.
	private static TagCompound newer;

	public static IReadOnlyCollection<Realm> All => all.Values;

	public static Realm Find(string key) => key == null ? null : all.GetValueOrDefault(key);

	/// <summary>Null when it belongs to none.</summary>
	public static Realm Of(Place place) => place == null ? null : byPlace.GetValueOrDefault(place.Key);

	/// <summary>Two different places under the same flag.</summary>
	public static bool AreTogether(Place one, Place other) => one != other && Of(one) is Realm realm && realm == Of(other);

	/// <returns>Null when the key is taken. A place that belonged to another realm leaves it.</returns>
	public static Realm Found(string key, string name, Color color, Place capital)
	{
		if (!Atlas.IsAuthority || all.ContainsKey(key))
			return null;
		TakeOut(capital);
		var realm = new Realm(key, name, color, capital.Address);
		all[key] = realm;
		Changed();
		return realm;
	}

	public static void Join(Realm realm, Place place)
	{
		if (!Atlas.IsAuthority || Find(realm.Key) != realm || realm.Has(place))
			return;
		TakeOut(place);
		realm.members.Add(place.Address);
		Changed();
	}

	/// <summary>Without its last member a realm ends. Without its capital the member with the most people takes over.</summary>
	public static void Leave(Place place)
	{
		if (Atlas.IsAuthority && TakeOut(place))
			Changed();
	}

	/// <param name="place">A member.</param>
	public static void SetCapital(Realm realm, Place place)
	{
		if (!Atlas.IsAuthority || !realm.Has(place) || realm.Capital == place.Address)
			return;
		realm.Capital = place.Address;
		Changed();
	}

	private static bool TakeOut(Place place)
	{
		if (Of(place) is not Realm realm)
			return false;
		Address left = place.Address;
		realm.members.Remove(left);
		if (realm.members.Count == 0)
			all.Remove(realm.Key);
		else if (realm.Capital == left)
			realm.Capital = realm.Places.MaxBy(one => one.Get<Population>().All.Count)?.Address ?? realm.members[0];
		return true;
	}

	private static void Changed()
	{
		Index();
		if (Main.netMode == NetmodeID.Server && !WorldGen.gen)
			Packets.SendRealms();
	}

	private static void Index()
	{
		byPlace.Clear();
		foreach (Realm realm in all.Values)
		{
			foreach (Address one in realm.members.Where(one => one.Map == Atlas.Map))
				byPlace[one.Key] = realm;
		}
	}

	private static void Read(IEnumerable<TagCompound> saved)
	{
		all.Clear();
		foreach (TagCompound tag in saved)
		{
			Realm realm = Realm.Load(tag);
			all[realm.Key] = realm;
		}
		Index();
	}

	internal static void Write(BinaryWriter writer) => TagIO.Write(new TagCompound { ["all"] = all.Values.Select(realm => realm.Save()).ToList() }, writer);
	internal static void Read(BinaryReader reader) => Read(TagIO.Read(reader).GetList<TagCompound>("all"));

	public override void ClearWorld()
	{
		all.Clear();
		byPlace.Clear();
		newer = null;
	}

	public override void SaveWorldData(TagCompound tag)
	{
		if (newer != null)
		{
			foreach ((string key, object value) in newer)
				tag[key] = value;
		}
		else if (all.Count > 0)
			(tag["realms"], tag["format"]) = (all.Values.Select(realm => realm.Save()).ToList(), Format);
	}

	public override void LoadWorldData(TagCompound tag)
	{
		if (tag.GetInt("format") > Format)
			newer = tag;
		else
			Read(tag.GetList<TagCompound>("realms"));
	}

	// Players who join.
	public override void NetSend(BinaryWriter writer) => Write(writer);
	public override void NetReceive(BinaryReader reader) => Read(reader);
}

/// <summary>A place that is gone is no member anymore.</summary>
public class RealmEnds : GlobalPlace
{
	public override void OnRemoved(Place place) => RealmAtlas.Leave(place);
}
