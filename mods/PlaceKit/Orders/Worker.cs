using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Core;
using PathKit.Game;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Orders;

/// <summary>
/// Somebody who does an <see cref="Order"/>, with the small steps that all work is made of: go there, take material, dig, put, bring back.
/// Each of them is called in every update until it says that it is done. Only where the world is calculated.
/// </summary>
public sealed class Worker(Resident body)
{
	internal const int Patience = 3; // Times slower than a player at a tree.
	private const float Arm = 6.2f * 16; // From the middle of the body.
	private const int DigPrice = 14, GiveUpPlace = 240, PutTime = 14, CloseWithin = 7;

	private readonly HashSet<Point> bad = new();
	private readonly List<(Point Where, int Type)> holes = new(); // On the way. They are closed again behind.
	private readonly List<Point> scaffold = new();
	private static readonly HashSet<Point> scaffolds = new(); // Of everybody.
	private Point? target, stand;
	private int wait, walking, idle;

	public Resident Body => body;
	public NPC NPC => body.NPC;
	public Persona Persona => body.Persona;
	public Place Place => body.Home;
	public Bag Bag => Persona.Bag;
	public Hands Hands { get; } = new();
	public Storehouse Store => Place.Get<Storehouse>();

	// Walking.

	/// <param name="feet">The ground to stand on.</param>
	/// <returns>True when they are there.</returns>
	public bool GoTo(Point feet, float near = 14)
	{
		Vector2 there = feet.ToWorldCoordinates(8, 0);
		if (Math.Abs(there.X - NPC.Center.X) < near && Math.Abs(there.Y - NPC.Bottom.Y) < 40 && !Walker.Of(NPC).IsClimbing)
		{
			walking = 0;
			body.GoTo(null);
			return true;
		}
		body.GoTo(feet);
		walking++;
		DigIfNeeded();
		return false;
	}

	/// <summary>Goes to a place from which the hands can touch this tile.</summary>
	public bool Reach(Point tile)
	{
		if (IsInReach(tile))
		{
			walking = 0;
			body.GoTo(null);
			return true;
		}
		if (target != tile)
		{
			(target, stand, walking) = (tile, FindStand(tile), 0);
			if (stand == null)
			{
				bool isBuried = IsBuried(tile);
				stand = isBuried ? null : BuildScaffold(tile);
				if (stand == null)
				{
					bad.Clear();
					stand = FindStand(tile) ?? (isBuried ? DigTowards(tile) : null);
				}
			}
		}
		else if (Walker.Of(NPC).IsBlocked && walking > GiveUpPlace) // Digging does not always help.
		{
			Walker.Of(NPC).Body = null;
			if (stand is Point was)
				GiveUp(was);
			target = null;
		}
		if (stand is not Point feet)
			return false;
		if (GoTo(feet) && !IsInReach(tile))
		{
			bad.Add(feet);
			target = null;
		}
		return false;
	}

	/// <summary>Whoever cannot get to one place does not get to the places beside it either.</summary>
	private void GiveUp(Point feet)
	{
		const int farthest = 20;
		bad.Add(feet);
		foreach (int side in new[] { -1, 1 })
		{
			for (int x = feet.X + side; Math.Abs(x - feet.X) < farthest && CanStand(x, feet.Y); x += side)
				bad.Add(new Point(x, feet.Y));
		}
	}

	public bool IsInReach(Point tile)
	{
		Vector2 away = tile.ToWorldCoordinates() - NPC.Center;
		return Math.Abs(away.X) < Arm && Math.Abs(away.Y) < Arm && (NPC.velocity.Y == 0 || NPC.oldVelocity.Y == 0) && !Walker.Of(NPC).IsClimbing && (Main.tile[tile.X, tile.Y].HasTile || !IsInBody(tile));
	}

	private bool IsInBody(Point tile) => NPC.Hitbox.Intersects(new Rectangle(tile.X * 16, tile.Y * 16, 16, 16));

