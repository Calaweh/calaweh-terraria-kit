using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using Terraria;

namespace PlaceKit.Crops;

/// <summary>Takes what is ripe in the <see cref="Fields"/>, and plants where there is room. The crops say who does it.</summary>
public class TendCrops : Order
{
	private const int FullBag = 30, GiveUp = 60 * 60, FarAway = 3 * GiveUp; // Pieces; updates.
	private const int Unseen = 9, UnseenFelling = 40; // Seconds.

	private sealed class Job
	{
		public Crop Crop; // Null while they look for something to do.
		public Point At, Tile;
		public bool IsRipe, Stows;
		public int Time, Away;
	}

	private readonly Dictionary<int, Job> jobs = new(); // By person.
	private int unseen;

	public override int MostWorkers => 2;

	public override float Suits(Persona who)
	{
		float best = 0;
		foreach (Crop crop in Fields.Current)
			best = Math.Max(best, crop.Suits(who));
		return best;
	}

	private Fields Fields => Place.Get<Fields>();
	private HashSet<Point> Taken => jobs.Values.Where(job => job.Crop != null).Select(job => job.At).ToHashSet();

	private (Crop Crop, Point At, Point Tile, bool IsRipe)? Next(Persona who)
	{
		Dictionary<int, int> stock = Place.Get<Storehouse>().Stock();
		return Fields.Next(who, seed => who.Bag.Count(seed) > 0 || stock.ContainsKey(seed) || Crafts.Plan(seed, 1, stock) != null, Taken);
	}

	/// <summary>Whoever takes a plant keeps a seed of it, so that it can be planted again.</summary>
	private void KeepSeed(Crop crop, Bag bag)
	{
		if (crop.MostInPatch <= 1 && bag.Count(crop.Seed) == 0 && Place.Get<Storehouse>().Count(crop.Seed) == 0)
			bag.Add(crop.Seed);
	}

	public override Progress Work(Worker worker)
	{
		Persona who = worker.Persona;
		if (!jobs.TryGetValue(who.Id, out Job job))
			jobs[who.Id] = job = new Job();
		if (job.Stows || job.Crop == null && Suits(who) == 0)
		{
			Progress there = worker.Stow();
			if (there != Progress.Done)
				return there;
			job.Stows = false;
			if (Suits(who) > 0 && Next(who) != null)
				return Progress.GoesOn;
			jobs.Remove(who.Id);
			return jobs.Count == 0 ? Progress.Done : Progress.Waits;
		}
		if (job.Crop == null)
		{
			if (worker.Bag.Items.Where(item => !Bag.IsGear(item)).Sum(item => item.stack) > FullBag || Next(who) is not { } next)
			{
				job.Stows = true;
				return Progress.GoesOn;
			}
			(job.Crop, job.At, job.Tile, job.IsRipe, job.Time, job.Away) = (next.Crop, next.At, next.Tile, next.IsRipe, 0, 0);
		}
		// What they need. The way to the storehouse has its own limit.
		if (job.IsRipe ? job.Crop.IsFelled && worker.Bag.Best(item => item.axe) == null : worker.Bag.Count(job.Crop.Seed) == 0)
		{
			Progress there = job.IsRipe ? worker.FetchTool(item => item.axe) : worker.Fetch(job.Crop.Seed, 1);
			if (there == Progress.GoesOn && ++job.Away <= FarAway)
				return Progress.GoesOn;
			job.Away = 0;
			if (there == Progress.Done)
				return Progress.GoesOn;
			if (there == Progress.GoesOn || job.IsRipe)
				Fields.GiveUp(job.At);
			jobs.Remove(who.Id);
			return Progress.Waits;
		}
		if (++job.Time > GiveUp)
			return Leave(true);
		if (!worker.Reach(job.Tile))
			return Progress.GoesOn;
		if (!job.IsRipe)
		{
			if (!worker.Put(job.Crop.Seed, job.Tile))
				return Progress.GoesOn;
			bool stands = Fields.Plant(job.Crop, job.At);
			if (stands)
				worker.Bag.Take(job.Crop.Seed, 1);
			return Leave(!stands);
		}
		if (job.Crop.IsFelled)
		{
			Progress blow = worker.Chop(job.Tile);
			if (blow != Progress.Done)
				return blow == Progress.Impossible ? Leave(true) : Progress.GoesOn;
		}
		else
		{
			if (!worker.Put(0, job.Tile))
				return Progress.GoesOn;
			Take(job.Crop, job.At, job.Tile, worker.Bag);
		}
		if (Main.tile[job.Tile.X, job.Tile.Y].HasTile) // Something holds it.
			return Leave(true);
		KeepSeed(job.Crop, worker.Bag);
		return Leave(false);

		Progress Leave(bool isBad)
		{
			if (isBad)
				Fields.GiveUp(job.At);
			job.Crop = null;
			return Progress.GoesOn;
		}
	}

	/// <param name="tile">In a patch it is one of the tiles that have grown, and not the one that was planted.</param>
	private void Take(Crop crop, Point at, Point tile, Bag bag) => Hands.Catch(bag, item => Place.Get<Storehouse>().Put(item), () => crop.Take(Place, crop.MostInPatch <= 1 ? at : tile));

	public override Progress WorkUnseen(Persona who)
	{
		if (Suits(who) == 0)
			return Progress.Waits;
		if (Next(who) is not { } next)
			return Progress.Done;
		if (++unseen < (next.IsRipe && next.Crop.IsFelled ? UnseenFelling : Unseen))
			return Progress.GoesOn;
		unseen = 0;
		var store = Place.Get<Storehouse>();
		if (next.IsRipe)
		{
			var got = new Bag();
			Take(next.Crop, next.At, next.Tile, got);
			if (Main.tile[next.Tile.X, next.Tile.Y].HasTile)
				Fields.GiveUp(next.At);
			else
				KeepSeed(next.Crop, got);
			foreach (Item item in got.Items.ToList())
				store.Put(item);
			return Progress.GoesOn;
		}
		bool isOwn = who.Bag.Count(next.Crop.Seed) > 0;
		if (!isOwn && !store.TakeOrMake(next.Crop.Seed, 1, who))
			return Progress.Waits;
		if (isOwn)
			who.Bag.Take(next.Crop.Seed, 1);
		if (!Fields.Plant(next.Crop, next.At))
		{
			Fields.GiveUp(next.At);
			store.Put(next.Crop.Seed, 1);
		}
		return Progress.GoesOn;
	}
}
