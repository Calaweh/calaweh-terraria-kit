using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>
/// Who has robbed whom. The one who was robbed may strike the thief without a war against everybody, and gets all of it back.
/// Whether somebody robs at all is decided by their traits, see <see cref="Trait.Robs"/>.
/// </summary>
public class Mischief : PlaceData
{
	private const int Every = 60, Near = 25 * 16, Keeps = 1440, Pause = 1440; // Seconds; pixels.
	internal const int Most = 100_000; // Copper.
	private const int LeastPurse = 10_000; // Copper.
	private const float Part = 0.25f;

	private sealed record Loot(string Player, int Copper) { public int Left { get; set; } = Keeps; }

	private readonly Dictionary<int, Loot> all = new(); // By person.
	private int time = Main.rand?.Next(Every) ?? 0, pause;

	/// <summary>Has money of this player and can be stopped by them.</summary>
	public bool IsThief(int persona, Player player) => all.TryGetValue(persona, out Loot loot) && loot.Player == player.name;

	/// <summary>In copper.</summary>
	public int StolenBy(int persona) => all.TryGetValue(persona, out Loot loot) ? loot.Copper : 0;

	public static int PurseOf(Player player) => (int)Math.Min(int.MaxValue, Coins.In(player.inventory, Main.InventoryAmmoSlotsStart));

	/// <summary>So much is asked for: never everything, and never what somebody wears or carries besides money.</summary>
	public static int Wanted(Player player) => (int)Math.Min(Most, PurseOf(player) * Part);

	public override void UpdateSecond()
	{
		if (all.Count > 0)
			Forget();
		pause = Math.Max(0, pause - 1);
		if (++time % Every != 0 || pause > 0 || !PlaceKitConfig.Rules.PeopleMayRob || !Place.State.IsNormal || !Place.Get<Population>().IsShown)
			return;
		foreach (Persona who in Place.Get<Population>().All)
		{
			if (who.Order != null || who.Down > 0 || who.Job.Governs || all.ContainsKey(who.Id) || Urge(who) is not (> 0 and var urge) || Place.Get<Population>().BodyOf(who) is not NPC body)
				continue;
			Player victim = Main.player.FirstOrDefault(player => player.active && !player.dead && player.Distance(body.Center) < Near && PurseOf(player) >= LeastPurse && !War.IsAtWar(player, Place));
			if (victim == null || Main.rand.NextFloat() >= urge * (1 - Math.Max(0, Place.Get<Favour>().Of(victim)) / 100f))
				continue;
			Begin(who, victim);
			return;
		}
	}

	/// <summary>The chance in a minute near a rich player.</summary>
	public static float Urge(Persona who)
	{
		float urge = 0;
		foreach (Trait trait in PlaceContent.All<Stat>().OfType<Trait>())
			urge += trait.Robs(who, who.Get(trait));
		return Math.Clamp(urge, 0, 1);
	}

	public Robbery Begin(Persona who, Player victim)
	{
		pause = Pause;
		return (Robbery)Place.Get<Board>().Post(new Robbery { For = who.Id, Victim = victim.name });
	}

	/// <summary>The money has changed hands.</summary>
	internal void Took(Persona who, Player from, int copper)
	{
		if (copper <= 0 || who == null)
			return;
		all[who.Id] = new Loot(from.name, copper);
		Sync();
		Packets.Tell(from, "Mods.PlaceKit.Mischief.Took", who.Name, Main.ValueToCoins(copper));
	}

	/// <summary>Knocked out: everything lies on the ground.</summary>
	internal void Drop(Persona who, Vector2 where)
	{
		if (!all.Remove(who.Id, out Loot loot))
			return;
		foreach (Item coins in Coins.Of(loot.Copper))
			Item.NewItem(null, new Rectangle((int)where.X - 8, (int)where.Y - 8, 16, 16), coins.type, coins.stack);
		Sync();
	}

	private void Forget()
	{
		foreach ((int id, Loot loot) in all.ToList())
		{
			if (--loot.Left > 0)
				continue;
			all.Remove(id);
			if (Place.Get<Population>().ById(id) is Persona who)
				Place.Get<Economy>().Gain(who, loot.Copper);
			Sync();
		}
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count > 0)
			(tag["thieves"], tag["victims"], tag["money"], tag["left"]) = (all.Keys.ToList(), all.Values.Select(loot => loot.Player).ToList(), all.Values.Select(loot => loot.Copper).ToList(), all.Values.Select(loot => loot.Left).ToList());
	}

	public override void Load(TagCompound tag)
	{
		all.Clear();
		(IList<int> thieves, IList<string> victims, IList<int> money, IList<int> left) = (tag.GetList<int>("thieves"), tag.GetList<string>("victims"), tag.GetList<int>("money"), tag.GetList<int>("left"));
		for (int i = 0; i < thieves.Count; i++)
			all[thieves[i]] = new Loot(victims[i], money[i]) { Left = left[i] };
	}
}

/// <summary>Somebody wants the money of a player: first they say so, then they come running. Whoever gets away or strikes first keeps it.</summary>
public class Robbery : Order
{
	private const int Warns = 6, GivesUp = 45; // Seconds.
	private const float Touch = 40, Beside = 9 * 16;

	private int asked = -1; // Updates since the computer of the player was asked.
	private bool hasWarned;

	/// <summary>Name of the player.</summary>
	public string Victim { get; set; } = "";

	public override float Wish => 96;
	public override bool IsFar => true;
	public override bool Hurries => Age > Warns;

	private Player Player => Main.player.FirstOrDefault(player => player.active && player.name == Victim);

	public override Progress Work(Worker worker)
	{
		if (asked >= 0)
			return ++asked > 180 ? Progress.Impossible : Progress.GoesOn; // For the answer, which ends this.
		if (Age > GivesUp || Player is not { dead: false } player)
			return Progress.Impossible;
		if (!hasWarned)
		{
			hasWarned = true;
			Packets.Tell(player, "Mods.PlaceKit.Mischief.Warns", worker.Persona.Name);
		}
		if (Hurries && player.Distance(worker.NPC.Center) < Touch)
		{
			int copper = Mischief.Wanted(player);
			if (Main.netMode != Terraria.ID.NetmodeID.Server)
				return Finish(player, Coins.Take(player.inventory, Main.InventoryAmmoSlotsStart, copper)) ? Progress.Done : Progress.Impossible;
			asked = 0;
			Packets.SendRob(Place, player, copper);
			return Progress.GoesOn;
		}
		Point feet = player.Bottom.ToTileCoordinates();
		worker.GoTo(Resident.GroundAt(new Point(feet.X, feet.Y - 1)) ?? feet, Hurries ? 14 : Beside);
		return Progress.GoesOn;
	}

	private bool Finish(Player player, int copper)
	{
		Place.Get<Mischief>().Took(Place.Get<Population>().ById(For), player, copper);
		return copper > 0;
	}

	/// <summary>The computer of the player says what was there.</summary>
	internal static void Answer(Place place, Player player, int copper)
	{
		if (place.Get<Board>().All.OfType<Robbery>().FirstOrDefault(order => order.Victim == player.name && order.asked >= 0) is not Robbery order)
			return;
		order.Finish(player, Math.Clamp(copper, 0, Mischief.Most));
		place.Get<Board>().End(order, copper > 0);
	}

	public override Progress WorkUnseen(Persona who) => Progress.Impossible;
	public override void Save(TagCompound tag) => tag["victim"] = Victim;
	public override void Load(TagCompound tag) => Victim = tag.GetString("victim");
}
