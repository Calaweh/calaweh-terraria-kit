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
/// The real chests of a place: those at the spots with the name "store". Players see what is in them, and can take or bring things.
/// A place without one gets its first chest when somebody needs it. Only where the world is calculated.
/// </summary>
public class Storehouse : PlaceData
{
	public const string Spot = "store";
	private const int MostChests = 6, Search = 45, LookEvery = 60;

	private int lastTry = -1000;

	/// <summary>All that are not open. While a player looks into a chest, nobody else touches it.</summary>
	public IEnumerable<Chest> Chests => AllChests.Where(chest => !IsInUse(chest));

	private readonly List<(int Index, Chest Chest)> known = new(); // The game has no quick way to find a chest.
	private uint looked;

	private IEnumerable<Chest> AllChests
	{
		get
		{
			if (looked == 0 || Main.GameUpdateCount - looked > LookEvery || known.Exists(one => Main.chest[one.Index] != one.Chest))
			{
				looked = Math.Max(1, Main.GameUpdateCount);
				known.Clear();
				foreach (Spot spot in Place.SpotsOf(Spot))
				{
					int index = Chest.FindChest(spot.Tile.X, spot.Tile.Y - 2);
					if (index >= 0)
						known.Add((index, Main.chest[index]));
				}
			}
			return known.Select(one => one.Chest);
		}
	}

	private bool IsInUse(Chest chest)
	{
		int index = known.Find(one => one.Chest == chest).Index;
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.chest == index)
				return true;
		}
		return false;
	}

	/// <summary>Where to stand to use it.</summary>
	public static Point FeetAt(Chest chest) => new(chest.x, chest.y + 2);

	public IEnumerable<Item> Items => Chests.SelectMany(chest => chest.item).Where(item => item is { IsAir: false });

	public int Count(int type) => Items.Where(item => item.type == type).Sum(item => item.stack);
	public int Count(Predicate<Item> fits) => Items.Where(item => fits(item)).Sum(item => item.stack);

	public Dictionary<int, int> Stock() => Items.GroupBy(item => item.type).ToDictionary(group => group.Key, group => group.Sum(item => item.stack));

	/// <returns>How many are left.</returns>
	public int Put(Item item)
	{
		foreach (Chest chest in Chests.ToList())
		{
			foreach (Item mine in chest.item)
			{
				if (mine == null || mine.type != item.type || mine.stack >= mine.maxStack)
					continue;
				int more = Math.Min(item.stack, mine.maxStack - mine.stack);
				(mine.stack, item.stack) = (mine.stack + more, item.stack - more);
				if (item.stack == 0)
				{
					item.TurnToAir();
					return 0;
				}
			}
			int free = Array.FindIndex(chest.item, mine => mine == null || mine.IsAir);
			if (free < 0)
				continue;
			chest.item[free] = item.Clone();
			item.TurnToAir();
			return 0;
		}
		return item.stack;
	}

	public int Put(int type, int count) => type <= 0 || count <= 0 ? 0 : Put(new Item(type, count));

	/// <returns>How many there were.</returns>
	public int Take(int type, int count)
	{
		int taken = 0;
		foreach (Item item in Items.Where(item => item.type == type).ToList())
		{
			int less = Math.Min(count - taken, item.stack);
			taken += less;
			if ((item.stack -= less) == 0)
				item.TurnToAir();
			if (taken == count)
				break;
		}
		return taken;
	}

	/// <summary>Takes some of this item. What is not there is made of other things, when the recipes of the game allow it.</summary>
	/// <returns>False when something is missing; then nothing is taken.</returns>
	public bool TakeOrMake(int type, int count)
	{
		if (count <= 0)
			return true;
		if (Crafts.Plan(type, count, Stock()) is not { } used)
			return false;
		foreach ((int item, int less) in used)
			Take(item, less);
		return true;
	}

	/// <summary>The same, but what merchants have is bought when it is missing.</summary>
	/// <param name="who">Pays when the place cannot.</param>
	public bool TakeOrMake(int type, int count, Persona who)
	{
		if (TakeOrMake(type, count))
			return true;
		int there = Count(type);
		if (!Place.Get<Life.Market>().Buy(type, count - there, who))
			return false;
		Take(type, there);
		return true;
	}

	/// <summary>The nearest chest that can be used, or null. Makes the first one when there is none, and another one when all are full.</summary>
	public Chest Nearest(Vector2 from, bool needsRoom = false)
	{
		bool HasRoom(Chest chest) => chest.item.Any(item => item == null || item.IsAir);
		Chest best = Chests.Where(chest => !needsRoom || HasRoom(chest)).MinBy(chest => Vector2.DistanceSquared(from, new Vector2(chest.x, chest.y) * 16));
		return best ?? (AllChests.Any(chest => !needsRoom || HasRoom(chest)) ? null : Build());
	}

	/// <summary>Puts a new chest on a free floor near the middle of the place.</summary>
	public Chest Build()
	{
		if (!Atlas.IsAuthority || Place.IsBand || AllChests.Count() >= MostChests || Main.GameUpdateCount - lastTry < 600 && lastTry >= 0)
			return null;
		lastTry = (int)Main.GameUpdateCount;
		int removed = Place.Spots.RemoveAll(spot => spot.Kind == Spot && Chest.FindChest(spot.Tile.X, spot.Tile.Y - 2) < 0); // Somebody took it away.
		Point middle = Place.SpotsOf(Spot).Concat(Place.SpotsOf("square")).Select(spot => (Point?)spot.Tile).FirstOrDefault() ?? Place.Area.Center;
		for (int i = 4; i < Search * 2; i++)
		{
			int x = middle.X + (i % 2 == 0 ? i / 2 : -i / 2);
			if (Resident.GroundAt(new Point(x, middle.Y - 1)) is not Point ground || !Place.Area.Contains(x, ground.Y - 1) || !IsFree(x, ground.Y))
				continue;
			int index = WorldGen.PlaceChest(x, ground.Y - 1);
			if (index < 0)
				continue;
			if (Main.netMode == NetmodeID.Server)
				NetMessage.SendData(MessageID.ChestUpdates, -1, -1, null, 0, x, ground.Y - 1, 0, index);
			bool isFirst = removed == 0 && !Place.SpotsOf(Spot).Any();
			Place.Spots.Add(new Spot(Spot, new Point(x, ground.Y)));
			looked = 0;
			if (isFirst)
				Atlas.ForGlobals(global => global.OnFirstStorehouse(Place, this));
			return Main.chest[index];
		}
		return null;
	}

	private bool IsFree(int x, int ground)
	{
		for (int column = x - 1; column <= x + 2; column++)
		{
			if (!WorldGen.SolidTile(column, ground) || Main.tile[column, ground - 1].HasTile && !Main.tileCut[Main.tile[column, ground - 1].TileType] || Main.tile[column, ground - 2].HasTile && !Main.tileCut[Main.tile[column, ground - 2].TileType])
				return false;
		}
		return !Place.Spots.Any(spot => Math.Abs(spot.Tile.X - x) < 3 && Math.Abs(spot.Tile.Y - ground) < 3);
	}

	public override void Save(TagCompound tag) { }
}
