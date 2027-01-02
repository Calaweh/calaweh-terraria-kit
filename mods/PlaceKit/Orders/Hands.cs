using System;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Orders;

/// <summary>What one blow did.</summary>
public enum Blow { Hit, Gone, TooHard }

/// <summary>
/// Changes tiles in the way players do: with the power of a real tool, blow by blow, and with real drops, which go into the bag.
/// It uses the rules of the game itself, so tiles and tools of other mods work too. Only where the world is calculated.
/// </summary>
public sealed class Hands
{
	private static Player model; // The game asks a player how hard a tool hits. This one never enters the world.
	private static Bag catcher;
	private static Action<Item> left;

	private readonly HitTile hits = new();

	/// <summary>One blow with a pickaxe.</summary>
	public Blow Dig(Point at, Item tool, Bag bag, Action<Item> full = null) => Strike(at, bag, full, () =>
	{
		if (tool == null || tool.pick <= 0 || !WorldGen.CanKillTile(at.X, at.Y))
			return false;
		int before = Damage(at);
		model.PickTile(at.X, at.Y, tool.pick);
		return !Main.tile[at.X, at.Y].HasTile || Damage(at) > before;
	});

	/// <summary>One blow with an axe on a tree. The whole tree above comes down.</summary>
	public Blow Fell(Point at, Item tool, Bag bag, Action<Item> full = null) => Fell(at, tool, bag, full, 1);

	/// <param name="patience">So many times more blows. From 2 on, each of them brings a piece of wood too.</param>
	public Blow Fell(Point at, Item tool, Bag bag, Action<Item> full, int patience) => Strike(at, bag, full, () =>
	{
		if (tool == null || tool.axe <= 0 || !Main.tileAxe[Main.tile[at.X, at.Y].TileType])
			return false;
		bool falls = hits.AddDamage(Number(at), Math.Max(1, (int)(tool.axe * 1.2f / patience))) >= 100;
		if (patience > 1)
			Item.NewItem(null, at.X * 16, at.Y * 16, 16, 16, WoodOf(at));
		if (patience > 1 && falls)
			Item.NewItem(null, at.X * 16, at.Y * 16, 16, 16, ItemID.Acorn, 2); // For the next ones.
		WorldGen.KillTile(at.X, at.Y, fail: !falls);
		return true;
	});

	/// <summary>One blow with an axe on any other plant that is felled. It gives only what the game itself lets fall from it.</summary>
	/// <param name="patience">So many times more blows.</param>
	public Blow Chop(Point at, Item tool, Bag bag, Action<Item> full = null, int patience = 1) => Strike(at, bag, full, () =>
	{
		if (tool == null || tool.axe <= 0 || !Main.tileAxe[Main.tile[at.X, at.Y].TileType])
			return false;
		bool falls = hits.AddDamage(Number(at), Math.Max(1, (int)(tool.axe * 1.2f / patience))) >= 100;
		WorldGen.KillTile(at.X, at.Y, fail: !falls);
		return true;
	});

	private static readonly System.Reflection.MethodInfo drops = typeof(WorldGen).GetMethod("KillTile_GetItemDrops", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

	/// <summary>The item that a tree is made of. The game knows it for every kind of tree and ground.</summary>
	internal static int WoodOf(Point at)
	{
		if (drops == null) // The game has changed.
			return ItemID.Wood;
		var values = new object[drops.GetParameters().Length];
		(values[0], values[1], values[2], values[^1]) = (at.X, at.Y, Main.tile[at.X, at.Y], false);
		drops.Invoke(null, values);
		return values[3] is int item and > 0 && item != ItemID.Acorn ? item : ItemID.Wood;
	}

	/// <summary>One blow with a hammer on a wall behind.</summary>
	public Blow Break(Point at, Item tool, Bag bag, Action<Item> full = null)
	{
		if (Main.tile[at.X, at.Y].WallType == 0)
			return Blow.Gone;
		if (tool == null || tool.hammer <= 0)
			return Blow.TooHard;
		int number = hits.HitObject(at.X, at.Y, 2);
		bool falls = hits.AddDamage(number, (int)(tool.hammer * 1.5f)) >= 100;
		Catch(bag, full, () => WorldGen.KillWall(at.X, at.Y, !falls));
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, 2, at.X, at.Y, falls ? 0 : 1);
		return Main.tile[at.X, at.Y].WallType == 0 ? Blow.Gone : Blow.Hit;
	}

	private int Number(Point at) => hits.HitObject(at.X, at.Y, 1);
	private int Damage(Point at) => hits.data[Number(at)].damage;

	private Blow Strike(Point at, Bag bag, Action<Item> full, Func<bool> action)
	{
		if (!Main.tile[at.X, at.Y].HasTile)
			return Blow.Gone;
		model ??= new Player { whoAmI = Main.maxPlayers };
		model.hitTile = hits;
		model.Center = at.ToWorldCoordinates();
		bool works = false;
		Catch(bag, full, () => works = action());
		bool isGone = !Main.tile[at.X, at.Y].HasTile;
		if (works && Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, 0, at.X, at.Y, isGone ? 0 : 1);
		return isGone ? Blow.Gone : works ? Blow.Hit : Blow.TooHard;
	}

	/// <summary>Everything that would drop during this goes into the bag. What does not fit is given to <paramref name="full"/>, or falls on the ground.</summary>
	public static void Catch(Bag bag, Action<Item> full, Action action)
	{
		(Bag before, Action<Item> beforeLeft) = (catcher, left);
		(catcher, left) = (bag, full);
		try
		{
			action();
		}
		finally
		{
			(catcher, left) = (before, beforeLeft);
		}
	}

	/// <summary>Somebody of a place works right now, and gets what falls down.</summary>
	internal static bool IsCatching => catcher != null;

	private sealed class Catcher : GlobalItem
	{
		public override void OnSpawn(Item item, IEntitySource source)
		{
			if (catcher == null || catcher.Add(item) == 0 || left == null)
				return;
			left(item);
			item.TurnToAir();
		}
	}

	internal static void Unload() => (model, catcher, left) = (null, null, null);
}
