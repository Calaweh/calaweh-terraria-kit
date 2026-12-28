using System.Linq;
using ClassKit.Core;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace ClassKit.Game;

/// <summary>
/// Anything that changes what a player can do. Write a class that inherits from <see cref="CharacterClass"/>, <see cref="Talent"/>,
/// <see cref="Meter"/> or <see cref="Bond"/> in any mod, and it exists; nothing has to be registered.
/// There is one object for all players, so keep nothing about a player in it.
/// For a hook that is missing here, use a ModPlayer of your own and ask <c>player.Build().Strength&lt;MyTalent&gt;()</c>.
/// </summary>
public abstract class Perk : ModType, ILocalizedModType
{
	/// <summary>The same on all computers, but it may change when mods change. Save <see cref="ModType.FullName"/> instead.</summary>
	public int Type { get; private set; }

	public virtual string LocalizationCategory => "Perks";
	public virtual LocalizedText DisplayName => this.GetLocalization(nameof(DisplayName), PrettyPrintName);
	public virtual LocalizedText Description => this.GetLocalization(nameof(Description), () => "");

	/// <summary>When false, players can only choose it after <see cref="BuildPlayer.Unlock"/>.</summary>
	public virtual bool StartsUnlocked => true;

	/// <summary>Runs every update on all computers. Change the player's stats here, with the same result everywhere.</summary>
	/// <param name="strength">1 is normal. A second class or a bond may have less.</param>
	public virtual void Update(Player player, float strength) { }

	// These run only on the computer of the player.

	/// <param name="projectile">Null when a weapon hits directly.</param>
	public virtual void ModifyHit(Player player, NPC target, Projectile projectile, ref NPC.HitModifiers modifiers, float strength) { }
	public virtual void ModifyHurt(Player player, ref Player.HurtModifiers modifiers, float strength) { }
	/// <inheritdoc cref="ModifyHit"/>
	public virtual void OnHit(Player player, NPC target, Projectile projectile, NPC.HitInfo hit, int damage, float strength) { }
	public virtual void OnHurt(Player player, Player.HurtInfo hurt, float strength) { }
	public virtual void OnManaSpent(Player player, int mana, float strength) { }

	protected sealed override void Register()
	{
		ModTypeLookup<Perk>.Register(this);
		Type = Perks.Add(this);
	}

	/// <summary>Called by HotReload instead of <see cref="Register"/> for a class that is new or replaced while the game runs.</summary>
	/// <param name="former">The version whose place it takes, or null.</param>
	public static void HotJoined(ModType content, ModType former)
	{
		Perk perk = (Perk)content;
		perk.Type = Perks.Join(perk, (Perk)former);
		foreach (Player player in Main.player.Append(Main.clientPlayer).Concat(Main.PlayerList.Select(file => file.Player)))
		{
			if (player != null && player.TryGetModPlayer(out BuildPlayer build))
				build.Join(perk, (Perk)former);
		}
	}

	public sealed override void SetupContent()
	{
		_ = DisplayName; // Puts the texts into the language files.
		_ = Description;
		SetStaticDefaults();
	}
}

/// <summary>A way to play. Players may have several at once and change them freely. It need not belong to any weapon.</summary>
public abstract class CharacterClass : Perk
{
	/// <summary>Position in <see cref="Perks.Classes"/>.</summary>
	internal int Number;

	/// <summary>Free words such as "magic" or "support". Bonds can ask for them, so they also work with classes that are added later.</summary>
	public virtual string[] Tags => System.Array.Empty<string>();

	public virtual int HighestLevel => 10;

	/// <summary>The experience to get from this level to the next.</summary>
	public virtual int ExperienceFor(int level) => 100 * level;

	public bool Is(string tag) => System.Array.IndexOf(Tags, tag) >= 0;
}

public abstract class Talent : Perk
{
	public virtual int Cost => 1;
}

/// <summary>
/// A bar that fills and can be released when full. <see cref="Perk.Update"/> and the Modify methods work only while it is released.
/// The On methods always work, with strength 0 while it is not released, so they can fill it.
/// </summary>
public abstract class Meter : Perk
{
	/// <summary>Updates that the effect lasts; there are 60 in a second.</summary>
	public abstract int Duration(Player player);

	/// <summary>Runs every update while not released, only on the computer of the player. Fill it or empty it slowly here.</summary>
	public virtual void Charge(Player player, Gauge gauge) { }

	/// <summary>Runs once on all computers, for example for light and sound.</summary>
	public virtual void OnRelease(Player player) { }
}

/// <summary>What one class gives to another: between two players near each other, or between the two classes of one player.</summary>
public abstract class Bond : Perk
{
	/// <summary>Position in <see cref="Perks.Bonds"/>.</summary>
	internal int Number;

	/// <summary>True for both directions makes both sides stronger. Asked once, when the game loads.</summary>
	public abstract bool Connects(CharacterClass giver, CharacterClass receiver);

	/// <summary>0 for a bond that always works. Otherwise it works this many updates after the giver calls <see cref="BuildPlayer.Trigger"/>.</summary>
	public virtual int Duration => 0;
}
