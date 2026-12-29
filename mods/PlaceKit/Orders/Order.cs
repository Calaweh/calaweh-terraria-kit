using System;
using System.Collections.Generic;
using System.Linq;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>Waits: something is missing, others may do something else first. Impossible: nobody can do this.</summary>
public enum Progress { GoesOn, Done, Waits, Impossible }

/// <summary>
/// Something to do at a place: build a house, dig for ore, bring goods. Post it on the <see cref="Board"/> of the place, and somebody who can do it takes it.
/// A new kind of work is one class; nothing has to be registered. What is done should be seen from the world itself, so that others can go on after a break.
/// </summary>
public abstract class Order : PlaceContent
{
	public Place Place { get; internal set; }

	/// <summary>The registered object of this class, which has the texts.</summary>
	public Order Kind { get; internal set; }

	/// <summary>Seconds since it was posted.</summary>
	public int Age { get; internal set; }

	/// <summary>Seconds until somebody tries it again.</summary>
	public int Pause { get; internal set; }

	/// <summary>The item without which it cannot go on, or 0.</summary>
	public int Missing { get; set; }

	/// <summary>Those who are doing it now. Not saved: after a break they are chosen again.</summary>
	public List<int> Workers { get; } = new();

	/// <summary>Only this person may do it. 0 for anybody.</summary>
	public int For { get; init; }

	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	public virtual int MostWorkers => 1;

	/// <summary>Against the other habits: 24 is normal work, 50 sleep, 100 danger.</summary>
	public virtual float Wish => 30;

	/// <summary>Leads away from the place. Then they are not hidden when nobody is there.</summary>
	public virtual bool IsFar => false;

	/// <summary>Runs instead of walking.</summary>
	public virtual bool Hurries => false;

	/// <summary>Whoever digs through the ground on the way closes the hole behind them. False leaves a tunnel.</summary>
	public virtual bool ClosesWay => true;

	/// <summary>Key of another place whose enemies are theirs too in the meantime.</summary>
	public virtual string Helps => null;

	/// <summary>Key of another place to which they go in order to fight.</summary>
	public virtual string Attacks => null;

	/// <summary>0 for never. Whoever has the highest number takes it.</summary>
	public virtual float Suits(Persona who) => 1;

	/// <summary>Called in every update while somebody does it. Only where the world is calculated.</summary>
	public abstract Progress Work(Worker worker);

	/// <summary>Once per second and person while no player is near and nobody has a body.</summary>
	public virtual Progress WorkUnseen(Persona who) => Progress.GoesOn;

	/// <summary>From 0 to 1.</summary>
	public virtual float DonePart => 0;

	/// <summary>It has just been posted, or loaded with the world. So calling it twice must do no harm.</summary>
	public virtual void OnPosted() { }

	public virtual void OnEnd(bool isDone) { }

	public virtual void Save(TagCompound tag) { }
	public virtual void Load(TagCompound tag) { }

	public override void SetStaticDefaults() => _ = DisplayName;

	public bool IsRunning => Place?.Get<Board>().All.Contains(this) == true;

	internal TagCompound SaveAll()
	{
		var tag = new TagCompound { ["kind"] = Kind.FullName, ["age"] = Age, ["for"] = For };
		Save(tag);
		return Kind.Stamp(tag);
	}

	/// <returns>Null when its mod is missing or older than the world.</returns>
	internal static Order LoadAll(TagCompound tag)
	{
		if (Find<Order>(tag.GetString("kind")) is not Order kind || !kind.Renew(tag))
			return null;
		var order = (Order)Activator.CreateInstance(kind.GetType());
		(order.Kind, order.Age) = (kind, tag.GetInt("age"));
		typeof(Order).GetProperty(nameof(For)).SetValue(order, tag.GetInt("for"));
		order.Load(tag);
		return order;
	}
}

/// <summary>All orders of a place, and who does them. Only where the world is calculated; players ask for it in a conversation.</summary>
public class Board : PlaceData
{
	private const int PauseAfterWaiting = 20, Day = 1440; // Seconds.

	private readonly List<Order> all = new();
	private readonly List<TagCompound> unknown = new(); // Kept until their mod is back.

	public IReadOnlyList<Order> All => all;

	public Order Post(Order order)
	{
		(order.Place, order.Kind) = (Place, order.Kind ?? All<Order>().Cast<Order>().First(kind => kind.GetType() == order.GetType()));
		all.Add(order);
		order.OnPosted();
		return order;
	}

	public void End(Order order, bool isDone)
	{
		if (!all.Remove(order))
			return;
		foreach (int id in order.Workers.ToList())
			Leave(Place.Get<Population>().ById(id));
		Ground.TakeBack(order);
		order.OnEnd(isDone);
	}

	/// <summary>Gives it to this person now, and not only in the next second.</summary>
	internal void Give(Persona who, Order order)
	{
		Leave(who);
		who.Order = order;
		order.Workers.Add(who.Id);
	}

	/// <summary>Somebody does no longer do what they did. Others may go on.</summary>
	public void Leave(Persona who)
	{
		if (who?.Order == null)
			return;
		who.Order.Workers.Remove(who.Id);
		who.Order = null;
	}

	public override void UpdateSecond()
	{
		var people = Place.Get<Population>();
		foreach (Order order in all.ToList())
		{
			(order.Age, order.Pause) = (order.Age + 1, Math.Max(0, order.Pause - 1));
			order.Workers.RemoveAll(id => people.ById(id) is not { Down: 0 } who || who.Order != order);
			if (order.Age > PlaceKitConfig.Rules.GiveUpWorkAfter * Day && order.Workers.Count == 0)
				End(order, false);
		}
		if (all.Count == 0)
			return;
		foreach (Persona who in people.All)
		{
			if (who.Order == null && who.Down == 0 && !who.IsAway)
				Choose(who);
			if (who.Order is Order mine && people.BodyOf(who) == null)
				Judge(who, mine, mine.WorkUnseen(who));
		}
	}

	private void Choose(Persona who)
	{
		Order best = null;
		float highest = 0;
		foreach (Order order in all)
		{
			if (order.Pause > 0 || order.Workers.Count >= order.MostWorkers || order.For != 0 && order.For != who.Id)
				continue;
			float suits = order.Suits(who) * order.Wish;
			if (suits > highest)
				(best, highest) = (order, suits);
		}
		if (best == null)
			return;
		who.Order = best;
		best.Workers.Add(who.Id);
	}

	/// <summary>What <see cref="Order.Work"/> said.</summary>
	internal void Judge(Persona who, Order order, Progress progress)
	{
		switch (progress)
		{
			case Progress.Done:
				End(order, true);
				break;
			case Progress.Impossible:
				End(order, false);
				break;
			case Progress.Waits:
				order.Pause = PauseAfterWaiting;
				Leave(who);
				break;
		}
	}

	public override void Save(TagCompound tag)
	{
		if (all.Count + unknown.Count > 0)
			tag["orders"] = all.Select(order => order.SaveAll()).Concat(unknown).ToList();
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		all.Clear();
		unknown.Clear();
		foreach (TagCompound saved in tag.GetList<TagCompound>("orders"))
		{
			if (Order.LoadAll(saved) is Order order)
				Post(order);
			else
				unknown.Add(saved);
		}
	}
}
