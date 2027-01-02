using System;
using System.Collections.Generic;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BiomeKit;

/// <summary>
/// Everything that other mods can add to BiomeKit. Write a class that inherits from one of its kinds, and it exists; nothing has to be registered.
/// The kinds are the classes directly below this one.
/// </summary>
public abstract class BiomeContent : ModType, ILocalizedModType
{
	private static class Kind<T>
	{
		public static readonly List<BiomeContent> All = ListOf(typeof(T));
	}

	private static readonly Dictionary<Type, List<BiomeContent>> kinds = new();

	/// <summary>The same on all computers, but it may change when mods change. Save <see cref="Key"/> instead.</summary>
	public int Type { get; private set; }

	/// <summary>The name for saving and for other mods, such as "MyMod/Swamp".</summary>
	public virtual string Key => FullName;

	public virtual string LocalizationCategory => KindOf(GetType()).Name + "s";

	public virtual LocalizedText DisplayName => this.GetLocalization(nameof(DisplayName), PrettyPrintName);

	private static List<BiomeContent> ListOf(Type kind)
	{
		if (!kinds.TryGetValue(kind, out List<BiomeContent> list))
			kinds[kind] = list = new();
		return list;
	}

	private static Type KindOf(Type type)
	{
		while (type.BaseType != typeof(BiomeContent))
			type = type.BaseType;
		return type;
	}

	/// <summary>Everything of one kind, ordered by <see cref="Type"/>.</summary>
	public static IReadOnlyList<BiomeContent> All<T>() where T : BiomeContent => Kind<T>.All;

	/// <summary>Null when the number is wrong, which another computer could send.</summary>
	public static T Get<T>(int type) where T : BiomeContent => type >= 0 && type < Kind<T>.All.Count ? (T)Kind<T>.All[type] : null;

	/// <summary>By its <see cref="Key"/>. Null when the mod is not loaded.</summary>
	public static T Find<T>(string key) where T : BiomeContent
	{
		foreach (BiomeContent one in Kind<T>.All)
		{
			if (string.Equals(one.Key, key, StringComparison.OrdinalIgnoreCase))
				return (T)one;
		}
		return null;
	}

	protected sealed override void Register()
	{
		ModTypeLookup<BiomeContent>.Register(this);
		Join();
		OnRegister();
	}

	internal void Join()
	{
		List<BiomeContent> list = ListOf(KindOf(GetType()));
		Type = list.Count;
		list.Add(this);
		Biomes.Reading.Forget();
	}

	private protected virtual void OnRegister() { }

	/// <summary>Called by HotReload for a class that is new or replaced while the game runs.</summary>
	public static void HotJoined(ModType content, ModType before)
	{
		var added = (BiomeContent)content;
		if (before is not BiomeContent former)
		{
			added.Join();
			return;
		}
		added.Type = former.Type;
		ListOf(KindOf(added.GetType()))[added.Type] = added;
		added.Replaces(former);
		Biomes.Reading.Forget();
	}

	private protected virtual void Replaces(BiomeContent former) { }

	public sealed override void SetupContent()
	{
		_ = DisplayName;
		SetStaticDefaults();
	}

	public override void Unload()
	{
		ListOf(KindOf(GetType())).Clear();
		Biomes.Reading.Forget();
	}

	public override string ToString() => Key;
}
