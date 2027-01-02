using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader.IO;

namespace PlaceKit.Crops;

/// <summary>
/// What the people of a place have planted, and where there is room for more. It works for every <see cref="Crop"/> that is tended, also of other mods.
/// Only what they have planted themselves belongs to it: nobody touches the plants of a player. Only where the world is calculated.
/// </summary>
public class Fields : PlaceData
{
	public override bool NeedsGround => true;

	private const int LookEvery = 15, PatchesEvery = 10, SearchAgain = 600; // Seconds.
	private const int SearchAtOnce = 3000, FromSpots = 3, AboveSpots = 12; // Tiles.

	private sealed class Search
	{
		public Point? Found;
		public int First, Next, Until; // Tiles of the area; the second when it may begin again.
	}

	private readonly List<(Point At, Crop Crop)> plots = new();
	private readonly List<TagCompound> unknown = new(); // Of mods that are not there. Kept until they are back.
	private readonly Dictionary<Crop, Search> searches = new();
	private readonly HashSet<Point> bad = new(); // Nobody gets there.
	private int time;

	/// <summary>Where something stands, or stood and will be planted again.</summary>
	public IReadOnlyList<(Point At, Crop Crop)> Plots => plots;

	/// <summary>All crops that are here or could be planted here now.</summary>
	internal IEnumerable<Crop> Current => plots.Select(plot => plot.Crop).Concat(searches.Where(pair => pair.Value.Found != null).Select(pair => pair.Key)).Distinct();

	public int Count(Crop crop) => plots.Count(plot => crop.SharesLimit(plot.Crop));

	private bool Stands(Crop crop, Point at) => crop.IsYoung(Place, at) || crop.IsGrown(Place, at);

	/// <summary>Whether it may be planted there by all rules, except for the number of plots.</summary>
	private bool IsFree(Crop crop, Point at)
	{
		if (!crop.CanPlantAt(Place, at) || bad.Contains(at) || Lodes.Has(Place, at.X, at.Y) || crop.TooCrowded(Place, at))
			return false;
		foreach (Spot spot in Place.Spots) // Where people live and walk.
		{
			if (Math.Abs(spot.Tile.X - at.X) < FromSpots && Math.Abs(spot.Tile.Y - at.Y) < AboveSpots)
				return false;
		}
		return true;
	}

	public override void UpdateSecond()
	{
		var people = Place.Get<Population>();
		if (people.All.Count == 0)
			return;
		time++;
		for (int i = 0; i < plots.Count; i++)
			Grow(plots[i].Crop, plots[i].At);
		if (time % (people.IsShown ? LookEvery : LookEvery * 4) != 0)
			return;
		Dictionary<int, int> stock = Place.Get<Storehouse>().Stock();
		bool InStore(int seed) => stock.ContainsKey(seed) || Crafts.Plan(seed, 1, stock) != null;
		plots.RemoveAll(plot => IsLost(plot.Crop, plot.At, InStore));
		if (!Place.State.IsNormal)
			return;
		var wanted = new List<Crop>();
		foreach (Crop crop in All<Crop>())
		{
			if (!crop.IsTended)
				continue;
			if (!InStore(crop.Seed) && !people.All.Any(who => who.Bag.Count(crop.Seed) > 0))
				searches.Remove(crop);
			else
			{
				wanted.Add(crop);
				if (Count(crop) < crop.MostInPlace)
					Look(crop);
			}
		}
		if (plots.Count == 0 && wanted.Count == 0)
			return;
		var board = Place.Get<Board>();
		var nothing = new HashSet<Point>();
		if (!board.All.Any(order => order is TendCrops { For: 0 }) && people.All.Any(who => who.Down == 0 && Next(who, InStore, nothing) != null))
			board.Post(new TendCrops());
		// Somebody still has the only seeds in the bag, for example because the work was interrupted. Nobody else can plant them.
		if (!board.All.Any(order => order is TendCrops { For: not 0 }) && people.All.FirstOrDefault(who => who.Down == 0 && Next(who, seed => !InStore(seed) && who.Bag.Count(seed) > 0, nothing) is { IsRipe: false }) is { } owner)
			board.Post(new TendCrops { For = owner.Id });
	}

	private void Grow(Crop crop, Point at)
	{
		if (crop.MostInPatch <= 1)
		{
			if (crop.IsYoung(Place, at))
				crop.Growth.Grow(Place, crop, at, 1f / crop.GrowsIn);
		}
		else if (time % PatchesEvery == 0)
		{
			foreach (Point tile in crop.Patch(Place, crop.PlantAt(at)))
				crop.Growth.Grow(Place, crop, tile, (float)PatchesEvery / crop.GrowsIn);
		}
	}

