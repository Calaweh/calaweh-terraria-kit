using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>
/// The trees and planter boxes of a place. A felled tree gets a new sapling, and grown ones are felled when wood is needed.
/// Herbs are sown in planter boxes and picked when they bloom, so that they give new seeds. What a player has put there is left alone.
/// Only where the world is calculated.
/// </summary>
public class Garden : PlaceData
{
	private const int LookEvery = 15; // Seconds.
	private const int TreeGrows = 900, HerbGrows = 500; // Seconds on average for a step. A day has 1440. The game itself may be faster.
	private const int TreesPerCutter = 6, TreeRoom = 4, TreeHeight = 16, FromSpots = 3; // Tiles.
	private const int MostTrees = 60, EnoughWood = 150, EnoughHerbs = 12; // They pick for themselves, not to sell.

	/// <summary>Of each herb in the order in which the game counts them.</summary>
	private static readonly int[] seeds = { ItemID.DaybloomSeeds, ItemID.MoonglowSeeds, ItemID.BlinkrootSeeds, ItemID.DeathweedSeeds, ItemID.WaterleafSeeds, ItemID.FireblossomSeeds, ItemID.ShiverthornSeeds };

	private readonly List<Point> trees = new(); // The ground below each.
	private readonly List<Point> boxes = new();
	private int time;
	private bool hasLooked;

	/// <summary>Where trees belong: the ground on which they stand.</summary>
	public IReadOnlyList<Point> Trees => trees;

	/// <summary>All planter boxes that are not from players.</summary>
	public IReadOnlyList<Point> Boxes => boxes;

	private static readonly int[] herbs = { ItemID.Daybloom, ItemID.Moonglow, ItemID.Blinkroot, ItemID.Deathweed, ItemID.Waterleaf, ItemID.Fireblossom, ItemID.Shiverthorn };

	/// <summary>The storehouse has so many of this herb that the next one can go on blooming.</summary>
	private bool HasEnough(Tile herb) => Place.Get<Storehouse>().Count(herbs[Math.Clamp(herb.TileFrameX / 18, 0, herbs.Length - 1)]) >= EnoughHerbs;

	public static int SeedOf(int herb) => herb >= 0 && herb < seeds.Length ? seeds[herb] : 0;
	public static int HerbOf(int seed) => Array.IndexOf(seeds, seed);
	public static bool IsSeed(Item item) => HerbOf(item.type) >= 0;

	public static bool IsTree(Point ground) => Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile && TileID.Sets.IsATreeTrunk[tile.TileType];
	private static bool IsSapling(Point ground) => Main.tile[ground.X, ground.Y - 1] is { HasTile: true } tile && TileID.Sets.CommonSapling[tile.TileType];
	private static bool IsHerb(Tile tile) => tile.HasTile && tile.TileType is TileID.ImmatureHerbs or TileID.MatureHerbs or TileID.BloomingHerbs;

	private bool IsOurs(Point tile) => !Place.Get<Ground>().IsFromPlayer(tile.X, tile.Y);

	/// <summary>A tree belongs here from now on.</summary>
	public void AddTree(Point ground)
	{
		if (trees.Count < MostTrees && !trees.Contains(ground))
			trees.Add(ground);
	}

	/// <summary>The next thing to do for a gardener, or null.</summary>
	/// <param name="has">Whether there is some of this item.</param>
	internal (Point At, Chore What, int Item)? Next(Point here, Predicate<int> has, ISet<Point> taken)
	{
		(Point, Chore, int)? best = null;
		int least = int.MaxValue;
		foreach (Point box in boxes)
		{
			var above = new Point(box.X, box.Y - 1);
			Tile tile = Main.tile[above.X, above.Y];
			if (IsHerb(tile))
			{
				if (IsOurs(above) && IsRipe(above) && !HasEnough(tile))
					Offer(box, Chore.Pick, 0);
			}
			else if (!tile.HasTile)
			{
				int seed = SeedFor(box);
				if (has(seed)) // Every box gets only its own herb.
					Offer(box, Chore.Sow, seed);
			}
		}
		if (has(ItemID.Acorn))
		{
			foreach (Point tree in trees)
			{
				if (CanPlant(tree))
					Offer(tree, Chore.Plant, ItemID.Acorn);
			}
		}
		return best;

		void Offer(Point at, Chore what, int item)
		{
			int far = Math.Abs(at.X - here.X) + 2 * Math.Abs(at.Y - here.Y);
			if (far < least && !taken.Contains(at))
				(best, least) = ((at, what, item), far);
		}
	}

