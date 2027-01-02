using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Crops;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>A piece of rock that miners have filled with stone and a little ore. The ore spreads in it like chlorophyte, until there is enough.</summary>
public sealed class Lode
{
	public const int Width = 5, Height = 5, Most = 16; // Tiles; so many of them become ore.
	internal const int Ripe = 11;
	private const int Keeps = 3;

	/// <summary>The item that they put in.</summary>
	public int Ore { get; init; }

	public Rectangle Area { get; init; }

	/// <summary>The side from which they work: -1 or 1.</summary>
	public int Face { get; init; }

	/// <summary>Whether there is a first piece for it. Later ones stay in the rock.</summary>
	internal bool HasSeed { get; set; } = true;

	internal bool IsHarvest { get; set; }

	private int filled; // One bit for each cell with something that they have put there.

	public static int Cells => Width * Height;
	private int OreTile => ContentSamples.ItemsByType[Ore].createTile;

	/// <summary>The cells are counted from the back to the front, so that nobody walls themselves off.</summary>
	public Point this[int cell] => new(Face < 0 ? Area.Right - 1 - cell / Height : Area.Left + cell / Height, Area.Bottom - 1 - cell % Height);

	public bool IsFilled(int cell) => (filled & 1 << cell) != 0 && Tile(cell) is { HasTile: true } tile && (tile.TileType == TileID.Stone || tile.TileType == OreTile);
	public bool IsOre(int cell) => IsFilled(cell) && Tile(cell).TileType == OreTile;
	internal bool IsStone(int cell) => IsFilled(cell) && Tile(cell).TileType == TileID.Stone;
	private Tile Tile(int cell) => Main.tile[this[cell].X, this[cell].Y];

	/// <summary>The cell of this tile, or -1 when it is not in this lode.</summary>
	internal int CellOf(Point tile)
	{
		if (!Area.Contains(tile))
			return -1;
		int column = Face < 0 ? Area.Right - 1 - tile.X : tile.X - Area.Left, row = Area.Bottom - 1 - tile.Y;
		return column >= 0 && column < Width && row >= 0 && row < Height ? column * Height + row : -1;
	}

	internal void SetFilled(int cell, bool isFilled) => filled = isFilled ? filled | 1 << cell : filled & ~(1 << cell);

	public int Grown => Enumerable.Range(0, Cells).Count(IsOre);

	/// <summary>What has to be done next, or null while it only grows.</summary>
	internal (int Cell, Step What)? Next(ISet<Point> taken)
	{
		int grown = Grown;
		IsHarvest = IsHarvest ? grown > Keeps : grown >= Ripe;
		bool isFull = true;
		for (int cell = Cells - 1; IsHarvest && cell >= 0; cell--) // From the front.
		{
			if (IsOre(cell) && !taken.Contains(this[cell]))
				return (cell, Step.Dig);
		}
		if (IsHarvest)
			return null;
		for (int cell = 0; cell < Cells; cell++)
		{
			if (IsFilled(cell))
				continue;
			isFull = false;
			if (!taken.Contains(this[cell]))
				return (cell, Tile(cell).HasTile ? Step.Dig : Step.Fill);
		}
		return isFull && grown == 0 && !taken.Contains(this[Cells / 2]) ? (Cells / 2, Step.Seed) : null;
	}

	/// <summary>Turns a stone beside a piece of ore into ore, sometimes, as the ore's crop grows.</summary>
	/// <param name="chance">For each piece of ore.</param>
	internal void Grow(Place place, float chance)
	{
		int[] ore = Enumerable.Range(0, Cells).Where(IsOre).ToArray();
		OreVein vein = ModContent.GetInstance<OreVein>();
		foreach (int from in ore)
			vein.Growth.Grow(place, vein, this[from], chance);
	}

	internal void Put(int cell, int tile)
	{
		Point at = this[cell];
		Main.tile[at.X, at.Y].ResetToType((ushort)tile);
		WorldGen.SquareTileFrame(at.X, at.Y);
		SetFilled(cell, true);
		Worker.Tell(at);
	}

	internal TagCompound Save() => new() { ["ore"] = ItemIO.Save(new Item(Ore)), ["area"] = Area, ["face"] = Face, ["filled"] = filled, ["seed"] = HasSeed };

	internal static Lode Load(TagCompound tag) => new() { Ore = ItemIO.Load(tag.GetCompound("ore")).type, Area = tag.Get<Rectangle>("area"), Face = tag.GetInt("face"), filled = tag.GetInt("filled"), HasSeed = tag.GetBool("seed") };
}

internal enum Step { Dig, Fill, Seed }

/// <summary>
/// The lodes of a place, so that its miners never run out of work: they dig out most of the ore, fill the holes with stone, and wait until it has grown again.
/// Only where the world is calculated, and only for people whose job has <see cref="Job.Ores"/>.
/// </summary>
public class Lodes : PlaceData
{
	public override bool NeedsGround => true;

