using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>
/// What stands at a place and has to stay as it is. After an attack or an explosion it finds out what is missing, and posts the work for it.
/// The first time it looks at everything that is not natural. What players put there is never touched. Only where the world is calculated.
/// </summary>
public class Buildings : PlaceData
{
	public override bool NeedsGround => true;

	private const int LookEvery = 10; // Seconds.
	private const int MostParts = 200_000;

	private readonly List<(Blueprint Plan, Point At)> all = new();
	private int time;
	private bool hasLooked;

	public IReadOnlyList<(Blueprint Plan, Point At)> All => all;

	/// <summary>Plans that players of this world have marked, and that people may build.</summary>
	public List<Blueprint> Library { get; } = new();

	/// <summary>From now on the people keep this in repair.</summary>
	public void Remember(Blueprint plan, Point at) => all.Add((plan, at));

	internal void LookOnce()
	{
		if (!hasLooked)
			RememberAll();
	}

	/// <summary>Remembers everything that stands here now.</summary>
	public void RememberAll()
	{
		all.Clear();
		hasLooked = true;
		if ((long)Place.Area.Width * Place.Area.Height > MostParts)
			return;
		Blueprint plan = Blueprint.Take(Place.Area, clears: false);
		var players = Place.Get<Ground>();
		for (int x = 0; x < plan.Width; x++)
		{
			for (int y = 0; y < plan.Height; y++)
			{
				if (players.IsFromPlayer(Place.Area.X + x, Place.Area.Y + y))
					plan[x, y] = new Part();
			}
		}
		if (plan.Count > 0)
			all.Add((plan, Place.Area.Location));
	}

	/// <summary>Somebody wants it different from now on: a wall of another kind, or nothing at all. Otherwise the people would repair it.</summary>
	/// <param name="change">Gets the tile in the world and what was planned there.</param>
	public void Change(Rectangle area, Func<Point, Part, Part> change)
	{
		foreach ((Blueprint plan, Point at) in all)
			plan.Change(area, at, change);
		Place.Get<Layouts.Layout>().Change(area, change);
	}

	/// <summary>How many parts are not as they should be.</summary>
	public int CountMissing() => all.Sum(one => CountMissing(one.Plan, one.At, Place.Get<Ground>()));

	/// <param name="except">What players have put there does not count.</param>
	public static int CountMissing(Blueprint plan, Point at, Ground except = null)
	{
		int count = 0;
		for (int x = 0; x < plan.Width; x++)
		{
			for (int y = 0; y < plan.Height; y++)
			{
				count += (plan.IsRight(x, y, at, false) || except?.IsFromPlayer(at.X + x, at.Y + y) == true ? 0 : 1) + (plan.IsRight(x, y, at, true) ? 0 : 1);
			}
		}
		return count;
	}

	public override void UpdateSecond()
	{
		if (++time % (Place.Get<Population>().IsShown ? LookEvery : LookEvery * 4) != 0 || !PlaceKitConfig.Rules.PeopleRepair || Place.Get<Population>().All.Count == 0 || Place.State.IsDangerous)
			return;
		LookOnce();
		var board = Place.Get<Board>();
		foreach ((Blueprint plan, Point at) in all)
		{
			if (CountMissing(plan, at, Place.Get<Ground>()) > 0 && !board.All.Any(order => order is Build build && build.At == at))
				board.Post(new Build { Plan = plan, At = at, IsRepair = true });
		}
	}

	public override void Save(TagCompound tag)
	{
		tag["looked"] = hasLooked;
		(tag["plans"], tag["places"]) = (all.Select(one => one.Plan.Save()).ToList(), all.Select(one => one.At.ToVector2()).ToList());
		if (Library.Count > 0)
			tag["library"] = Library.Select(plan => plan.Save()).ToList();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		all.Clear();
		Library.Clear();
		hasLooked = tag.GetBool("looked");
		all.AddRange(tag.GetList<TagCompound>("plans").Zip(tag.GetList<Vector2>("places"), (plan, at) => (Blueprint.Load(plan), at.ToPoint())));
		Library.AddRange(tag.GetList<TagCompound>("library").Select(Blueprint.Load));
	}