	/// <summary>The planter boxes that the Dryad sells, each with its herb.</summary>
	private static readonly (int Box, int Seed)[] kinds =
	{
		(ItemID.DayBloomPlanterBox, ItemID.DaybloomSeeds), (ItemID.MoonglowPlanterBox, ItemID.MoonglowSeeds), (ItemID.BlinkrootPlanterBox, ItemID.BlinkrootSeeds), (ItemID.CorruptPlanterBox, ItemID.DeathweedSeeds),
		(ItemID.CrimsonPlanterBox, ItemID.DeathweedSeeds), (ItemID.WaterleafPlanterBox, ItemID.WaterleafSeeds), (ItemID.FireBlossomPlanterBox, ItemID.FireblossomSeeds), (ItemID.ShiverthornPlanterBox, ItemID.ShiverthornSeeds),
	};

	/// <summary>The seed of the herb that belongs into this box.</summary>
	public static int SeedFor(Point box)
	{
		int style = Main.tile[box.X, box.Y].TileFrameY / 18;
		foreach ((int item, int seed) in kinds)
		{
			if (ContentSamples.ItemsByType[item].placeStyle == style)
				return seed;
		}
		return seeds[0];
	}

	private static bool IsRipe(Point herb)
	{
		Tile tile = Main.tile[herb.X, herb.Y];
		return tile.TileType == TileID.BloomingHerbs || tile.TileType == TileID.MatureHerbs && WorldGen.IsHarvestableHerbWithSeed(tile.TileType, tile.TileFrameX / 18);
	}

	internal bool CanPlant(Point ground)
	{
		if (IsTree(ground) || IsSapling(ground) || !Main.tile[ground.X, ground.Y].HasUnactuatedTile || !TileID.Sets.Grass[Main.tile[ground.X, ground.Y].TileType] && !TileID.Sets.Snow[Main.tile[ground.X, ground.Y].TileType] && !TileID.Sets.Conversion.Sand[Main.tile[ground.X, ground.Y].TileType])
			return false;
		for (int y = ground.Y - 2; y < ground.Y; y++)
		{
			if (Main.tile[ground.X, y] is { HasTile: true } tile && (!Main.tileCut[tile.TileType] || !IsOurs(new Point(ground.X, y))))
				return false;
		}
		return true;
	}

	/// <summary>Changes the world after somebody has done the work.</summary>
	/// <returns>False when it is not possible here.</returns>
	internal bool Do(Point at, Chore what, int item, Bag bag, Action<Item> full)
	{
		var above = new Point(at.X, at.Y - 1);
		switch (what)
		{
			case Chore.Pick:
				Hands.Catch(bag, full, () => WorldGen.KillTile(above.X, above.Y));
				break;
			case Chore.Sow:
				WorldGen.PlaceTile(above.X, above.Y, TileID.ImmatureHerbs, true, style: HerbOf(item));
				break;
			case Chore.Plant:
				for (int y = at.Y - 2; y < at.Y; y++)
				{
					if (Main.tile[at.X, y].HasTile)
						WorldGen.KillTile(at.X, y, noItem: true); // Only grass and flowers.
				}
				WorldGen.PlaceTile(above.X, above.Y, TileID.Saplings, true);
				break;
		}
		Worker.Tell(new Point(above.X, above.Y - 1), 1, 3);
		return what == Chore.Pick ? !IsHerb(Main.tile[above.X, above.Y]) : what == Chore.Sow ? IsHerb(Main.tile[above.X, above.Y]) : IsSapling(at);
	}

	public override void UpdateSecond()
	{
		if (Place.Get<Population>().All.Count == 0)
			return;
		Grow();
		if (++time % (Place.Get<Population>().IsShown ? LookEvery : LookEvery * 4) != 0 || !Place.State.IsNormal)
			return;
		Look();
		PlanTrees();
		var store = Place.Get<Storehouse>();
		var board = Place.Get<Board>();
		Dictionary<int, int> stock = store.Stock();
		if (!board.All.Any(order => order is Tend { Only: null }) && Next(Place.Area.Center, stock.ContainsKey, new HashSet<Point>()) != null)
			board.Post(new Tend());
		// Somebody still has the only seeds in the bag, for example because the work was interrupted. Nobody else can sow them, whatever else there is to do.
		if (!board.All.Any(order => order is Tend { Only: not null }))
		{
			int[] missing = boxes.Where(box => !Main.tile[box.X, box.Y - 1].HasTile).Select(SeedFor).Where(seed => !stock.ContainsKey(seed)).ToArray();
			if (missing.Length > 0 && Place.Get<Population>().All.FirstOrDefault(who => who.Down == 0 && missing.Any(seed => who.Bag.Count(seed) > 0)) is { } owner)
				board.Post(new Tend { Only = owner.Id });
		}
		int grown = trees.Count(IsTree);
		// Most of the wood stays as it is.
		if (grown > trees.Count * 2 / 3 && grown > 2 && store.Count(item => Crafts.AreAlike(item.type, ItemID.Wood)) < EnoughWood && !board.All.Any(order => order is Thin))
			board.Post(new Thin());
	}

