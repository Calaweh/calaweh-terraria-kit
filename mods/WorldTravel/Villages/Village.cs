using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Hearts;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>What is known about a village while it is built. In the end it becomes a <see cref="Place"/>.</summary>
/// <param name="Name">Fishing, Farming, Market, Forest or Mountain. In small letters it is also the tag of the place.</param>
/// <param name="Jobs">Who moves in first. When there are more beds, it starts again from the beginning.</param>
public sealed record Village(string Name, Style Style, int Cover, params string[] Jobs)
{
	private readonly HashSet<HouseDesign> built = new();

	public List<Spot> Spots { get; } = new();
	public int Left { get; set; }
	public int Right { get; set; }
	public int Top { get; set; } = int.MaxValue;
	public int Bottom { get; set; }

	public int MostPeople { get; init; } = 10;

	public string Title => $"Mods.WorldTravel.Villages.{Name}";

	/// <summary>A design that no other house of this village has. Every second house has two floors.</summary>
	/// <param name="room">Columns that are needed on the ground floor.</param>
	public HouseDesign NewDesign(int room)
	{
		HouseDesign design;
		int tries = 0;
		do
		{
			int floors = built.Count % 2 == 0 ? 1 : 2;
			int least = System.Math.Max(floors == 1 ? 11 : 15, room + 4 + (floors == 1 ? 5 : 2)); // The bed or the rope; upstairs there are two beds.
			RoofShape roof = WorldGen.genRand.Next(Style.Shapes);
			design = new HouseDesign(roof, floors, WorldGen.genRand.Next(least, least + 3 + tries++ / 20));
		}
		while (built.Any(other => other.Roof == design.Roof && other.Width == design.Width) || built.Count > 0 && built.Last().Roof == design.Roof);
		built.Add(design);
		return design;
	}

	/// <summary>Near the first square, so that everybody passes it, or near another spot. Without room the village has none.</summary>
	internal static void AddAltar(Place place)
	{
		if (!place.Spots.OrderBy(spot => spot.Kind switch { "square" => 0, "gate" => 1, "bed" => 3, _ => 2 }).ToList().Any(spot => AltarTile.PutNear<RevivalAltarTile>(place, spot.Tile)))
			ModContent.GetInstance<WorldTravel>().Logger.Info($"Villages: {place.Key} has no room for an altar");
	}

	/// <summary>Where the guards call everybody together, near the first square like the altar.</summary>
	internal static void AddBell(Place place)
	{
		if (!place.SpotsOf("square").Concat(place.Spots).ToList().Any(spot => PlaceKit.Bells.BellTile.PutNear(place, spot.Tile)))
			ModContent.GetInstance<WorldTravel>().Logger.Info($"Villages: {place.Key} has no room for a bell");
	}

	/// <summary>Gives everybody a bed of their own and puts the village into the world.</summary>
	public Place Settle()
	{
		var place = new Place("WorldTravel/" + Name)
		{
			Name = Title,
			Area = new Rectangle(Left, Top, Right - Left, Bottom - Top),
			Tags = new HashSet<string> { "village", Name.ToLowerInvariant() },
			Spots = Spots,
		};
		if (!Atlas.Add(place))
			return null;
		AddAltar(place);
		AddBell(place);
		int people = System.Math.Min(MostPeople, Spots.Count(spot => spot.Kind == "bed"));
		for (int i = 0; i < people; i++)
			place.Get<Population>().Add(PlaceContent.Find<Job>("WorldTravel/" + Jobs[i % Jobs.Length]) ?? ModContent.GetInstance<Resting>());
		return place;
	}
}