	/// <summary>A flat piece of ground in the place where this plan fits, or null.</summary>
	public Point? FindSite(Blueprint plan)
	{
		Point middle = Place.SpotsOf("square").Select(spot => (Point?)spot.Tile).FirstOrDefault() ?? Place.Area.Center;
		for (int i = 0; i < Place.Area.Width * 2; i++)
		{
			int left = middle.X + (i % 2 == 0 ? i / 2 : -i / 2) - plan.Width / 2;
			if (left < Place.Area.Left || left + plan.Width > Place.Area.Right)
				continue;
			if (Resident.GroundAt(new Point(left + plan.Width / 2, middle.Y - 6)) is not Point ground || !IsSite(plan, left, ground.Y))
				continue;
			return new Point(left, ground.Y - plan.Ground);
		}
		return null;
	}

	private bool IsSite(Blueprint plan, int left, int ground)
	{
		var area = new Rectangle(left, ground - plan.Ground, plan.Width, plan.Ground);
		if (Place.Spots.Any(spot => new Rectangle(area.X - 1, area.Y, area.Width + 2, area.Height + 1).Contains(spot.Tile)) || Place.Get<Board>().All.Any(order => order is Build build && build.Area.Intersects(area)))
			return false;
		for (int x = left; x < left + plan.Width; x++)
		{
			for (int y = area.Top; y < ground + 2; y++)
			{
				Tile tile = Main.tile[x, y];
				bool isSolid = tile.HasTile && Main.tileSolid[tile.TileType];
				if (y >= ground ? !isSolid || !Ground.IsNatural(tile.TileType) : isSolid || tile.HasTile && !Ground.IsNatural(tile.TileType) || !Ground.IsNaturalWall(tile.WallType) || Place.Get<Ground>().IsFromPlayer(x, y))
					return false;
			}
		}
		return true;
	}
}

/// <summary>
/// Puts up a building or repairs it, one part after the other: first what is in the way, then what holds the rest, walls, floors, and furniture in the end.
/// The material comes out of the bag, and before that from the storehouse.
/// </summary>
public class Build : Order
{
	private const int Few = 3, Many = 10, PartsEach = 25; // Workers, and parts for each of them.
	private const int AtOnce = 40; // Pieces of one material to carry.
	private const int LookAll = 120; // Updates between two looks at the whole plan.
	private const int Look = 6; // Updates between two looks for the next part.

	private static readonly Point[] sides = { new(0, 1), new(-1, 0), new(1, 0), new(0, -1) };

	private readonly Dictionary<int, (int X, int Y, bool Wall)> jobs = new(); // By person.
	private readonly Dictionary<int, (int Item, int Count)> fetching = new();
	private readonly HashSet<int> none = new(); // Materials that are not there.
	private readonly HashSet<(int, int)> skipped = new();
	private readonly List<(int X, int Y, bool Wall)> left = new(); // What was wrong at the last look.
	private uint looked;
	private int all;

	public Blueprint Plan { get; set; }

	/// <summary>Where its upper left corner goes.</summary>
	public Point At { get; set; }
	public bool IsRepair { get; set; }

	/// <summary>Belongs to the <see cref="Layouts.Layout"/> of the place.</summary>
	public bool IsLayout { get; set; }

	/// <summary>Something that players ordered or a growing place wants. Its beds and other spots then belong to the place.</summary>
	public bool AddsSpots { get; set; }

	public Rectangle Area => new(At.X, At.Y, Plan.Width, Plan.Height);

	/// <summary>Only background walls, behind whatever stands there. Other walls are exchanged.</summary>
	/// <param name="area">In tiles.</param>
	public static Build Walls(Rectangle area, int wall)
	{
		var plan = new Blueprint(area.Width, area.Height);
		for (int i = 0; i < area.Width * area.Height; i++)
			plan[i % area.Width, i / area.Width].Wall = wall;
		return new Build { Plan = plan, At = area.Location, IsWish = true };
	}

