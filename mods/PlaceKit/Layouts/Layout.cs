using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Layouts;

/// <summary>
/// How a place with a flag looked before the danger. Everything counts, also what players have built. When it is over, somebody uses the flag:
/// the material that they picked up goes back into the storehouse, and the people build everything as it was.
/// What players change by themselves, during the danger or later, is their wish and stays. Only where the world is calculated; players know only whether it is open.
/// </summary>
public class Layout : PlaceData
{
	public override bool NeedsGround => true;

	public const string Spot = "flag";
	private const int MostParts = 200_000, LookEvery = 5; // Seconds.
	private const string Texts = "Mods.PlaceKit.Flag.";

	private Blueprint plan;
	private HashSet<Point> players = new(); // What players had built.
	private readonly Dictionary<string, Dictionary<int, int>> owed = new(); // Player, item, count.
	private bool isRebuilding;
	private int time, leftBefore;

	/// <summary>In danger. Certain monsters may break everything here now.</summary>
	public bool IsOpen { get; private set; }

	public bool HasPlan => plan != null;
	public bool HasFlag => Place.Spots.Exists(spot => spot.Kind == Spot);

	/// <summary>One part is as it was again. For other mods that remember who has built what.</summary>
	public static event Action<int, int> PlayersPartRestored;

	internal static void Forget() => PlayersPartRestored = null;

	private Point At => Place.Area.Location;

	public int CountMissing() => plan == null ? 0 : Buildings.CountMissing(plan, At, Place.Get<Ground>());

	public static bool IsOpenAt(int x, int y) => Atlas.At(x, y) is Place place && place.Get<Layout>().IsOpen;

	/// <summary>Remembers everything as it is now. What is still broken since the last time stays in the plan.</summary>
	public void Begin()
	{
		if (IsOpen || !HasFlag || (long)Place.Area.Width * Place.Area.Height > MostParts)
			return;
		Blueprint now = Blueprint.Take(Place.Area, clears: false, isAll: true);
		var ground = Place.Get<Ground>();
		var mine = new HashSet<Point>();
		for (int x = 0; x < now.Width; x++)
		{
			for (int y = 0; y < now.Height; y++)
			{
				var tile = new Point(At.X + x, At.Y + y);
				ref Part part = ref now[x, y];
				if (TileLoader.GetTile(part.Tile) is LayoutFlagTile or Hearts.AltarTile || Worker.IsScaffold(tile))
					part.Tile = Part.Any;
				if (ground.IsFromPlayer(tile.X, tile.Y) || players.Contains(tile))
					mine.Add(tile);
				if (plan == null)
					continue;
				Part old = plan[x, y];
				if (old.Tile >= 0 && !Main.tile[tile.X, tile.Y].HasTile)
					(part.Tile, part.FrameX, part.FrameY, part.Slope, part.Paint) = (old.Tile, old.FrameX, old.FrameY, old.Slope, old.Paint);
				if (old.Wall >= 0 && Main.tile[tile.X, tile.Y].WallType == 0)
					(part.Wall, part.WallPaint) = (old.Wall, old.WallPaint);
			}
		}
		EndOrder();
		(plan, players, IsOpen, isRebuilding) = (now, mine, true, false);
		Sync();
	}

	/// <summary>The danger is over.</summary>
	public void Close()
	{
		if (!IsOpen)
			return;
		IsOpen = false;
		Sync();
		int missing = CountMissing();
		if (missing == 0 && owed.Count == 0)
			Drop();
		else
			Packets.Tell(Place, Texts + "Over", missing.ToString());
	}

	private void Drop()
	{
		plan = null;
		players.Clear();
		owed.Clear();
		isRebuilding = false;
	}

	private Build Order => Place.Get<Board>().All.OfType<Build>().FirstOrDefault(build => build.IsLayout);

	private void EndOrder()
	{
		if (Order is Build old)
			Place.Get<Board>().End(old, false);
	}

