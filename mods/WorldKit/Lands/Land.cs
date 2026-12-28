using System;
using System.Collections.Generic;
using System.Linq;
using Terraria.Localization;
using Terraria.ModLoader;

namespace WorldKit.Lands;

/// <summary>A kind of ground on which something can be built, such as a snowy plain or a cave. Write a class for each; nothing has to be registered.</summary>
public abstract class Land : ModType, ILocalizedModType
{
	private static readonly List<Land> all = new();

	public static IReadOnlyList<Land> All => all;

	public string LocalizationCategory => "Lands";
	public LocalizedText DisplayName => this.GetLocalization("DisplayName", () => Name);

	/// <summary>How well this piece of the world is described by it, from 0 (not at all) to 1. The highest wins.</summary>
	public abstract float Score(Patch patch);

	/// <summary>Null when no land fits.</summary>
	public static Land Of(Patch patch)
	{
		(Land best, float most) = (null, 0);
		foreach (Land land in all)
		{
			float score = land.Score(patch);
			if (score > most)
				(best, most) = (land, score);
		}
		return best;
	}

	protected sealed override void Register()
	{
		ModTypeLookup<Land>.Register(this);
		all.Add(this);
	}

	public sealed override void SetupContent() => SetStaticDefaults();

	/// <summary>Called by HotReload for a class that is new or replaced while the game runs.</summary>
	public static void HotJoined(ModType content, ModType before)
	{
		int at = all.IndexOf(before as Land);
		if (at < 0)
			all.Add((Land)content);
		else
			all[at] = (Land)content;
	}

	public override void Unload() => all.Remove(this);
}