	/// <summary>Changes what was there before, so the plans of the place change too.</summary>
	public bool IsWish { get; init; }

	public override void OnPosted()
	{
		if (!IsWish)
			return;
		Place.Get<Buildings>().Change(Area, (tile, old) =>
		{
			Part mine = Plan[tile.X - At.X, tile.Y - At.Y];
			if (mine.Wall >= 0)
				(old.Wall, old.WallPaint) = (mine.Wall, mine.WallPaint);
			return old;
		});
	}

	public override int MostWorkers => Math.Clamp(left.Count / PartsEach, Few, Many);
	public override float Suits(Persona who) => who.Job.Builds ? 2 : Age > 90 ? 0.9f : 0;
	public override float DonePart => all == 0 ? 0 : 1 - Wrong / (float)Math.Max(all, Wrong);

	private int Wrong => Buildings.CountMissing(Plan, At, Place.Get<Ground>());

	public override Progress Work(Worker worker)
	{
		int id = worker.Persona.Id;
		if (all == 0)
			all = Math.Max(1, Wrong);
		if (fetching.TryGetValue(id, out var wanted))
		{
			Progress there = worker.Fetch(wanted.Item, wanted.Count);
			if (there == Progress.GoesOn)
				return there;
			fetching.Remove(id);
			if (there == Progress.Waits)
			{
				none.Add(wanted.Item);
				Missing = wanted.Item;
			}
			return Progress.GoesOn;
		}
		if (!jobs.TryGetValue(id, out var job))
		{
			if ((Main.GameUpdateCount + (uint)id) % Look != 0)
				return Progress.GoesOn;
			if (Next(worker) is not { } next)
				return Finish(worker);
			jobs[id] = job = next;
		}
		var tile = new Point(At.X + job.X, At.Y + job.Y);
		if (Plan.IsRight(job.X, job.Y, At, job.Wall))
		{
			jobs.Remove(id);
			return Progress.GoesOn;
		}
		bool mustClear = !job.Wall && Main.tile[tile.X, tile.Y].HasTile && !Main.tileCut[Main.tile[tile.X, tile.Y].TileType];
		int item = mustClear ? 0 : Plan.ItemFor(job.X, job.Y, job.Wall);
		int mine = item == 0 ? 0 : worker.Bag.Items.Where(one => Crafts.AreAlike(one.type, item)).Select(one => one.type).FirstOrDefault();
		if (item != 0 && mine == 0)
		{
			jobs.Remove(id);
			fetching[id] = (item, AtOnceFor(item)); // Counts the whole plan, so only once.
			return Progress.GoesOn;
		}
		if (!worker.Reach(tile))
			return Progress.GoesOn;
		if (mustClear)
		{
			if (Clear(worker, tile) != Progress.GoesOn)
				jobs.Remove(id);
			return Progress.GoesOn;
		}
		if (!job.Wall && IsSolid(job.X, job.Y) && Worker.IsOccupied(tile))
		{
			skipped.Add((job.X, job.Y));
			jobs.Remove(id);
			return Progress.GoesOn;
		}
		if (!worker.Put(item, tile))
			return Progress.GoesOn;
		if (mine != 0)
			worker.Bag.Take(mine, 1);
		if (job.Wall && Main.tile[tile.X, tile.Y].WallType > 0)
			worker.Bag.Add(Crafts.ItemOfWall(Main.tile[tile.X, tile.Y].WallType));
		Plan.Build(job.X, job.Y, At, job.Wall);
		jobs.Remove(id);
		return Progress.GoesOn;
	}

	private int AtOnceFor(int item) => Math.Clamp(Plan.Needs(At).Where(need => Crafts.AreAlike(need.Key, item)).Sum(need => need.Value), 1, AtOnce);

