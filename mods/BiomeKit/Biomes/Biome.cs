using System;
using System.Collections.Generic;
using BiomeKit.Hazards;
using BiomeKit.Lands;
using Microsoft.Xna.Framework;
using Terraria;

namespace BiomeKit.Biomes;

/// <summary>
/// A biome. Only <see cref="MakeTrait"/> is needed, everything else is an extra part that can be left out.
/// The game knows it as well, through the <see cref="BiomeScene"/> that is made for it: the bestiary, torches, and other mods.
/// </summary>
public abstract class Biome : BiomeContent
{
	private Trait trait;

	/// <summary>How it is recognised. Called once.</summary>
	protected abstract Trait MakeTrait();

	public Trait Trait => trait ??= MakeTrait();

	/// <summary>Who is inside is only outside again when the trait has fallen so far below the border. So nobody goes in and out all the time at the edge.</summary>
	public virtual float Slack => 0.05f;

	/// <summary>Null for the biomes of the game and of mods that do not use BiomeKit.</summary>
	public BiomeScene Scene { get; private set; }

	private protected virtual bool HasScene => true;

	/// <summary>For the bestiary: the path of a picture of 30 by 30 pixels, or null.</summary>
	public virtual string Icon => null;

	/// <summary>For the bestiary: the path of a picture of 115 by 65 pixels, or null.</summary>
	public virtual string Backdrop => null;

	/// <summary>For the bestiary, over the picture.</summary>
	public virtual Color? BackdropColor => null;

	/// <summary>Biomes that this one takes the place of while it is there. Their hazards, looks and inhabitants rest, but they still count as being there.</summary>
	public virtual IEnumerable<Biome> Covers => Array.Empty<Biome>();

	private List<Exposure> exposures;

	/// <summary>What the surroundings do to who is here. Called once.</summary>
	protected virtual IEnumerable<Exposure> MakeExposures() => Array.Empty<Exposure>();

	/// <summary>Other mods may add more, after everything has been loaded.</summary>
	public List<Exposure> Exposures => exposures ??= new List<Exposure>(MakeExposures());

	/// <summary>Whether they count now.</summary>
	internal virtual bool HasHazards => Exposures.Count > 0;

	/// <summary>Whether this creature lives here. Then the hazards of this biome do nothing to it. By itself that is who names the biome in NPC.SpawnModBiomes.</summary>
	public virtual bool IsHome(NPC npc) => Scene != null && npc.ModNPC?.SpawnModBiomes is int[] homes && Array.IndexOf(homes, Scene.Type) >= 0;

	private Lazy<Origin> origin;
	private Lazy<Spread> spread;

	/// <summary>How it comes into the world. Called once. Null when it does not come by itself, for example because players build it.</summary>
	protected virtual Origin MakeOrigin() => null;

	/// <summary>How it grows and fades. Called once. Null when it stays as it is.</summary>
	protected virtual Spread MakeSpread() => null;

	public Origin Origin => (origin ??= new(MakeOrigin)).Value;
	public Spread Spread => (spread ??= new(MakeSpread)).Value;

	/// <summary>It has just come into the world. Only where the world is calculated.</summary>
	/// <param name="area">In tiles.</param>
	public virtual void OnArrive(Rectangle area) { }

	/// <summary>On the computer of that player.</summary>
	public virtual void OnEnter(Player player) { }

	/// <inheritdoc cref="OnEnter"/>
	public virtual void OnLeave(Player player) { }

	/// <summary>The trait, for those who must be exact where the game has its own answer.</summary>
	internal virtual float ValueAt(Spot spot) => Trait.At(spot);

	private protected override void OnRegister()
	{
		if (HasScene)
			Mod.AddContent(Scene = new BiomeScene(this));
	}

	private protected override void Replaces(BiomeContent former)
	{
		Scene = ((Biome)former).Scene;
		Scene?.Show(this);
	}
}
