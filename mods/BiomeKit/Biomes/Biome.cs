using System;
using System.Collections.Generic;
using BiomeKit.Hazards;
using BiomeKit.Lands;
using BiomeKit.Life;
using BiomeKit.Looks;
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

	/// <summary>Whether this creature lives here. Then the hazards of this biome do nothing to it. By itself that is who is in the <see cref="Dwellers"/> of it or of its layers, or names the biome in NPC.SpawnModBiomes.</summary>
	public virtual bool IsHome(NPC npc) => Family.Contains(npc.type) || Scene != null && npc.ModNPC?.SpawnModBiomes is int[] homes && Array.IndexOf(homes, Scene.Type) >= 0;

	private Lazy<Origin> origin;
	private Lazy<Spread> spread;

	/// <summary>How it comes into the world. Called once. Null when it does not come by itself, for example because players build it.</summary>
	protected virtual Origin MakeOrigin() => null;

	/// <summary>How it grows and fades. Called once. Null when it stays as it is.</summary>
	protected virtual Spread MakeSpread() => null;

	public Origin Origin => (origin ??= new(MakeOrigin)).Value;
	public Spread Spread => (spread ??= new(MakeSpread)).Value;

	private Lazy<Look> look;

	/// <summary>What it looks and sounds like. Called once. Null changes nothing.</summary>
	protected virtual Look MakeLook() => null;

	public Look Look => (look ??= new(MakeLook)).Value;

	/// <summary>Numbers of background pictures of the game for above the ground. Used when the <see cref="Look"/> has no style of its own. -1 leaves one of them out.</summary>
	public virtual (int Far, int Middle, int Near)? SurfacePictures => null;

	/// <summary>Seven numbers of background pictures of the game for below the ground, from the surface down to the lava.</summary>
	public virtual int[] UndergroundPictures => null;

	private List<Dweller> dwellers;
	private List<Catch> catches;
	private List<Treasure> treasures;
	private List<Sprout> sprouts;
	private HashSet<int> family;

	protected virtual IEnumerable<Dweller> MakeDwellers() => Array.Empty<Dweller>();
	protected virtual IEnumerable<Catch> MakeCatches() => Array.Empty<Catch>();
	protected virtual IEnumerable<Treasure> MakeTreasures() => Array.Empty<Treasure>();
	protected virtual IEnumerable<Sprout> MakeSprouts() => Array.Empty<Sprout>();

	/// <summary>Who comes here by themselves.</summary>
	public IReadOnlyList<Dweller> Dwellers => dwellers ??= new List<Dweller>(MakeDwellers());

	/// <summary>What can be caught with a rod.</summary>
	public IReadOnlyList<Catch> Catches => catches ??= new List<Catch>(MakeCatches());

	/// <summary>What lies in its chests.</summary>
	public IReadOnlyList<Treasure> Treasures => treasures ??= new List<Treasure>(MakeTreasures());

	/// <summary>Plants that come up again.</summary>
	public IReadOnlyList<Sprout> Sprouts => sprouts ??= new List<Sprout>(MakeSprouts());

	/// <summary>Where it is strongest, nobody else comes, not even the monsters of the game.</summary>
	public virtual bool KeepsOthersOut => false;

	/// <summary>How many creatures come, compared with other places. 0.5 is half as many.</summary>
	public virtual float Crowd => 1;

	/// <summary>It has just come into the world. Only where the world is calculated.</summary>
	/// <param name="area">In tiles.</param>
	public virtual void OnArrive(Rectangle area) { }

	/// <summary>On the computer of that player.</summary>
	public virtual void OnEnter(Player player) { }

	/// <inheritdoc cref="OnEnter"/>
	public virtual void OnLeave(Player player) { }

	/// <summary>The trait, for those who must be exact where the game has its own answer.</summary>
	internal virtual float ValueAt(Spot spot) => Trait.At(spot);

	private HashSet<int> Family
	{
		get
		{
			if (family != null)
				return family;
			family = new HashSet<int>();
			Biome whole = this is Layer mine ? mine.Of : this;
			foreach (BiomeContent one in All<Biome>())
			{
				var biome = (Biome)one;
				if (biome != whole && (biome is not Layer layer || layer.Of != whole))
					continue;
				foreach (Dweller dweller in biome.Dwellers)
					family.Add(dweller.Type);
			}
			return family;
		}
	}

	private protected override void OnRegister()
	{
		if (!HasScene)
			return;
		Mod.AddContent(Scene = new BiomeScene(this));
		if (SurfacePictures is (int far, int middle, int near))
			Mod.AddContent(Scene.Surface = new SurfaceBackdrop(Name + "Surface", far, middle, near));
		if (UndergroundPictures is int[] pictures)
			Mod.AddContent(Scene.Underground = new UndergroundBackdrop(Name + "Underground", pictures));
	}

	private protected override void Replaces(BiomeContent former)
	{
		Scene = ((Biome)former).Scene;
		Scene?.Show(this);
	}
}