	/// <summary>A player has planted something there, or nothing can be planted there again.</summary>
	private bool IsLost(Crop crop, Point at, Predicate<int> inStore)
	{
		Point plant = crop.PlantAt(at);
		if (Place.Get<Ground>().IsFromPlayer(plant.X, plant.Y))
			return true;
		if (Stands(crop, at))
			return false;
		return bad.Contains(at) || !crop.CanPlantAt(Place, at) || !inStore(crop.Seed) && !Place.Get<Population>().All.Any(who => who.Bag.Count(crop.Seed) > 0);
	}

	/// <summary>Looks for room in a part of the place, and goes on there the next time. After the whole place without any it rests.</summary>
	private void Look(Crop crop)
	{
		int width = Place.Area.Width, tiles = width * Place.Area.Height;
		if (!searches.TryGetValue(crop, out Search search))
			searches[crop] = search = new Search { First = Main.rand.Next(Math.Max(1, tiles)) };
		if (search.Found is Point known && IsFree(crop, known))
			return;
		search.Found = null;
		if (time < search.Until)
			return;
		for (int i = 0; i < SearchAtOnce && search.Next < tiles; i++, search.Next++)
		{
			int number = (search.First + search.Next) % tiles;
			var at = new Point(Place.Area.Left + number % width, Place.Area.Top + number / width);
			if (!WorldGen.InWorld(at.X, at.Y, 25) || !IsFree(crop, at) || plots.Any(plot => plot.At == at))
				continue;
			search.Found = at;
			return;
		}
		if (search.Next >= tiles)
			(search.First, search.Next, search.Until) = (Main.rand.Next(Math.Max(1, tiles)), 0, time + SearchAgain);
	}

	/// <summary>The next thing to do for this person, or null: first what is ripe, then what was there before, then something new.</summary>
	/// <param name="hasSeed">Whether they can get this seed.</param>
	internal (Crop Crop, Point At, Point Tile, bool IsRipe)? Next(Persona who, Predicate<int> hasSeed, ISet<Point> taken)
	{
		foreach ((Point at, Crop crop) in plots)
		{
			if (!taken.Contains(at) && !bad.Contains(at) && crop.Suits(who) > 0 && RipeTile(crop, at) is Point tile && Place.Get<Storehouse>().Count(crop.Produce(Place, at)) < crop.Enough)
				return (crop, at, tile, true);
		}
		foreach ((Point at, Crop crop) in plots)
		{
			if (!taken.Contains(at) && crop.Suits(who) > 0 && !Stands(crop, at) && hasSeed(crop.Seed) && IsFree(crop, at))
				return (crop, at, crop.PlantAt(at), false);
		}
		foreach ((Crop crop, Search search) in searches)
		{
			if (search.Found is Point at && !taken.Contains(at) && crop.Suits(who) > 0 && hasSeed(crop.Seed) && Count(crop) < crop.MostInPlace && IsFree(crop, at))
				return (crop, at, crop.PlantAt(at), false);
		}
		return null;
	}

	/// <summary>In a patch the tiles that were planted stay, so that the others can grow again.</summary>
	private Point? RipeTile(Crop crop, Point at)
	{
		Point plant = crop.PlantAt(at);
		if (crop.MostInPatch <= 1)
			return crop.IsRipe(Place, at) ? plant : null;
		foreach (Point tile in crop.Patch(Place, plant))
		{
			if (!plots.Any(plot => plot.Crop.PlantAt(plot.At) == tile) && crop.IsRipe(Place, tile)) // Two patches can touch.
				return tile;
		}
		return null;
	}

	/// <summary>Plants it and remembers the place.</summary>
	/// <returns>False when it is not possible there.</returns>
	public bool Plant(Crop crop, Point at)
	{
		bool isNew = !plots.Any(plot => plot.At == at);
		if (isNew && Count(crop) >= crop.MostInPlace || !IsFree(crop, at))
			return false;
		crop.Plant(Place, at);
		if (!Stands(crop, at))
			return false;
		if (isNew)
			plots.Add((at, crop));
		if (searches.TryGetValue(crop, out Search search))
			search.Found = null;
		return true;
	}

	/// <summary>Nobody gets there, or it cannot be done.</summary>
	internal void GiveUp(Point at) => bad.Add(at);

	public override void Save(TagCompound tag)
	{
		if (plots.Count + unknown.Count > 0)
			tag["plots"] = plots.Select(plot => new TagCompound { ["crop"] = plot.Crop.FullName, ["x"] = plot.At.X, ["y"] = plot.At.Y }).Concat(unknown).ToList();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		plots.Clear();
		unknown.Clear();
		foreach (TagCompound plot in tag.GetList<TagCompound>("plots"))
		{
			if (Find<Crop>(plot.GetString("crop")) is Crop crop)
				plots.Add((new Point(plot.GetInt("x"), plot.GetInt("y")), crop));
			else
				unknown.Add(plot);
		}
	}
}
