using System.Collections.Generic;
using ClassKit.Game;
using Infuser.Chair;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Infuser.Medicine;

/// <summary>
/// What the chair can inject. Every drug gives a meter. Write a class that inherits from this in any mod, and it exists:
/// the chair shows it in its colours, and no new picture is needed.
/// </summary>
public abstract class Drug : ModType, ILocalizedModType
{
	private static readonly List<Drug> all = new();

	public static IReadOnlyList<Drug> All => all;

	/// <summary>The same on all computers, but it may change when mods change.</summary>
	public int Type { get; private set; }

	public string LocalizationCategory => "Drugs";
	public virtual LocalizedText DisplayName => this.GetLocalization(nameof(DisplayName), PrettyPrintName);

	/// <summary>Five colours from dark to bright.</summary>
	public abstract Color[] Colors { get; }

	public abstract Meter Meter { get; }

	/// <summary>The chair injects it by itself when somebody without it sits down. Others are chosen in the window.</summary>
	public virtual bool GivenAtFirst => false;

	/// <summary>The chair needs at least this grade.</summary>
	public virtual int Grade => 1;

	protected sealed override void Register()
	{
		ModTypeLookup<Drug>.Register(this);
		Type = all.Count;
		all.Add(this);
	}

	/// <summary>Called by HotReload for a class that is new or replaced while the game runs.</summary>
	public static void HotJoined(ModType content, ModType former)
	{
		var drug = (Drug)content;
		drug.Type = (former as Drug)?.Type ?? all.Count;
		if (former == null)
			all.Add(drug);
		else
			all[drug.Type] = drug;
		Pictures.Forget();
	}

	public sealed override void SetupContent()
	{
		_ = DisplayName; // Puts the text into the language files.
		SetStaticDefaults();
	}

	/// <summary>Runs once, only on the computer of the player.</summary>
	public virtual void OnInjected(Player player)
	{
		player.Build().Unlock(Meter);
		player.Build().Choose(Meter);
	}
}
