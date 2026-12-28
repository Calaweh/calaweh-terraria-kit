using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Realms;

/// <summary>Several places under one flag. Make one with <see cref="RealmAtlas.Found"/>. Its members can lie on different maps.</summary>
public sealed class Realm
{
	/// <summary>Never changes.</summary>
	public string Key { get; }

	/// <summary>A text, or a key in the language files.</summary>
	public string Name { get; internal set; }

	/// <summary>Of its flag.</summary>
	public Color Color { get; internal set; }

	public Address Capital { get; internal set; }

	internal readonly List<Address> members = new();

	internal Realm(string key, string name, Color color, Address capital)
	{
		(Key, Name, Color, Capital) = (key, name, color, capital);
		members.Add(capital);
	}

	/// <summary>With the capital.</summary>
	public IReadOnlyList<Address> Members => members;

	public string DisplayName => Language.Exists(Name) ? Language.GetTextValue(Name) : Name;

	/// <summary>The members on this map.</summary>
	public IEnumerable<Place> Places => members.Select(one => one.Place).Where(place => place != null);

	public bool Has(Place place) => members.Contains(place.Address);

	internal TagCompound Save() => new()
	{
		["key"] = Key,
		["name"] = Name,
		["color"] = Color,
		["capital"] = Capital.ToString(),
		["members"] = members.Select(one => one.ToString()).ToList(),
	};

	internal static Realm Load(TagCompound tag)
	{
		var realm = new Realm(tag.GetString("key"), tag.GetString("name"), tag.Get<Color>("color"), Address.Parse(tag.GetString("capital")));
		realm.members.Clear();
		realm.members.AddRange(tag.GetList<string>("members").Select(Address.Parse));
		return realm;
	}
}
