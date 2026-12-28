using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>
/// The people of a place dig ore for themselves: they walk to where they work, look for ore around it, dig their way to it, and carry it into the storehouse.
/// The way stays open, so a mine grows by itself.
/// </summary>
public class Quarry : Order
{
	private const int Look = 15, FullBag = 60, TooFar = 45, GiveUp = 60 * 45, Unseen = 8; // Updates; pieces; tiles; updates; seconds.

	private sealed class Job
	{
		public Point? Tile;
		public int Time;
		public bool Stows, IsOut;
	}

	private readonly Dictionary<int, Job> jobs = new(); // By person.
	private readonly HashSet<Point> skipped = new();
	private int dug;

	/// <summary>In tiles. It should lie inside of the place, because they may not dig anywhere else.</summary>
	public Rectangle Area { get; set; }

	/// <summary>The kind of spot from where they look for ore. Those whose job has the same spot do this work.</summary>
	public string Spot { get; set; } = "mine";

	/// <summary>Pieces of ore after which it is done.</summary>
	public int Count { get; set; } = 60;

	/// <summary>How far from their spot they look, in tiles.</summary>
	public int Around { get; set; } = 24;

	public int Dug => dug;

	public override int MostWorkers => 6;
	public override bool ClosesWay => false;
	public override float DonePart => Math.Min(1, (float)dug / Count);
	public override float Suits(Persona who) => who.Job.Spot == Spot && People.Habit.Hour > who.Job.Begins && People.Habit.Hour < who.Job.Ends ? 1 : 0;

	public override Progress Work(Worker worker)
	{
		int id = worker.Persona.Id;
		if (!jobs.TryGetValue(id, out Job job))
			jobs[id] = job = new Job();
		if (Suits(worker.Persona) == 0)
			job.Stows = job.IsOut = true; // The day is over.
		if (job.Stows)
			return Stow(worker, job);
		if (job.Tile is not Point tile)
		{
			if ((Main.GameUpdateCount + (uint)id) % Look != 0)
				return Progress.GoesOn;
			if (dug >= Count || worker.Bag.Items.Where(item => !Bag.IsGear(item)).Sum(item => item.stack) >= FullBag)
			{
				job.Stows = true;
				return Progress.GoesOn;
			}
			Point post = PostOf(id);
			if (Vector2.Distance(worker.NPC.Bottom / 16, post.ToVector2()) > TooFar && !worker.GoTo(post)) // On the ways that are there, before anybody digs.
				return Progress.GoesOn;
			(job.Tile, job.Time) = (Find(worker.NPC.Center.ToTileCoordinates(), post), 0);
			job.Stows = job.IsOut = job.Tile == null;
			return Progress.GoesOn;
		}
		if (!IsWanted(tile) || ++job.Time > GiveUp)
		{
			if (IsWanted(tile))
				skipped.Add(tile);
			job.Tile = null;
			return Progress.GoesOn;
		}
		if (!worker.Reach(tile))
			return Progress.GoesOn;
		switch (worker.Dig(tile))
		{
			case Progress.Done:
				(dug, job.Tile) = (dug + 1, null);
				break;
			case Progress.Impossible: // The pickaxe is too weak.
				skipped.Add(tile);
				job.Tile = null;
				break;
		}
		return Progress.GoesOn;
	}

	private Progress Stow(Worker worker, Job job)
	{
		Progress there = worker.Stow();
		if (there != Progress.Done)
			return there;
		(job.Stows, job.Time) = (false, 0);
		if (dug >= Count)
			return Progress.Done;
		if (!job.IsOut)
			return Progress.GoesOn;
		jobs.Remove(worker.Persona.Id);
		return Workers.Count > 1 || Suits(worker.Persona) == 0 ? Progress.Waits : Progress.Impossible; // Nothing left around here.
	}

	private Point PostOf(int id)
	{
		List<Spot> spots = Place.SpotsOf(Spot).ToList();
		return spots.Count == 0 ? Area.Center : spots[id % spots.Count].Tile;
	}

	private bool IsWanted(Point tile) => DigOre.IsOre(tile.X, tile.Y) && !Lodes.Has(Place, tile.X, tile.Y) && Ground.MayDig(Place, tile.X, tile.Y);

	/// <summary>The nearest ore that nobody else digs, close to the place where they work.</summary>
	private Point? Find(Point here, Point post)
	{
		Rectangle area = Rectangle.Intersect(Area, new Rectangle(post.X - Around, post.Y - Around, 2 * Around, 2 * Around));
		Point? best = null;
		int least = int.MaxValue;
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top; y < area.Bottom; y++)
			{
				int far = Math.Abs(x - here.X) + Math.Abs(y - here.Y) * 2;
				var tile = new Point(x, y);
				if (far < least && IsWanted(tile) && !skipped.Contains(tile) && !jobs.Values.Any(job => job.Tile == tile))
					(best, least) = (tile, far);
			}
		}
		return best;
	}

	/// <summary>Without bodies: a piece now and then, straight into the storehouse.</summary>
	public override Progress WorkUnseen(Persona who)
	{
		if (Suits(who) == 0)
			return Progress.Waits;
		if ((Age + who.Id) % Unseen != 0)
			return Progress.GoesOn;
		Point post = PostOf(who.Id);
		if (dug >= Count || Find(post, post) is not Point tile)
			return Progress.Done;
		var got = new Bag();
		Hands.Catch(got, null, () => WorldGen.KillTile(tile.X, tile.Y));
		foreach (Item item in got.Items)
			Place.Get<Storehouse>().Put(item);
		if (IsWanted(tile))
			skipped.Add(tile);
		else
			dug++;
		Worker.Tell(tile);
		return Progress.GoesOn;
	}

	public override void Save(TagCompound tag) => (tag["area"], tag["spot"], tag["count"], tag["around"], tag["dug"]) = (Area, Spot, Count, Around, dug);
	public override void Load(TagCompound tag) => (Area, Spot, Count, Around, dug) = (tag.Get<Rectangle>("area"), tag.GetString("spot"), tag.GetInt("count"), tag.GetInt("around"), tag.GetInt("dug"));
}