	private Point? FindStand(Point tile)
	{
		Point here = NPC.Bottom.ToTileCoordinates();
		Point? best = null;
		int least = int.MaxValue;
		for (int x = tile.X - 5; x <= tile.X + 5; x++)
		{
			for (int feet = tile.Y - 4; feet <= tile.Y + 7; feet++)
			{
				if (x == tile.X && tile.Y >= feet - 3 && tile.Y < feet || !CanStand(x, feet) || bad.Contains(new Point(x, feet)))
					continue;
				int price = Math.Abs(x - here.X) + 3 * Math.Abs(feet - here.Y) + (Math.Abs(x - tile.X) < 2 ? 2 : 0);
				if (price < least)
					(best, least) = (new Point(x, feet), price);
			}
		}
		return best;
	}

	private bool IsBuried(Point tile) => Ground.MayDig(Atlas.At(tile.X, tile.Y) ?? Place, tile.X, tile.Y) && WorldGen.SolidTile(tile.X, tile.Y - 1);

	/// <summary>Nobody can stand near it, because it is deep in the ground.</summary>
	private Point DigTowards(Point tile)
	{
		Ground.StartDigging();
		Walker.Of(NPC).Body ??= Walker.BodyOf(NPC) with { Digs = DigPrice };
		return new Point(tile.X + (NPC.Center.X > tile.X * 16 ? 1 : -1), tile.Y + 1);
	}

	internal static bool CanStand(int x, int feet)
	{
		if (!WorldGen.InWorld(x, feet, 12) || !IsGround(x, feet))
			return false;
		for (int y = feet - 3; y < feet; y++)
		{
			if (WorldGen.SolidTile(x, y) && TileLoader.OpenDoorID(Main.tile[x, y]) < 0)
				return false;
		}
		return true;
	}