	/// <summary>A player removes something. They do not want it back.</summary>
	internal void Leave(int x, int y, bool isWall)
	{
		if (plan == null || !Place.Area.Contains(x, y))
			return;
		(x, y) = (x - At.X, y - At.Y);
		if (isWall)
		{
			plan[x, y].Wall = Part.Any;
			return;
		}
		Rectangle all = plan[x, y].IsObject && plan.CornerOf(x, y) is Rectangle whole ? whole : new Rectangle(x, y, 1, 1);
		for (int i = all.Left; i < all.Right; i++)
		{
			for (int j = all.Top; j < all.Bottom; j++)
				plan[i, j].Tile = Part.Any;
		}
	}

	internal void Change(Rectangle area, Func<Point, Part, Part> change) => plan?.Change(area, At, change);

	/// <summary>Whether what falls down here belongs to the place.</summary>
	internal bool Owns(int x, int y) => IsOpen && plan != null && Place.Area.Contains(x, y) && plan[x - At.X, y - At.Y] is { } part && (part.Tile >= 0 || part.Wall >= 0);

	internal void Owe(string player, int item, int count)
	{
		if (!owed.TryGetValue(player, out var mine))
			owed[player] = mine = new();
		mine[item] = mine.GetValueOrDefault(item) + count;
	}

	/// <summary>How many of this item this player has picked up here.</summary>
	public int OwedBy(string player, int item) => owed.GetValueOrDefault(player)?.GetValueOrDefault(item) ?? 0;

	/// <summary>Somebody uses the flag.</summary>
	public void Use(Player player)
	{
		if (!Atlas.IsAuthority || !HasFlag)
			return;
		if (IsOpen || Place.State.IsDangerous)
		{
			Packets.Tell(player, Texts + "Danger");
			return;
		}
		if (plan == null)
		{
			Packets.Tell(player, Texts + "Fine", Place.Name);
			return;
		}
		foreach ((int item, int count) in Loot.TakeFromGround(Place))
			Store(item, count);
		if (owed.GetValueOrDefault(player.name) is { Count: > 0 } mine)
		{
			if (Main.netMode == NetmodeID.Server)
			{
				Packets.SendTakeBack(Place, player, mine);
				return; // The bag of a player is only known on their computer. It answers.
			}
			Receive(player, Loot.TakeFrom(player, mine));
			return;
		}
		Rebuild(player, 0);
	}

	/// <summary>What a player gives back. Never more than they picked up.</summary>
	internal void Receive(Player player, IReadOnlyDictionary<int, int> given)
	{
		if (plan == null || IsOpen || !owed.Remove(player.name, out var mine))
			return;
		int all = 0;
		foreach ((int item, int count) in given)
		{
			int right = Math.Clamp(count, 0, mine.GetValueOrDefault(item));
			Store(item, right);
			all += right;
		}
		Rebuild(player, all);
	}

	private void Store(int item, int count)
	{
		if (count <= 0)
			return;
		var store = Place.Get<Storehouse>();
		store.Nearest(Place.Center, needsRoom: true); // Makes one when there is none.
		int left = store.Put(item, count);
		Point flag = Place.SpotsOf(Spot).First().Tile;
		if (left > 0)
			Item.NewItem(null, flag.X * 16, flag.Y * 16, 32, 32, item, left);
	}

	private void PostOrder(int missing)
	{
		leftBefore = missing;
		Place.Get<Board>().Post(new Build { Plan = plan, At = At, IsRepair = true, IsLayout = true });
	}

	private void Rebuild(Player player, int back)
	{
		int missing = CountMissing();
		if (missing == 0)
		{
			Packets.Tell(player, Texts + "Back", back.ToString());
			if (owed.Count == 0)
				Drop();
			return;
		}
		if (Place.Get<Population>().All.Count == 0)
		{
			Packets.Tell(player, Texts + "Nobody", back.ToString(), missing.ToString());
			return;
		}
		if (Order == null)
			PostOrder(missing);
		isRebuilding = true;
		var stock = Place.Get<Storehouse>().Stock();
		string[] lacking = plan.Needs(At).Where(need => Crafts.Plan(need.Key, need.Value, stock) == null).OrderByDescending(need => need.Value).Take(3).Select(need => $"[i/s{need.Value}:{need.Key}]").ToArray();
		if (lacking.Length == 0)
			Packets.Tell(player, Texts + "Begins", back.ToString(), missing.ToString());
		else
			Packets.Tell(player, Texts + "Lacks", back.ToString(), missing.ToString(), string.Join(" ", lacking));
	}