	private Progress Clear(Worker worker, Point tile)
	{
		if (!Ground.MayDig(Place, tile.X, tile.Y) && !(IsRepair && !Place.Get<Ground>().IsFromPlayer(tile.X, tile.Y) && !Main.tileContainer[Main.tile[tile.X, tile.Y].TileType]))
		{
			skipped.Add((tile.X - At.X, tile.Y - At.Y));
			return Progress.Impossible;
		}
		Progress progress = worker.Dig(tile);
		if (progress == Progress.Impossible)
			skipped.Add((tile.X - At.X, tile.Y - At.Y));
		return progress;
	}

	private bool IsSolid(int x, int y) => Plan[x, y].Tile >= 0 && Main.tileSolid[Plan[x, y].Tile] && !Main.tileSolidTop[Plan[x, y].Tile];

	private Progress Finish(Worker worker)
	{
		if (none.Count > 0 || skipped.Count > 0) // Others may bring it in the meantime.
		{
			none.Clear();
			skipped.Clear();
			return worker.Stow() == Progress.GoesOn ? Progress.GoesOn : Progress.Waits;
		}
		if (jobs.Count > 0 || fetching.Count > 0)
			return Progress.GoesOn;
		return worker.Stow() == Progress.GoesOn ? Progress.GoesOn : Progress.Done;
	}

	/// <summary>The order in which things are done. Smaller is earlier.</summary>
	private int StageOf(int x, int y, bool wall)
	{
		Part part = Plan[x, y];
		if (wall)
			return 2;
		if (part.Tile == Part.Empty || Main.tile[At.X + x, At.Y + y].HasTile && !Plan.IsRight(x, y, At, false))
			return 0;
		return IsSolid(x, y) && !part.IsObject ? 1 : part.IsObject ? 4 : 3;
	}

	private bool IsHeld(int x, int y, bool wall)
	{
		if (!wall && Main.tile[At.X + x, At.Y + y].WallType > 0)
			return true;
		foreach (Point side in sides)
		{
			Tile tile = Main.tile[At.X + x + side.X, At.Y + y + side.Y];
			if (tile.HasTile && (Main.tileSolid[tile.TileType] || tile.TileType == TileID.WoodenBeam || Main.tileRope[tile.TileType]) || tile.WallType > 0)
				return true;
		}
		return false;
	}

	private void LookAtAll()
	{
		looked = Main.GameUpdateCount;
		left.Clear();
		for (int i = 0; i < Plan.Width * Plan.Height * 2; i++)
		{
			(int x, int y, bool wall) = (i / 2 % Plan.Width, i / 2 / Plan.Width, i % 2 == 1);
			if (!Plan.IsRight(x, y, At, wall))
				left.Add((x, y, wall));
		}
		all = Math.Max(all, left.Count); // More can break while they work.
	}

	/// <summary>The best next part for this worker, or null when there is nothing that can be done now.</summary>
	private (int X, int Y, bool Wall)? Next(Worker worker)
	{
		(int, int, bool)? best = null;
		float least = float.MaxValue;
		Vector2 here = worker.NPC.Center / 16 - At.ToVector2();
		if (left.Count == 0 || Main.GameUpdateCount - looked > LookAll)
			LookAtAll();
		foreach ((int x, int y, bool wall) in left)
		{
			if (Plan.IsRight(x, y, At, wall) || skipped.Contains((x, y)) || jobs.ContainsValue((x, y, wall)))
				continue;
			if (!wall && Place.Get<Ground>().IsFromPlayer(At.X + x, At.Y + y))
				continue;
			int stage = StageOf(x, y, wall);
			if (stage == 4 && Plan.CornerOf(x, y) is Rectangle all)
			{
				if (all.X != x || all.Y != y || !IsFree(all))
					continue;
			}
			if (stage > 0 && !IsHeld(x, y, wall) || stage > 0 && IsOut(worker, Plan.ItemFor(x, y, wall)))
				continue;
			float price = stage * 60 - (stage == 1 ? y : 0) * 3 + Math.Abs(x - here.X) + Math.Abs(y - here.Y); // What is low comes first.
			if (stage > 0 && worker.Bag.Count(Plan.ItemFor(x, y, wall)) == 0)
				price += 25;
			if (price < least)
				(best, least) = ((x, y, wall), price);
		}
		return best;
	}