	private static bool IsGround(int x, int y) => Main.tile[x, y] is { HasUnactuatedTile: true } tile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]);

	/// <summary>Nobody can walk there: they dig a way, if that is allowed. At first they look for a way around it.</summary>
	private void DigIfNeeded()
	{
		Walker walker = Walker.Of(NPC);
		if (walker.Body == null)
		{
			if (!walker.IsBlocked || walking < 60 || !PlaceKitConfig.Rules.PeopleMayDig || Bag.Best(item => item.pick) == null)
				return;
			walker.Stop();
			walker.Body = Walker.BodyOf(NPC) with { Digs = DigPrice };
		}
		Ground.StartDigging();
		if (walker.InTheWay(NPC) is not Point wall)
			return;
		if (!Ground.MayDig(Place, wall.X, wall.Y))
		{
			walker.Stop();
			return;
		}
		int type = Main.tile[wall.X, wall.Y].TileType;
		if (Dig(wall) == Progress.Done && Place.Area.Contains(wall) && Persona.Order is not { ClosesWay: false })
			holes.Add((wall, type));
	}

	/// <summary>Whoever has come through closes the hole again, with what they took out of it.</summary>
	private void CloseHoles()
	{
		for (int i = holes.Count - 1; i >= 0; i--)
		{
			(Point hole, int type) = holes[i];
			if (Vector2.Distance(hole.ToWorldCoordinates(), NPC.Center) < CloseWithin * 16 || IsOccupied(hole))
				continue;
			holes.RemoveAt(i);
			int item = Crafts.ItemOfTile(TileID.Sets.Grass[type] ? TileID.Dirt : type, 0);
			if (Main.tile[hole.X, hole.Y].HasTile || item != 0 && Bag.Take(item, 1) == 0)
				continue;
			WorldGen.PlaceTile(hole.X, hole.Y, TileID.Sets.Grass[type] ? TileID.Dirt : type, true, true);
			Tell(hole);
		}
	}

	/// <summary>Somebody stands there.</summary>
	public static bool IsOccupied(Point tile)
	{
		var area = new Rectangle(tile.X * 16, tile.Y * 16, 16, 16);
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.Hitbox.Intersects(area))
				return true;
		}
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (!npc.noTileCollide && npc.Hitbox.Intersects(area))
				return true;
		}
		return false;
	}

	/// <summary>A rope with a small floor, where nothing else is high enough. It is taken away in the end.</summary>
	private Point? BuildScaffold(Point tile)
	{
		RemoveScaffold();
		for (int below = 2; below <= 5; below++) // Under a roof there is less room above the head.
		{
			foreach (int away in new[] { 3, -3, 4, -4, 2, -2, 5, -5, 0 })
			{
				int x = tile.X + away, top = tile.Y + below, ground = top;
				while (ground < tile.Y + 40 && !IsGround(x, ground))
					ground++;
				if (ground >= tile.Y + 40 || ground - top < 3 || !IsFree(x, top - (below == 2 ? 4 : 3), ground - 1))
					continue;
				for (int y = top; y < ground; y++)
					Add(x, y, TileID.Rope);
				Add(x - 1, top, TileID.Platforms);
				Add(x + 1, top, TileID.Platforms);
				return new Point(x, top);
			}
		}
		return null;

		void Add(int x, int y, int type)
		{
			WorldGen.PlaceTile(x, y, type, true, true);
			Tell(new Point(x, y));
			scaffold.Add(new Point(x, y));
			scaffolds.Add(new Point(x, y));
		}
	}

	private static bool IsFree(int x, int top, int bottom)
	{
		for (int column = x - 1; column <= x + 1; column++)
		{
			for (int y = top; y <= bottom; y++)
			{
				if (Main.tile[column, y].HasTile)
					return false;
			}
		}
		return true;
	}

	/// <summary>Somebody has put it there only for their work, and takes it away again.</summary>
	public static bool IsScaffold(Point tile) => scaffolds.Contains(tile);

	internal static void ForgetScaffolds() => scaffolds.Clear();

	public void RemoveScaffold()
	{
		foreach (Point part in scaffold)
		{
			if (Main.tile[part.X, part.Y] is { HasTile: true } tile && tile.TileType is TileID.Rope or TileID.Platforms)
				WorldGen.KillTile(part.X, part.Y, noItem: true);
			Tell(part);
			scaffolds.Remove(part);
		}
		scaffold.Clear();
	}

	// Working.

	/// <returns>True when a blow lands now.</returns>
	private bool Swing(Item tool, Point at, int slowness = 1)
	{
		idle = 0;
		int side = Math.Sign(at.X * 16 + 8 - NPC.Center.X);
		body.Use(tool.type, side == 0 ? NPC.direction : side);
		if (--wait > 0)
			return false;
		wait = Math.Max(8, tool.useTime + 2) * slowness;
		return true;
	}

	private static Progress Say(Blow blow) => blow switch { Blow.Gone => Progress.Done, Blow.TooHard => Progress.Impossible, _ => Progress.GoesOn };

	/// <summary>Digs one tile that is within reach, with the best pickaxe in the bag.</summary>
	/// <returns>Impossible when the pickaxe is too weak.</returns>
	public Progress Dig(Point tile) => Dig(tile, 1);

	/// <param name="slowness">So many times slower than a player.</param>
	public Progress Dig(Point tile, int slowness)
	{
		if (!Main.tile[tile.X, tile.Y].HasTile)
			return Progress.Done;
		if (Bag.Best(item => item.pick) is not Item tool)
			return Progress.Impossible;
		return Swing(tool, tile, slowness) ? Say(Hands.Dig(tile, tool, Bag)) : Progress.GoesOn;
	}

	/// <summary>Fells a tree at its lowest part: slower than a player, but some wood comes off with every blow.</summary>
	public Progress Fell(Point tile)
	{
		if (!Main.tile[tile.X, tile.Y].HasTile)
			return Progress.Done;
		if (Bag.Best(item => item.axe) is not Item tool)
			return Progress.Impossible;
		return Swing(tool, tile) ? Say(Hands.Fell(tile, tool, Bag, item => Store.Put(item), patience: Patience)) : Progress.GoesOn;
	}

	/// <summary>Fells any other plant at its lowest part: slower than a player, and it gives only what the game lets fall.</summary>
	public Progress Chop(Point tile)
	{
		if (!Main.tile[tile.X, tile.Y].HasTile)
			return Progress.Done;
		if (Bag.Best(item => item.axe) is not Item tool)
			return Progress.Impossible;
		return Swing(tool, tile) ? Say(Hands.Chop(tile, tool, Bag, item => Store.Put(item), patience: Patience)) : Progress.GoesOn;
	}

	public Progress BreakWall(Point tile)
	{
		if (Main.tile[tile.X, tile.Y].WallType == 0)
			return Progress.Done;
		if (Bag.Best(item => item.hammer) is not Item tool)
			return Progress.Impossible;
		return Swing(tool, tile) ? Say(Hands.Break(tile, tool, Bag)) : Progress.GoesOn;
	}

	/// <summary>The time and the movement for putting something somewhere. The caller changes the world when it is true.</summary>
	public bool Put(int item, Point at)
	{
		idle = 0;
		int side = Math.Sign(at.X * 16 + 8 - NPC.Center.X);
		body.Use(Bag.Best(tool => tool.hammer)?.type ?? (item > 0 ? item : ItemID.WoodenHammer), side == 0 ? NPC.direction : side);
		if (--wait > 0)
			return false;
		wait = PutTime;
		return true;
	}

	/// <summary>Gets something from the storehouse. It is made there when the material for it is there.</summary>
	/// <returns>Waits when there is none.</returns>
	public Progress Fetch(int type, int count)
	{
		if (Store.Nearest(NPC.Center) is not Chest chest)
			return Progress.Waits;
		if (!GoTo(Storehouse.FeetAt(chest), 40))
			return Progress.GoesOn;
		for (; count > 0; count /= 2)
		{
			if (!Store.TakeOrMake(type, count, Persona))
				continue;
			int left = Bag.Add(type, count);
			Store.Put(type, left);
			return left < count ? Progress.Done : Progress.Waits;
		}
		return Progress.Waits;
	}

	/// <summary>Gets the best tool of a kind, when there is one.</summary>
	public Progress FetchTool(Func<Item, int> power)
	{
		if (Bag.Best(power) != null)
			return Progress.Done;
		if (Store.Items.Where(item => power(item) > 0).MaxBy(power) is not Item tool || Store.Nearest(NPC.Center) is not Chest chest)
			return Progress.Waits;
		if (!GoTo(Storehouse.FeetAt(chest), 40))
			return Progress.GoesOn;
		Bag.Add(tool);
		return Progress.Done;
	}

	/// <summary>Brings everything that is not their own gear into the storehouse.</summary>
	/// <param name="keeps">What they still need.</param>
	public Progress Stow(Predicate<Item> keeps = null)
	{
		bool IsGoods(Item item) => !Bag.IsGear(item) && keeps?.Invoke(item) != true;
		if (!Bag.Items.Any(IsGoods))
			return Progress.Done;
		if (Store.Nearest(NPC.Center, needsRoom: true) is not Chest chest)
			return Progress.Waits;
		if (!GoTo(Storehouse.FeetAt(chest), 40))
			return Progress.GoesOn;
		for (int i = Bag.Items.Count - 1; i >= 0; i--)
		{
			if (!IsGoods(Bag.Items[i]))
				continue;
			Item item = Bag.TakeAt(i);
			if (Store.Put(item) > 0)
			{
				Bag.Add(item);
				return Progress.Waits;
			}
		}
		return Progress.Done;
	}

	public static void Tell(Point tile, int width = 1, int height = 1)
	{
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendTileSquare(-1, tile.X - 1, tile.Y - 1, width + 2, height + 2);
	}

	// Called by the body.

	internal void Update(bool isWorking)
	{
		if (++idle > 20)
			body.Use(0, NPC.direction);
		if (idle % 30 == 0 && holes.Count > 0)
			CloseHoles();
		if (!isWorking || Persona.Order is not Order order)
		{
			Rest();
			return;
		}
		Board board = Place.Get<Board>();
		Progress progress = order.Work(this);
		if (progress == Progress.GoesOn)
			return;
		Rest();
		board.Judge(Persona, order, progress);
	}

	private void Rest()
	{
		if (scaffold.Count > 0)
			RemoveScaffold();
		if (target == null && walking == 0 && bad.Count == 0)
			return;
		(target, stand, walking) = (null, null, 0);
		bad.Clear();
		Walker.Of(NPC).Body = null;
		if (body.Habit is Labour) // Otherwise they are on the way to something else already.
			body.GoTo(null);
	}
}

/// <summary>Does what the order says.</summary>
public class Labour : Habit
{
	public override float Wish(Resident who) => who.Persona.Order is Order order && (order.Wish > 90 || !who.Home.State.IsDangerous) ? order.Wish : 0;
}