	private const int Every = 10, OpenEvery = 120; // Seconds.
	internal const int MostLodes = 4;
	private const float GrowsIn = 240; // Seconds until a piece of ore has made another one, when there is room around it.
	internal const int CrowdedWithin = 12, Crowded = 60; // Tiles.
	private const int Around = 26, Below = 34; // From the spot of the miners.

	private readonly List<Lode> all = new();
	private readonly HashSet<Point> bad = new(); // Nobody could get there.
	private int time = Main.rand?.Next(OpenEvery) ?? 0;

	public IReadOnlyList<Lode> All => all;

	/// <summary>Whether a tile belongs to one. Others leave it alone.</summary>
	public static bool Has(Place place, int x, int y)
	{
		foreach (Lode lode in place.Get<Lodes>().all)
		{
			if (lode.Area.Contains(x, y))
				return true;
		}
		return false;
	}

	public override void UpdateSecond()
	{
		if (++time % Every != 0)
			return;
		foreach (Lode lode in all)
			lode.Grow(Place, Every / GrowsIn);
		if (!Place.State.IsNormal)
			return;
		Persona[] miners = Place.Get<Population>().All.Where(who => who.Job.Ores.Length > 0).ToArray();
		if (miners.Length == 0)
			return;
		if (time % OpenEvery == 0 && all.Count < Math.Min(MostLodes, miners.Length + 1))
			Open(miners[all.Count % miners.Length].Job);
		var board = Place.Get<Board>();
		if (all.Count > 0 && !board.All.Any(order => order is TendLodes) && Next(new HashSet<Point>()) != null)
			board.Post(new TendLodes());
	}

	internal static bool IsCrowded(Point tile)
	{
		int ore = 0;
		for (int x = Math.Max(5, tile.X - CrowdedWithin); x <= Math.Min(Main.maxTilesX - 5, tile.X + CrowdedWithin); x++)
		{
			for (int y = Math.Max(5, tile.Y - CrowdedWithin); y <= Math.Min(Main.maxTilesY - 5, tile.Y + CrowdedWithin); y++)
				ore += Main.tile[x, y] is { HasTile: true } near && TileID.Sets.Ore[near.TileType] ? 1 : 0;
		}
		return ore >= Crowded;
	}

	/// <summary>The lode and cell of this tile, or null when no lode has it.</summary>
	internal (Lode Lode, int Cell)? At(Point tile)
	{
		foreach (Lode lode in all)
		{
			if (lode.Area.Contains(tile))
				return (lode, lode.CellOf(tile));
		}
		return null;
	}

	internal (Lode Lode, int Cell, Step What)? Next(ISet<Point> taken)
	{
		foreach (Lode lode in all)
		{
			if (lode.Next(taken) is var (cell, what))
				return (lode, cell, what);
		}
		return null;
	}

	/// <summary>Nobody gets there.</summary>
	internal void GiveUp(Lode lode)
	{
		if (all.Remove(lode))
			bad.Add(lode.Area.Location);
	}

	/// <summary>Chooses the nearest wall of natural ground beside a floor.</summary>
	public bool Open(Job job)
	{
		Lode best = null;
		int least = int.MaxValue;
		foreach (Point post in Place.SpotsOf(job.Spot).Select(spot => spot.Tile))
		{
			for (int x = post.X - Around; x <= post.X + Around; x++)
			{
				for (int feet = post.Y - Around; feet <= post.Y + Below; feet++)
				{
					int far = Math.Abs(x - post.X) + Math.Abs(feet - post.Y);
					if (far >= least || !WorldGen.InWorld(x, feet, 20) || !WorldGen.SolidTile(x, feet) || !IsOpen(x, feet - 1) || !IsOpen(x, feet - 2) || !IsOpen(x, feet - 3))
						continue;
					foreach (int side in new[] { -1, 1 })
					{
						var area = new Rectangle(side > 0 ? x + 1 : x - Lode.Width, feet - Lode.Height, Lode.Width, Lode.Height);
						if (bad.Contains(area.Location) || !IsRock(area))
							continue;
						(best, least) = (new Lode { Area = area, Face = -side, Ore = job.Ores[all.Count % job.Ores.Length] }, far);
						break;
					}
				}
			}
		}
		if (best == null)
			return false;
		all.Add(best);
		return true;
	}

	private static bool IsOpen(int x, int y) => !WorldGen.SolidTile(x, y);

	/// <summary>Only natural ground, also around it, so that nothing falls down that stands on it.</summary>
	private bool IsRock(Rectangle area)
	{
		if (all.Any(lode => lode.Area.Intersects(area)) || Place.Spots.Any(spot => area.Contains(spot.Tile)))
			return false;
		for (int x = area.Left; x < area.Right; x++)
		{
			for (int y = area.Top - 1; y <= area.Bottom; y++)
			{
				if (!WorldGen.SolidTile(x, y) || !Ground.MayDig(Place, x, y))
					return false;
			}
		}
		return true;
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			tag["lodes"] = all.Select(lode => lode.Save()).ToList();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		all.Clear();
		all.AddRange(tag.GetList<TagCompound>("lodes").Select(Lode.Load).Where(lode => ContentSamples.ItemsByType[lode.Ore].createTile >= 0)); // Not of a missing mod.
	}
}

