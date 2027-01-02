using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.Localization;

namespace PlaceKit.Crops;

/// <summary>
/// Something that grows in a place: what its seed is, where it may be planted, how it grows, when it can be taken and what comes out, and how much of it there may be.
/// A new crop is one more class. The people of a place plant it when they have its seed, take it when it is ripe and plant it again, see <see cref="Fields"/>.
/// "At" is always the tile where it was planted: the ground below it, unless <see cref="PlantAt"/> says something else. In a patch it is the tile of the plant itself.
/// </summary>
public abstract class Crop : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	// Seed and ground.

	/// <summary>The item that is put into the ground. 0 when it is not planted by hand.</summary>
	public virtual int Seed => 0;

	/// <summary>Whether this item can start the crop somewhere.</summary>
	public virtual bool IsSeed(int item) => Seed != 0 && item == Seed;

	/// <summary>Where it may be planted. Asked for many tiles, so say no to most of them quickly.</summary>
	public abstract bool CanPlantAt(Place place, Point at);

	/// <summary>The lowest tile of the plant itself: where somebody puts the seed, and where they take it.</summary>
	public virtual Point PlantAt(Point at) => new(at.X, at.Y - 1);

	/// <summary>Puts the young plant there. By itself it places what the seed would place for a player.</summary>
	public virtual void Plant(Place place, Point at)
	{
		Point plant = PlantAt(at);
		if (ContentSamples.ItemsByType.TryGetValue(Seed, out Item seed) && seed.createTile >= 0)
			WorldGen.PlaceTile(plant.X, plant.Y, seed.createTile, true, style: seed.placeStyle);
		Worker.Tell(new Point(plant.X, plant.Y - 1), 1, 2);
	}

	// Growing.

	/// <summary>How it grows.</summary>
	public abstract Growing Growth { get; }

	/// <summary>Seconds on average for one step of growing.</summary>
	public virtual int GrowsIn => 900;

	/// <summary>Whether it stands there but still has to grow.</summary>
	public virtual bool IsYoung(Place place, Point at) => false;

	/// <summary>Whether there is a full plant.</summary>
	public virtual bool IsGrown(Place place, Point at) => false;

	/// <summary>Whether this tile belongs to such a plant, for counting patches and neighbours.</summary>
	public virtual bool Occupies(Place place, Point tile) => IsGrown(place, tile);

	/// <summary>For growing into a tree: whether it grows below the surface.</summary>
	public virtual bool Underground(Place place, Point at) => at.Y > Main.worldSurface;

	/// <summary>For spreading: whether a tile may become like the one beside it.</summary>
	public virtual bool CanSpreadTo(Place place, Point from, Point to) => false;

	/// <summary>For spreading: called after a tile has become the same as the one beside it, before players are told.</summary>
	public virtual void Joined(Place place, Point from, Point to) { }

	/// <summary>For ripening: the tile type of the next stage, or 0 when there is none.</summary>
	public virtual int NextStage(Place place, Point at) => 0;

	// Taking.

	/// <summary>Whether it can be taken now.</summary>
	public virtual bool IsRipe(Place place, Point at) => IsGrown(place, at) && (MostInPatch <= 1 || PatchIsFull(place, at));

	/// <summary>The item for which it is grown.</summary>
	public virtual int Produce(Place place, Point at) => 0;

	/// <summary>When the storehouse has so many of it, the plants stay where they are.</summary>
	public virtual int Enough => 60;

	/// <summary>It is felled with an axe, like a tree. Everything else is picked by hand.</summary>
	public virtual bool IsFelled => false;

	/// <summary>Takes it out of the world at once. What it gives by the rules of the game falls down, and whoever works there catches it.</summary>
	public virtual void Take(Place place, Point at)
	{
		Point plant = PlantAt(at);
		WorldGen.KillTile(plant.X, plant.Y);
		Worker.Tell(new Point(plant.X - 2, plant.Y - 20), 5, 22);
	}

	// Limits. At least one is needed.

	/// <summary>Most tiles in one patch, such as one lode. 1 for a single plant, 0 when a patch has no limit.</summary>
	public virtual int MostInPatch => 0;

	/// <summary>Most patches in one place. 0 when a place has no limit, which is only allowed for what the people do not plant by themselves.</summary>
	public virtual int MostInPlace => 0;

	/// <summary>Whether the other crop counts for <see cref="MostInPlace"/> too.</summary>
	public virtual bool SharesLimit(Crop other) => other == this;

	/// <summary>Distance in tiles within which growing counts as too crowded.</summary>
	public virtual int CrowdedWithin => 0;

	/// <summary>So many tiles of it within that distance and no more grow. 0 for no such limit.</summary>
	public virtual int Crowded => 0;

	/// <summary>Whether a patch already has as many tiles as it may have.</summary>
	public virtual bool PatchIsFull(Place place, Point at) => MostInPatch > 0 && Patch(place, at).Count >= MostInPatch;

	/// <summary>The tiles of the plant that hang together, from this one on. Never more than <see cref="MostInPatch"/>.</summary>
	public List<Point> Patch(Place place, Point at)
	{
		var all = new List<Point>();
		if (!Occupies(place, at))
			return all;
		all.Add(at);
		for (int i = 0; i < all.Count && all.Count < MostInPatch; i++)
		{
			for (int side = 0; side < 9 && all.Count < MostInPatch; side++)
			{
				var next = new Point(all[i].X + side % 3 - 1, all[i].Y + side / 3 - 1);
				if (WorldGen.InWorld(next.X, next.Y, 5) && !all.Contains(next) && Occupies(place, next))
					all.Add(next);
			}
		}
		return all;
	}

	/// <summary>Whether there is too much of it near this tile.</summary>
	public virtual bool TooCrowded(Place place, Point at)
	{
		if (Crowded <= 0 || CrowdedWithin <= 0)
			return false;
		int count = 0;
		for (int x = Math.Max(5, at.X - CrowdedWithin); x <= Math.Min(Main.maxTilesX - 5, at.X + CrowdedWithin); x++)
		{
			for (int y = Math.Max(5, at.Y - CrowdedWithin); y <= Math.Min(Main.maxTilesY - 5, at.Y + CrowdedWithin); y++)
			{
				if (Main.tile[x, y].HasTile && Occupies(place, new Point(x, y)) && ++count >= Crowded)
					return true;
			}
		}
		return false;
	}

	// People.

	/// <summary>Whether the people plant and take it by themselves. False for what has an order of its own, such as <see cref="TendLodes"/>.</summary>
	public virtual bool IsTended => Seed != 0;

	/// <summary>Who does it: 0 for never, the highest number goes first.</summary>
	public virtual float Suits(Persona who) => who.Job.Gardens ? 2 : 0;

	public override void SetStaticDefaults()
	{
		if (MostInPatch <= 0 && MostInPlace <= 0 && Crowded <= 0 || IsTended && MostInPlace <= 0)
			throw new InvalidOperationException($"Crop {GetType().FullName} has no limit: override {nameof(MostInPlace)}{(IsTended ? "" : $", {nameof(MostInPatch)} or {nameof(Crowded)}")}.");
		_ = DisplayName;
	}

	/// <summary>The crop of this seed, or null.</summary>
	public static Crop OfSeed(int item) => All<Crop>().Cast<Crop>().FirstOrDefault(crop => crop.IsSeed(item));
}
