using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.Law;
using PlaceKit.Orders;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>
/// How much a place likes each player: from -100 to 100. Every change has a <see cref="Deed"/>, and the last ones are remembered.
/// Better friends pay less. What else follows from it is written in <see cref="Consequence"/>.
/// </summary>
public class Favour : PlaceData
{
	/// <summary>What a player has done on one day. The same deed on the same day is one entry.</summary>
	public sealed record Entry(string Deed, int Points, int Day);

	public const int Most = 100;
	private const int Remembered = 12, Day = 1440; // Entries for each player; seconds.

	private sealed class Account
	{
		public int Points;
		public readonly List<Entry> Done = new();
		public readonly Dictionary<string, float> Rest = new(); // Parts of a point, by deed.
	}

	private readonly Dictionary<string, Account> all = new(); // By name of the player.
	private readonly Dictionary<Chest, (string Player, long Value)> open = new();
	private int clock;
	private bool isChanged;

	public override int Version => 2; // 2: what everybody has done. The old keys stay.

	/// <summary>Days since this place began to remember.</summary>
	public int Today => clock / Day;

	public int Of(Player player) => all.TryGetValue(player.name, out Account mine) ? mine.Points : 0;

	/// <summary>Whether they have ever done something here.</summary>
	public bool Knows(Player player) => all.ContainsKey(player.name);

	/// <summary>The last deeds of a player, the oldest first. Only where the world is calculated.</summary>
	public IReadOnlyList<Entry> DeedsOf(Player player) => all.TryGetValue(player.name, out Account mine) ? mine.Done : Array.Empty<Entry>();

	/// <param name="times">How often, or how much of it.</param>
	/// <returns>The points that it made.</returns>
	public int Do<T>(Player player, float times = 1) where T : Deed => Do(ModContent.GetInstance<T>(), player, times);

	public int Do(Deed deed, Player player, float times = 1)
	{
		if (!Atlas.IsAuthority || player == null || times == 0)
			return 0;
		float exact = deed.Change * times + (all.GetValueOrDefault(player.name)?.Rest.GetValueOrDefault(deed.FullName) ?? 0);
		if (exact == 0)
			return 0;
		return Add(player.name, deed, exact);
	}

	/// <summary>Without a reason. Better write a <see cref="Deed"/> and call <see cref="Do{T}"/>.</summary>
	public void Change(Player player, int more) => Do<Unnamed>(player, more);

	/// <summary>At least this much from now on, because of the deed.</summary>
	public void RaiseTo<T>(Player player, int least) where T : Deed
	{
		if (Atlas.IsAuthority && Of(player) < least)
			Add(player.name, ModContent.GetInstance<T>(), least - Of(player));
	}

	private int Add(string player, Deed deed, float exact)
	{
		if (!all.TryGetValue(player, out Account mine))
			all[player] = mine = new Account();
		int points = (int)exact, last = mine.Done.FindLastIndex(entry => entry.Deed == deed.FullName && entry.Day == Today), before = last < 0 ? 0 : mine.Done[last].Points;
		mine.Rest[deed.FullName] = exact - points;
		if (deed.MostPerDay > 0)
			points = Math.Clamp(points, Math.Min(0, -deed.MostPerDay - before), Math.Max(0, deed.MostPerDay - before));
		points = Math.Clamp(mine.Points + points, -Most, Most) - mine.Points;
		if (points == 0)
			return 0;
		mine.Points += points;
		if (last >= 0)
			mine.Done.RemoveAt(last);
		mine.Done.Add(new Entry(deed.FullName, before + points, Today));
		if (mine.Done.Count > Remembered)
			mine.Done.RemoveAt(0);
		isChanged = true; // Told once a second, however much is broken in the meantime.
		return points;
	}

	public override void UpdateSecond()
	{
		if (++clock % Day == 0)
			Forgive();
		WatchChests();
		if (isChanged)
			Sync();
		isChanged = false;
	}

	private void Forgive()
	{
		var deed = ModContent.GetInstance<TimePassed>();
		foreach ((string name, Account mine) in all)
		{
			if (mine.Points < 0 && deed.Change > 0 && !mine.Done.Any(entry => entry.Day == Today - 1 && entry.Points < 0))
				Add(name, deed, Math.Min(-mine.Points, deed.Change));
		}
	}

	/// <summary>Looks at who takes things out of the storehouse, and who brings some.</summary>
	private void WatchChests()
	{
		foreach (Spot spot in Place.SpotsOf(Storehouse.Spot))
		{
			int index = Chest.FindChest(spot.Tile.X, spot.Tile.Y - 2);
			if (index < 0)
				continue;
			Chest chest = Main.chest[index];
			long value = chest.item.Where(item => item is { IsAir: false }).Sum(item => Math.Max(1, (long)item.value) * item.stack);
			int user = Chest.UsingChest(index);
			if (user >= 0)
			{
				if (!open.ContainsKey(chest))
					open[chest] = (Main.player[user].name, value);
				continue;
			}
			if (!open.Remove(chest, out var before) || Main.player.FirstOrDefault(player => player.active && player.name == before.Player) is not Player who)
				continue;
			int points = Math.Clamp((int)((value - before.Value) / Item.buyPrice(silver: 20)), -20, 10);
			if (value > before.Value)
				Do<BroughtGoods>(who, points);
			else if (value < before.Value)
				Do<StoleGoods>(who, 2 - points);
		}
	}

	public override void Save(TagCompound tag)
	{
		Send(tag);
		if (all.Count == 0)
			return;
		var done = all.SelectMany((account, i) => account.Value.Done.Select(entry => (Player: i, Entry: entry))).ToList();
		tag["clock"] = clock;
		(tag["by"], tag["deeds"], tag["points"], tag["days"]) = (done.Select(one => one.Player).ToList(), done.Select(one => one.Entry.Deed).ToList(), done.Select(one => one.Entry.Points).ToList(), done.Select(one => one.Entry.Day).ToList());
	}

	/// <summary>Players only need the number.</summary>
	public override void Send(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["who"], tag["much"]) = (all.Keys.ToList(), all.Values.Select(account => account.Points).ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		clock = tag.GetInt("clock");
		IList<string> names = tag.GetList<string>("who"), deeds = tag.GetList<string>("deeds");
		foreach ((string who, int much) in names.Zip(tag.GetList<int>("much")))
			all[who] = new Account { Points = much };
		(IList<int> by, IList<int> points, IList<int> days) = (tag.GetList<int>("by"), tag.GetList<int>("points"), tag.GetList<int>("days"));
		for (int i = 0; i < deeds.Count; i++)
			all[names[by[i]]].Done.Add(new Entry(deeds[i], points[i], days[i]));
	}
}