	public override void UpdateSecond()
	{
		if (Place.Spots.Count == 0 || !HasFlag)
			return;
		if (Place.Spots.RemoveAll(spot => spot.Kind == Spot && !LayoutFlagTile.IsAt(spot.Tile)) > 0 && !HasFlag) // Somebody took it away.
		{
			EndOrder();
			Drop();
			IsOpen = false;
			if ((Place.Key.StartsWith(FlagCare.Key) || Place.Key.StartsWith(Hearts.Heart.Key)) && !Place.Get<Hearts.Heart>().IsStanding && Hearts.Heart.RevivalOf(Place) == null && Place.Get<Population>().All.Count == 0)
				Atlas.Remove(Place);
			else
				Atlas.TellAgain(Place);
			return;
		}
		if (!isRebuilding || ++time % LookEvery != 0)
			return;
		int missing = CountMissing();
		if (missing > 0)
		{
			if (Order != null)
				return;
			isRebuilding = missing < leftBefore; // As long as it helps, they try again.
			if (isRebuilding)
				PostOrder(missing);
			else
				Packets.Tell(Place, Texts + "GaveUp", missing.ToString());
			return;
		}
		EndOrder();
		foreach (Point tile in players)
		{
			if (!plan.IsRight(tile.X - At.X, tile.Y - At.Y, At, false) || plan[tile.X - At.X, tile.Y - At.Y].Tile < 0)
				continue;
			Ground.Note(tile.X, tile.Y);
			PlayersPartRestored?.Invoke(tile.X, tile.Y);
		}
		Drop();
		Packets.Tell(Place, Texts + "Done");
	}

	public override void Send(TagCompound tag)
	{
		if (IsOpen)
			tag["open"] = true;
	}

	public override void Save(TagCompound tag)
	{
		Send(tag);
		if (plan == null)
			return;
		(tag["plan"], tag["rebuilding"]) = (plan.Save(), isRebuilding);
		tag["players"] = players.SelectMany(tile => new[] { tile.X, tile.Y }).ToArray();
		tag["owed"] = owed.Select(one => new TagCompound { ["who"] = one.Key, ["items"] = one.Value.Select(pair => ItemIO.Save(new Item(pair.Key))).ToList(), ["counts"] = one.Value.Values.ToList() }).ToList();
	}

	public override void Load(TagCompound tag)
	{
		Drop();
		IsOpen = tag.GetBool("open");
		if (!tag.ContainsKey("plan"))
			return;
		(plan, isRebuilding, leftBefore) = (Blueprint.Load(tag.GetCompound("plan")), tag.GetBool("rebuilding"), int.MaxValue);
		int[] numbers = tag.GetIntArray("players");
		for (int i = 0; i + 1 < numbers.Length; i += 2)
			players.Add(new Point(numbers[i], numbers[i + 1]));
		foreach (TagCompound one in tag.GetList<TagCompound>("owed"))
		{
			foreach ((TagCompound item, int count) in one.GetList<TagCompound>("items").Zip(one.GetList<int>("counts")))
			{
				if (ItemIO.Load(item) is { IsAir: false } known)
					Owe(one.GetString("who"), known.type, count);
			}
		}
	}
}

/// <summary>Any danger counts: events of all mods, wars, alarms.</summary>
internal sealed class LayoutWatch : GlobalPlace
{
	public override void OnStateChanged(Place place, PlaceState before)
	{
		if (!Atlas.IsAuthority || before.IsDangerous == place.State.IsDangerous)
			return;
		if (place.State.IsDangerous)
			place.Get<Layout>().Begin();
		else
			place.Get<Layout>().Close();
	}
}
