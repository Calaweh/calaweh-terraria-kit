using System;
using System.Collections.Generic;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Places;

/// <summary>
/// Everything that other mods can add to PlaceKit. Write a class that inherits from one of its kinds, and it exists; nothing has to be registered.
/// The kinds are the classes directly below this one.
/// </summary>
public abstract class PlaceContent : ModType, ILocalizedModType
{
	private static class Kind<T>
	{
		public static readonly List<PlaceContent> All = ListOf(typeof(T));
	}

	private static readonly Dictionary<Type, List<PlaceContent>> kinds = new();
	private static readonly Dictionary<string, PlaceContent> former = new();

	/// <summary>The same on all computers, but it may change when mods change. Save <see cref="ModType.FullName"/> instead.</summary>
	public int Type { get; private set; }

	public virtual string LocalizationCategory => KindOf(GetType()).Name + "s";

	// Saving. These three keep old worlds alive when something is changed later.

	private const string VersionKey = "version";

	/// <summary>Of what this class saves. Raise it whenever the saved keys or their meaning change, and say in <see cref="Upgrade"/> what to do with the old ones.</summary>
	public virtual int Version => 1;

	/// <summary>Full names that this class had before, such as "OldMod/OldName". What was saved under them is found again.</summary>
	public virtual IEnumerable<string> FormerNames => Array.Empty<string>();

	/// <summary>Turns what version <paramref name="from"/> has saved into what the next version would have saved. Called once for each step.</summary>
	public virtual void Upgrade(TagCompound tag, int from) { }

	internal TagCompound Stamp(TagCompound tag)
	{
		if (Version > 1 && tag.Count > 0)
			tag[VersionKey] = Version;
		return tag;
	}

	/// <summary>Brings something saved up to date.</summary>
	/// <returns>False when a newer version of the mod has saved it. Then it must be kept as it is.</returns>
	internal bool Renew(TagCompound tag)
	{
		int from = tag.ContainsKey(VersionKey) ? tag.GetInt(VersionKey) : 1;
		if (from > Version)
		{
			ModContent.GetInstance<PlaceKit>().Logger.Warn($"{GetType().FullName} was saved by a newer version ({from}, this is {Version}). It is kept, but cannot be used.");
			return false;
		}
		for (; from < Version && tag.Count > 0; from++)
			Upgrade(tag, from);
		return true;
	}

	private static List<PlaceContent> ListOf(Type kind)
	{
		if (!kinds.TryGetValue(kind, out List<PlaceContent> list))
			kinds[kind] = list = new();
		return list;
	}

	private static Type KindOf(Type type)
	{
		while (type.BaseType != typeof(PlaceContent))
			type = type.BaseType;
		return type;
	}

	/// <summary>Everything of one kind, ordered by <see cref="Type"/>.</summary>
	public static IReadOnlyList<PlaceContent> All<T>() where T : PlaceContent => Kind<T>.All;

	/// <summary>Null when the number is wrong, which another computer could send.</summary>
	public static T Get<T>(int type) where T : PlaceContent => type >= 0 && type < Kind<T>.All.Count ? (T)Kind<T>.All[type] : null;

	/// <summary>Null when the mod is not loaded.</summary>
	public static T Find<T>(string fullName) where T : PlaceContent => fullName != null && (ModContent.TryFind(fullName, out PlaceContent found) || former.TryGetValue(fullName, out found)) ? found as T : null;

	protected sealed override void Register()
	{
		ModTypeLookup<PlaceContent>.Register(this);
		List<PlaceContent> list = ListOf(KindOf(GetType()));
		Type = list.Count;
		list.Add(this);
		foreach (string name in FormerNames)
			former[name] = this;
	}

	/// <summary>Called by HotReload for a class that is new or replaced while the game runs.</summary>
	public static void HotJoined(ModType content, ModType before)
	{
		var added = (PlaceContent)content;
		List<PlaceContent> list = ListOf(KindOf(added.GetType()));
		added.Type = (before as PlaceContent)?.Type ?? list.Count;
		if (before == null)
			list.Add(added);
		else
			list[added.Type] = added;
		foreach (string name in added.FormerNames)
			former[name] = added;
	}

	public sealed override void SetupContent() => SetStaticDefaults();

	/// <summary>A text of this class in the language files.</summary>
	protected LocalizedText Text(string key, Func<string> otherwise = null) => this.GetLocalization(key, otherwise);
}