	/// <summary>One more tree for those who live from them, when there are few: on grass, with room for it, near the people.</summary>
	private void PlanTrees()
	{
		if (!hasLooked || trees.Count >= TreesPerCutter * Place.Get<Population>().All.Count(who => who.Job.Fells))
			return;
		for (int tries = 0; tries < 40; tries++)
		{
			int x = Main.rand.Next(Place.Area.Left, Place.Area.Right);
			if (!WorldGen.InWorld(x, Place.Area.Top, 20) || Resident.GroundAt(new Point(x, Main.rand.Next(Place.Area.Top, Place.Area.Bottom))) is not Point ground || !HasRoom(ground))
				continue;
			AddTree(ground);
			return;
		}
	}

	private bool HasRoom(Point ground)
	{
		if (!CanPlant(ground) || !Ground.IsNatural(Main.tile[ground.X, ground.Y].TileType) || trees.Any(tree => Math.Abs(tree.X - ground.X) < TreeRoom) || Place.Spots.Any(spot => Math.Abs(spot.Tile.X - ground.X) < FromSpots && Math.Abs(spot.Tile.Y - ground.Y) < TreeHeight))
			return false;
		for (int x = ground.X - 2; x <= ground.X + 2; x++)
		{
			for (int y = ground.Y - TreeHeight; y < ground.Y - 1; y++)
			{
				if (Main.tile[x, y].HasTile && !Main.tileCut[Main.tile[x, y].TileType] || Main.wallHouse[Main.tile[x, y].WallType])
					return false;
			}
		}
		return true;
	}

	/// <summary>Finds the trees and boxes of the place. Trees are remembered, also when they are gone.</summary>
	public void Look()
	{
		boxes.Clear();
		for (int x = Math.Max(12, Place.Area.Left); x < Math.Min(Main.maxTilesX - 12, Place.Area.Right); x++)
		{
			for (int y = Math.Max(12, Place.Area.Top); y < Math.Min(Main.maxTilesY - 12, Place.Area.Bottom); y++)
			{
				Tile tile = Main.tile[x, y];
				if (!tile.HasTile)
					continue;
				if (tile.TileType == TileID.PlanterBox && IsOurs(new Point(x, y)))
					boxes.Add(new Point(x, y));
				else if (!hasLooked && TileID.Sets.IsATreeTrunk[tile.TileType] && WorldGen.SolidTile(x, y + 1) && !Main.tile[x, y + 1].TopSlope && Main.tile[x, y - 1].HasTile && TileID.Sets.IsATreeTrunk[Main.tile[x, y - 1].TileType])
					AddTree(new Point(x, y + 1));
			}
		}
		hasLooked = true;
	}

	/// <summary>Some worlds do not let plants grow by themselves, so the place helps a little.</summary>
	private void Grow()
	{
		foreach (Point tree in trees)
		{
			if (IsSapling(tree) && Main.rand.NextBool(TreeGrows) && WorldGen.AttemptToGrowTreeFromSapling(tree.X, tree.Y - 1, tree.Y > Main.worldSurface))
				Worker.Tell(new Point(tree.X - 2, tree.Y - 22), 5, 24);
		}
		foreach (Point box in boxes)
		{
			Tile herb = Main.tile[box.X, box.Y - 1];
			if (!IsHerb(herb) || herb.TileType == TileID.BloomingHerbs || !Main.rand.NextBool(HerbGrows))
				continue;
			herb.TileType = herb.TileType == TileID.ImmatureHerbs ? TileID.MatureHerbs : TileID.BloomingHerbs;
			Worker.Tell(new Point(box.X, box.Y - 1));
		}
	}

	public override void Save(TagCompound tag)
	{
		tag["looked"] = hasLooked;
		tag["trees"] = trees.Select(tree => tree.ToVector2()).ToList();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		hasLooked = tag.GetBool("looked");
		trees.Clear();
		trees.AddRange(tag.GetList<Vector2>("trees").Select(tree => tree.ToPoint()));
	}
}

public enum Chore { Pick, Sow, Plant }

/// <summary>Sows and picks herbs, and plants saplings where trees were.</summary>
public class Tend : Order
{
	private const int AtOnce = 8;

	private readonly Dictionary<int, (Point At, Chore What, int Item)> jobs = new(); // By person.
	private readonly HashSet<Point> bad = new();

	public override int MostWorkers => 2;
	/// <summary>The person who has the seeds. After a while the order is open to all, so that it does not stay for ever.</summary>
	public int? Only { get; init; }

