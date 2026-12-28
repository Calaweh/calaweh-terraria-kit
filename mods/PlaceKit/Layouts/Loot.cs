using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace PlaceKit.Layouts;

/// <summary>
/// Follows the material that falls out of a place in danger, until somebody picks it up. What players dig themselves is theirs.
/// Items look the same once they are in a bag, so only the count is remembered.
/// </summary>
public sealed class Loot : ModSystem
{
	private sealed class Mark
	{
		public Item Item;
		public Place Place;
		public int Type, Stack, Owner;
		public bool IsWet;
	}

	private static readonly Dictionary<int, Mark> marks = new(); // By number of the item in the world.
	private static readonly List<int> over = new();
	private static int breaker = Main.maxPlayers; // Whose doing it is what happens right now.

	/// <summary>A player removes tiles right now, not a monster.</summary>
	public static bool IsByPlayer => breaker < Main.maxPlayers;

	/// <summary>That player, or null.</summary>
	public static Player Breaker => IsByPlayer ? Main.player[breaker] : null;

	public static int Count => marks.Count;

	public override void Load()
	{
		On_Player.ItemCheck += (original, self) => As(self.whoAmI, () => original(self));
		On_Projectile.Kill += (original, self) => As(self.friendly && !self.hostile && !self.npcProj ? self.owner : Main.maxPlayers, () => original(self)); // Their bombs.
		On_MessageBuffer.GetData += (On_MessageBuffer.orig_GetData original, MessageBuffer self, int start, int length, out int type) => // On a server, all that players do comes as a message.
		{
			if (!Main.dedServ)
			{
				original(self, start, length, out type);
				return;
			}
			int before = breaker;
			breaker = self.whoAmI;
			try
			{
				original(self, start, length, out type);
			}
			finally
			{
				breaker = before;
			}
		};
	}

	public override void Unload() => Layout.Forget();

	/// <summary>Everything that breaks during this was done by the player. For tools and weapons of other mods that work in their own way.</summary>
	public static void As(Player player, Action action) => As(player.whoAmI, action);

	private static void As(int player, Action action)
	{
		int before = breaker;
		breaker = player < Main.maxPlayers ? player : before;
		try
		{
			action();
		}
		finally
		{
			breaker = before;
		}
	}

	private static bool IsOwnWish => IsByPlayer && !PlaceKitConfig.Rules.TakeBackOwnDigging;

	private static void Removed(int x, int y, bool isWall)
	{
		if (!WorldGen.gen && Atlas.IsAuthority && Atlas.All.Count > 0 && IsOwnWish && Atlas.At(x, y) is Place place)
			place.Get<Layout>().Leave(x, y, isWall);
	}

	public override void PostUpdateItems()
	{
		if (marks.Count == 0)
			return;
		foreach ((int number, Mark mark) in marks)
		{
			Item now = Main.item[number];
			bool isThere = now == mark.Item && now.active && now.type == mark.Type;
			int less = mark.Stack - (isThere ? now.stack : 0);
			if (less > 0 && mark.Owner < Main.maxPlayers && !mark.IsWet && Main.player[mark.Owner].active)
				mark.Place.Get<Layout>().Owe(Main.player[mark.Owner].name, mark.Type, less);
			if (!isThere)
				over.Add(number);
			else
				(mark.Stack, mark.Owner, mark.IsWet) = (now.stack, now.playerIndexTheItemIsReservedFor, now.lavaWet);
		}
		over.ForEach(number => marks.Remove(number));
		over.Clear();
	}

	public override void ClearWorld()
	{
		marks.Clear();
		Orders.Worker.ForgetScaffolds();
	}

	/// <summary>What nobody has picked up. It disappears from the ground.</summary>
	internal static List<(int Item, int Count)> TakeFromGround(Place place)
	{
		var found = new List<(int, int)>();
		foreach ((int number, Mark mark) in marks.Where(one => one.Value.Place == place).ToList())
		{
			marks.Remove(number);
			if (Main.item[number] != mark.Item || !mark.Item.active || mark.Item.type != mark.Type)
				continue;
			found.Add((mark.Type, mark.Item.stack));
			mark.Item.TurnToAir();
			mark.Item.active = false;
			if (Main.dedServ)
				NetMessage.SendData(Terraria.ID.MessageID.SyncItem, -1, -1, null, number);
		}
		return found;
	}

	/// <summary>Takes as much as is still there. Favourites stay.</summary>
	/// <returns>What was taken.</returns>
	internal static Dictionary<int, int> TakeFrom(Player player, IReadOnlyDictionary<int, int> wanted)
	{
		var taken = new Dictionary<int, int>();
		foreach ((int type, int count) in wanted)
		{
			int left = count;
			for (int i = 0; i < 58 && left > 0; i++)
			{
				Item item = player.inventory[i];
				if (item.type != type || item.favorited)
					continue;
				int less = Math.Min(left, item.stack);
				left -= less;
				if ((item.stack -= less) == 0)
					item.TurnToAir();
			}
			if (left < count)
				taken[type] = count - left;
		}
		return taken;
	}

	private sealed class Items : GlobalItem
	{
		public override void OnSpawn(Item item, IEntitySource source)
		{
			if (!Atlas.IsAuthority || source is not EntitySource_TileBreak from || Atlas.All.Count == 0 || IsOwnWish || Orders.Hands.IsCatching || item.IsAir)
				return;
			Point tile = from.TileCoords;
			if (Atlas.At(tile.X, tile.Y) is not Place place || !place.Get<Layout>().Owns(tile.X, tile.Y))
				return;
			int number = Array.IndexOf(Main.item, item);
			if (number >= 0 && number < Main.maxItems)
				marks[number] = new Mark { Item = item, Place = place, Type = item.type, Stack = item.stack, Owner = Main.maxPlayers };
		}

		private static Mark Of(Item item) => marks.Count > 0 && marks.TryGetValue(item.whoAmI, out Mark mark) && mark.Item == item ? mark : null;

		public override bool CanStackInWorld(Item destination, Item source) => marks.Count == 0 || Of(destination)?.Place == Of(source)?.Place;

		public override void OnStack(Item destination, Item source, int numToTransfer)
		{
			if (marks.Count == 0 || Of(source) is not Mark less || Of(destination) is not Mark more)
				return;
			less.Stack -= numToTransfer; // Not picked up, only put together.
			more.Stack += numToTransfer;
		}
	}

	private sealed class Tiles : GlobalTile
	{
		public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
		{
			if (!fail && !effectOnly)
				Removed(i, j, false);
		}
	}

	private sealed class Walls : GlobalWall
	{
		public override void KillWall(int i, int j, int type, ref bool fail)
		{
			if (!fail)
				Removed(i, j, true);
		}
	}
}