	/// <summary>None in the storehouse, and none in their own bag: what somebody still carries is used.</summary>
	private bool IsOut(Worker worker, int item) => none.Contains(item) && !worker.Bag.Items.Any(one => Crafts.AreAlike(one.type, item));

	private bool IsFree(Rectangle all)
	{
		for (int x = all.Left; x < all.Right; x++)
		{
			for (int y = all.Top; y < all.Bottom; y++)
			{
				if (Main.tile[At.X + x, At.Y + y].HasTile && !Main.tileCut[Main.tile[At.X + x, At.Y + y].TileType])
					return false;
			}
		}
		return true;
	}

	/// <summary>Without bodies: one part after the other, with the material straight from the storehouse.</summary>
	public override Progress WorkUnseen(Persona who)
	{
		var store = Place.Get<Storehouse>();
		(int X, int Y, bool Wall)? best = null;
		int first = int.MaxValue;
		for (int i = 0; i < Plan.Width * Plan.Height * 2; i++)
		{
			(int x, int y, bool wall) = (i / 2 % Plan.Width, i / 2 / Plan.Width, i % 2 == 1);
			if (Plan.IsRight(x, y, At, wall) || !wall && Place.Get<Ground>().IsFromPlayer(At.X + x, At.Y + y) || none.Contains(Plan.ItemFor(x, y, wall)))
				continue;
			int stage = StageOf(x, y, wall) * 1000 - y;
			if (stage < first)
				(best, first) = ((x, y, wall), stage);
		}
		if (best is not var (partX, partY, isWall))
		{
			bool isDone = none.Count == 0;
			none.Clear();
			return isDone ? Progress.Done : Progress.Waits;
		}
		if (!isWall && Main.tile[At.X + partX, At.Y + partY].HasTile)
		{
			if (Ground.MayDig(Place, At.X + partX, At.Y + partY) || IsRepair && !Main.tileContainer[Main.tile[At.X + partX, At.Y + partY].TileType])
				WorldGen.KillTile(At.X + partX, At.Y + partY, noItem: true);
			if (Main.tile[At.X + partX, At.Y + partY].HasTile)
				return Progress.Impossible;
			Worker.Tell(new Point(At.X + partX, At.Y + partY));
			return Progress.GoesOn;
		}
		int item = Plan.ItemFor(partX, partY, isWall);
		if (item != 0 && !store.TakeOrMake(item, 1))
		{
			none.Add(item);
			Missing = item;
			return Progress.GoesOn;
		}
		Plan.Build(partX, partY, At, isWall);
		return Progress.GoesOn;
	}

	public override void OnEnd(bool isDone)
	{
		if (!isDone || !AddsSpots)
			return;
		Place.Spots.AddRange(Plan.Spots.Select(spot => new Spot(spot.Kind, new Point(At.X + spot.Tile.X, At.Y + spot.Tile.Y))));
		Place.Get<Buildings>().Remember(Plan, At);
		Atlas.TellAgain(Place); // The new beds.
	}

	public override void Save(TagCompound tag)
		=> (tag["plan"], tag["at"], tag["repair"], tag["layout"], tag["adds"], tag["all"]) = (Plan.Save(), At.ToVector2(), IsRepair, IsLayout, AddsSpots, all);

	public override void Load(TagCompound tag)
		=> (Plan, At, IsRepair, IsLayout, AddsSpots, all) = (Blueprint.Load(tag.GetCompound("plan")), tag.Get<Vector2>("at").ToPoint(), tag.GetBool("repair"), tag.GetBool("layout"), tag.GetBool("adds"), tag.GetInt("all"));
}