	public override float Suits(Persona who) => Only == who.Id ? 2 : Only != null && Age <= 120 ? 0 : who.Job.Gardens ? 2 : Age > 120 ? 0.8f : 0;

	private HashSet<Point> Taken => jobs.Values.Select(job => job.At).Concat(bad).ToHashSet();

	public override Progress Work(Worker worker)
	{
		int id = worker.Persona.Id;
		var garden = Place.Get<Garden>();
		if (!jobs.TryGetValue(id, out var job))
		{
			Dictionary<int, int> stock = worker.Store.Stock();
			if (garden.Next(worker.NPC.Center.ToTileCoordinates(), item => worker.Bag.Count(item) > 0 || stock.ContainsKey(item), Taken) is not { } next)
				return worker.Stow();
			jobs[id] = job = next;
		}
		if (job.Item != 0 && worker.Bag.Count(job.Item) == 0)
		{
			Progress there = worker.Fetch(job.Item, AtOnce);
			if (there == Progress.Waits)
				jobs.Remove(id);
			return Progress.GoesOn;
		}
		if (!worker.Reach(new Point(job.At.X, job.At.Y - 1)) || !worker.Put(job.Item, job.At))
			return Progress.GoesOn;
		if (!garden.Do(job.At, job.What, job.Item, worker.Bag, item => worker.Store.Put(item)))
			bad.Add(job.At);
		else if (job.Item != 0)
			worker.Bag.Take(job.Item, 1);
		jobs.Remove(id);
		return Progress.GoesOn;
	}

	public override Progress WorkUnseen(Persona who)
	{
		var garden = Place.Get<Garden>();
		var store = Place.Get<Storehouse>();
		Dictionary<int, int> stock = store.Stock();
		if (garden.Next(Place.Area.Center, stock.ContainsKey, Taken) is not var (at, what, item))
			return Progress.Done;
		if (!garden.Do(at, what, item, who.Bag, left => store.Put(left)))
			bad.Add(at);
		else if (item != 0)
			store.Take(item, 1);
		return Progress.GoesOn;
	}
}

/// <summary>Fells one grown tree of the place when there is little wood, and plants a new one there.</summary>
public class Thin : Order
{
	private const int UnseenTime = 40; // Seconds.

	private Point? tree;
	private int time;

	public override float Suits(Persona who) => who.Bag.Best(item => item.axe) == null ? 0 : who.Job.Fells ? 2 : who.Job.Gardens ? 1 : 1.5f;

	public override Progress Work(Worker worker)
	{
		var garden = Place.Get<Garden>();
		tree ??= garden.Trees.Where(Garden.IsTree).OrderBy(at => Math.Abs(at.X - worker.NPC.Center.X / 16)).Select(at => (Point?)at).FirstOrDefault();
		if (tree is not Point ground)
			return Progress.Impossible;
		if (!Garden.IsTree(ground))
		{
			if (worker.Bag.Count(ItemID.Acorn) == 0 || !garden.CanPlant(ground))
				return worker.Stow();
			if (worker.Reach(new Point(ground.X, ground.Y - 1)) && worker.Put(ItemID.Acorn, ground))
			{
				worker.Bag.Take(ItemID.Acorn, 1);
				garden.Do(ground, Chore.Plant, ItemID.Acorn, worker.Bag, item => worker.Store.Put(item));
			}
			return Progress.GoesOn;
		}
		var trunk = new Point(ground.X, ground.Y - 1);
		if (worker.Reach(trunk) && worker.Fell(trunk) == Progress.Impossible)
			return Progress.Impossible;
		return Progress.GoesOn;
	}

	public override Progress WorkUnseen(Persona who)
	{
		var store = Place.Get<Storehouse>();
		Point? found = Place.Get<Garden>().Trees.Where(Garden.IsTree).Select(at => (Point?)at).FirstOrDefault();
		if (found is not Point ground)
			return Progress.Impossible;
		if (++time < UnseenTime)
			return Progress.GoesOn;
		var trunk = new Point(ground.X, ground.Y - 1);
		int blows = 100 * Worker.Patience / Math.Max(1, (int)(who.Bag.Best(item => item.axe)?.axe * 1.2f ?? 100));
		store.Put(Hands.WoodOf(trunk), blows);
		Hands.Catch(who.Bag, left => store.Put(left), () => WorldGen.KillTile(trunk.X, trunk.Y));
		var garden = Place.Get<Garden>();
		if (garden.CanPlant(ground))
			garden.Do(ground, Chore.Plant, ItemID.Acorn, who.Bag, left => store.Put(left));
		store.Put(ItemID.Acorn, 1);
		Worker.Tell(new Point(ground.X - 2, ground.Y - 22), 5, 24);
		return Progress.Done;
	}
}
