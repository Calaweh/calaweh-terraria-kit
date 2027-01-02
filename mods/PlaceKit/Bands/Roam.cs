using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;

namespace PlaceKit.Bands;

/// <summary>How people without a village move through the world. Write a class for each way.</summary>
public abstract class Roam : PlaceContent
{
	/// <summary>Where they want to get to, on the ground. Asked when they have arrived, or find no way. Null to stay.</summary>
	public abstract Point? Next(Place band);

	/// <summary>Seconds that they stay after arriving.</summary>
	public virtual int Stays => 120;

	/// <summary>From 0 to 24.</summary>
	public virtual bool TravelsAt(float hour) => hour is > 6 and < 20;

	/// <summary>Only where the world is calculated.</summary>
	public virtual void OnArrived(Place band) { }
}

/// <summary>Stays, like somebody who lives alone.</summary>
public class Settled : Roam
{
	public override Point? Next(Place band) => null;
}

/// <summary>Here and there, but never far from where they began.</summary>
public class Wandering : Roam
{
	protected virtual int Range => 400; // Tiles.

	public override Point? Next(Place band)
	{
		Point home = band.Get<Roaming>().Origin;
		for (int tries = 0; tries < 8; tries++)
		{
			int x = Math.Clamp(home.X + Main.rand.Next(-Range, Range + 1), 60, Main.maxTilesX - 60);
			if (Resident.GroundAt(new Point(x, band.Area.Center.Y)) is Point ground)
				return ground;
		}
		return null;
	}
}

/// <summary>From one place to the next, such as merchants.</summary>
public class Touring : Roam
{
	/// <summary>Only to places with this tag. Null for all.</summary>
	protected virtual string Tag => null;

	protected virtual int Range => 2000; // Tiles.

	public override Point? Next(Place band)
	{
		Place[] near = Atlas.All.Where(place => !place.IsBand && (Tag == null || place.Is(Tag)) && Math.Abs(place.Area.Center.X - band.Area.Center.X) < Range && !place.Area.Contains(band.Area.Center)).ToArray();
		return near.Length == 0 ? null : Entrance(Main.rand.Next(near));
	}

	private static Point? Entrance(Place place) => place.Spots.Where(spot => spot.Kind is "entrance" or "square").Select(spot => (Point?)spot.Tile).FirstOrDefault() ?? Resident.GroundAt(place.Area.Center);
}