/// <summary>Digs ore out of the lodes, slowly, and fills them again with stone, which the place buys when it has none.</summary>
public class TendLodes : Order
{
	private const int Slowness = 3, AtOnce = 10, FullBag = 30, GiveUp = 60 * 60, Unseen = 9; // Times; pieces; updates; seconds.

	private sealed class Job
	{
		public Lode Lode;
		public int Cell, Time;
		public Step What;
		public bool Stows;
	}

	private readonly Dictionary<int, Job> jobs = new(); // By person.

	public override int MostWorkers => 2;
	public override float Suits(Persona who) => who.Job.Ores.Length > 0 && People.Habit.Hour > who.Job.Begins && People.Habit.Hour < who.Job.Ends ? 1 : 0;

	private Lodes Lodes => Place.Get<Lodes>();
	private HashSet<Point> Taken => jobs.Values.Where(job => job.Lode != null).Select(job => job.Lode[job.Cell]).ToHashSet();

	public override Progress Work(Worker worker)
	{
		int id = worker.Persona.Id;
		if (!jobs.TryGetValue(id, out Job job))
			jobs[id] = job = new Job();
		if (job.Stows || Suits(worker.Persona) == 0)
		{
			Progress there = worker.Stow();
			if (there != Progress.Done)
				return there;
			job.Stows = false;
			if (Suits(worker.Persona) > 0 && Lodes.Next(Taken) != null)
				return Progress.GoesOn;
			jobs.Remove(id);
			return jobs.Count == 0 && Lodes.Next(Taken) == null ? Progress.Done : Progress.Waits;
		}
		if (job.Lode == null)
		{
			if (worker.Bag.Items.Where(item => !Bag.IsGear(item)).Sum(item => item.stack) > FullBag || Lodes.Next(Taken) is not { } next)
			{
				job.Stows = true;
				return Progress.GoesOn;
			}
			(job.Lode, job.Cell, job.What, job.Time) = (next.Lode, next.Cell, next.What, 0);
		}
		Point at = job.Lode[job.Cell];
		if (++job.Time > GiveUp)
		{
			Lodes.GiveUp(job.Lode);
			job.Lode = null;
			return Progress.GoesOn;
		}
		int needs = job.What switch { Step.Fill => ItemID.StoneBlock, Step.Seed when !job.Lode.HasSeed => job.Lode.Ore, _ => 0 };
		if (needs != 0 && worker.Bag.Count(needs) == 0)
		{
			Progress there = worker.Fetch(needs, needs == ItemID.StoneBlock ? AtOnce : 1);
			if (there == Progress.Waits)
				jobs.Remove(id);
			job.Time = 0; // The way to the storehouse does not count.
			return there == Progress.Waits ? there : Progress.GoesOn;
		}
		if (!worker.Reach(at))
			return Progress.GoesOn;
		if (job.What == Step.Dig)
		{
			switch (worker.Dig(at, Slowness))
			{
				case Progress.GoesOn:
					return Progress.GoesOn;
				case Progress.Impossible:
					Lodes.GiveUp(job.Lode);
					break;
				default:
					job.Lode.SetFilled(job.Cell, false);
					break;
			}
		}
		else if (!worker.Put(needs == 0 ? job.Lode.Ore : needs, at))
			return Progress.GoesOn;
		else
			Finish(job.Lode, job.Cell, job.What, item => worker.Bag.Take(item, 1));
		job.Lode = null;
		return Progress.GoesOn;
	}

	private static void Finish(Lode lode, int cell, Step what, Action<int> pay)
	{
		if (what == Step.Fill)
			pay(ItemID.StoneBlock);
		else if (lode.HasSeed)
			lode.HasSeed = false;
		else
			pay(lode.Ore);
		lode.Put(cell, what == Step.Fill ? TileID.Stone : ContentSamples.ItemsByType[lode.Ore].createTile);
	}

	public override Progress WorkUnseen(Persona who)
	{
		if (Suits(who) == 0)
			return Progress.Waits;
		if ((Age + who.Id) % Unseen != 0)
			return Progress.GoesOn;
		if (Lodes.Next(Taken) is not var (lode, cell, what))
			return Progress.Done;
		var store = Place.Get<Storehouse>();
		if (what == Step.Dig)
		{
			var got = new Bag();
			Hands.Catch(got, null, () => WorldGen.KillTile(lode[cell].X, lode[cell].Y));
			foreach (Item item in got.Items)
				store.Put(item);
			if (Main.tile[lode[cell].X, lode[cell].Y].HasTile) // Something holds it.
				Lodes.GiveUp(lode);
			else
				lode.SetFilled(cell, false);
			Worker.Tell(lode[cell]);
			return Progress.GoesOn;
		}
		int needs = what == Step.Fill ? ItemID.StoneBlock : lode.HasSeed ? 0 : lode.Ore;
		if (needs != 0 && !store.TakeOrMake(needs, 1, who))
			return Progress.Waits;
		Finish(lode, cell, what, _ => { });
		return Progress.GoesOn;
	}
}
