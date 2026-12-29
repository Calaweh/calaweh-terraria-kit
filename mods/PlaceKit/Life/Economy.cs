using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.IO;

namespace PlaceKit.Life;

/// <summary>What came in and went out in one day, in copper.</summary>
public record struct DayBook(int Wages, int Meals, int Taxes)
{
	internal readonly int[] ToArray() => new[] { Wages, Meals, Taxes };
	internal static DayBook From(int[] saved) => saved.Length == 3 ? new(saved[0], saved[1], saved[2]) : default;
}

/// <summary>
/// The money of a place: the treasury pays for work, people pay for meals and taxes, and all of it comes back to the treasury.
/// Only while somebody lives there whose job <see cref="Job.Governs"/>; without them everything is shared, as in a small village.
/// No money is made or lost inside: the treasury, the bag of the tax collector and the purses are always as much as was given to the place, see <see cref="Issued"/>. Only trade with others changes that. Only where the world is calculated.
/// </summary>
public class Economy : PlaceData
{
	public const string Hall = "hall";
	public static int Wage => PlaceKitConfig.Rules.WagePerHour;
	public static int Meal => PlaceKitConfig.Rules.MealPrice;
	public static int LowestRate => PlaceKitConfig.Rules.LowestTax;
	public static int HighestRate => Math.Max(LowestRate, PlaceKitConfig.Rules.HighestTax); // Percent of what somebody owns, once a day.
	private const int StartForEach = 12_500, HourLength = 60, RateStep = 5;
	private const int DayAtLeast = 900; // Seconds. Shorter than from one evening to the next morning, longer than a working day.
	private const int LowDays = 2, HighDays = 3; // Days of wages in the treasury, between which the rate stays.

	private int sinceDay = DayAtLeast;

	public int Treasury { get; private set; }

	/// <summary>Collected, and not yet brought to the hall.</summary>
	public int Carried { get; private set; }

	/// <summary>In percent.</summary>
	public int Rate { get; private set; } = 15;

	/// <summary>All the money that was given to this place, without what it has spent outside. 0 before it has an economy.</summary>
	public int Issued { get; private set; }

	public DayBook Today { get; private set; }
	public DayBook Yesterday { get; private set; }

	private IReadOnlyList<Persona> People => Place.Get<Population>().All;

	private bool hasBegun; // It may have spent everything since then.

	public bool IsActive => hasBegun && People.Any(who => who.Job.Governs);

	/// <summary>Everything there is. The same as <see cref="Issued"/>, or something is wrong.</summary>
	public int Total => Treasury + Carried + People.Sum(who => who.Coins);

	/// <summary>What a full day of work costs.</summary>
	public int DailyWages => (int)People.Sum(who => Math.Clamp(who.Job.Ends - who.Job.Begins, 0, 24) * Wage);

	public override void UpdateSecond()
	{
		if (!hasBegun && People.Any(who => who.Job.Governs))
			(hasBegun, Issued, Treasury) = (true, StartForEach * People.Count, StartForEach * People.Count);
		sinceDay = Math.Min(sinceDay + 1, DayAtLeast);
	}

	/// <summary>There is less than in the beginning, and not enough for the next wages.</summary>
	internal bool IsPoor => Total < StartForEach * People.Count && Treasury < DailyWages * LowDays;

	/// <summary>Money that leaves the place, for example to a merchant.</summary>
	/// <returns>False when there is not enough.</returns>
	internal bool Spend(int copper)
	{
		if (Treasury < copper)
			return false;
		(Treasury, Issued) = (Treasury - copper, Issued - copper);
		return true;
	}

	/// <summary>Money that comes from outside, such as a fine.</summary>
	public void Receive(int copper) => Earn(copper);

	internal void Earn(int copper) => (Treasury, Issued) = (Treasury + copper, Issued + copper);

	/// <summary>Somebody buys something outside with their own money.</summary>
	internal bool PayAlone(Persona who, int copper)
	{
		if (who.Coins < copper)
			return false;
		Gain(who, -copper);
		return true;
	}

	/// <summary>Somebody gets money from outside, or loses it.</summary>
	internal void Gain(Persona who, int copper)
	{
		who.Coins += copper;
		if (hasBegun)
			Issued += copper;
	}

	/// <summary>Somebody worked for some seconds.</summary>
	/// <param name="isAtPost">At the place of their own job. There the governor decides about the taxes, once a day.</param>
	internal void Work(Persona who, int seconds, bool isAtPost)
	{
		if (!IsActive)
			return;
		if (isAtPost && who.Job.Governs && sinceDay >= DayAtLeast)
			BeginDay();
		who.Worked += seconds;
		int hours = who.Worked / HourLength;
		who.Worked %= HourLength;
		for (; hours > 0; hours--)
		{
			// With little money everybody gets less, instead of some getting nothing.
			int pay = (int)Math.Min(Wage, Treasury / People.Count);
			(Treasury, who.Coins) = (Treasury - pay, who.Coins + pay);
			Today = Today with { Wages = Today.Wages + pay };
		}
	}

	/// <summary>Whoever has less pays less. Nobody stays hungry.</summary>
	internal void PayMeal(Persona who)
	{
		if (!IsActive)
			return;
		int price = Math.Min(Meal, who.Coins);
		(Treasury, who.Coins) = (Treasury + price, who.Coins - price);
		Today = Today with { Meals = Today.Meals + price };
	}

	private void BeginDay()
	{
		(sinceDay, Yesterday, Today) = (0, Today, default);
		int daily = DailyWages;
		int change = Treasury < daily * LowDays ? RateStep : Treasury > (long)daily * HighDays ? -RateStep : 0;
		int wanted = Rate + change;
		if (People.FirstOrDefault(who => who.Job.Governs) is Persona governor)
		{
			foreach (Trait trait in PlaceContent.All<Stat>().OfType<Trait>())
				wanted = trait.ChangeTax(wanted, governor.Get(trait));
		}
		Rate = Math.Clamp(wanted, LowestRate, HighestRate);
		foreach (Persona who in People)
			who.Owes = (int)((long)who.Coins * Rate / 100);
		var board = Place.Get<Board>();
		if (People.Any(who => who.Owes > 0) && !board.All.Any(order => order is CollectTaxes))
			board.Post(new CollectTaxes());
	}

	/// <summary>Takes what somebody owes. It is on the way until <see cref="Deliver"/>.</summary>
	internal void Collect(Persona who)
	{
		int tax = Math.Min(who.Owes, who.Coins);
		(who.Owes, who.Coins, Carried) = (0, who.Coins - tax, Carried + tax);
		Today = Today with { Taxes = Today.Taxes + tax };
	}

	internal void Deliver() => (Treasury, Carried) = (Treasury + Carried, 0);

	/// <summary>Somebody moves away. Their money stays.</summary>
	internal void Leave(Persona who) => (Treasury, who.Coins, who.Owes) = (Treasury + who.Coins, 0, 0);

	/// <summary>The world was closed, and everybody did what they always do.</summary>
	internal void CatchUp(int seconds)
	{
		if (!IsActive || seconds < DayAtLeast)
			return;
		BeginDay();
		foreach (Persona who in People)
			Collect(who);
		Deliver();
	}

	public override void Save(TagCompound tag)
	{
		if (!hasBegun)
			return;
		(tag["issued"], tag["treasury"], tag["carried"], tag["rate"], tag["since"]) = (Issued, Treasury, Carried, Rate, sinceDay);
		(tag["today"], tag["yesterday"]) = (Today.ToArray(), Yesterday.ToArray());
	}

	public override void Send(TagCompound tag) { }

	public override void Load(TagCompound tag)
	{
		if (!tag.ContainsKey("issued"))
			return;
		hasBegun = true;
		(Issued, Treasury, Carried, Rate, sinceDay) = (tag.GetInt("issued"), tag.GetInt("treasury"), tag.GetInt("carried"), tag.GetInt("rate"), tag.GetInt("since"));
		(Today, Yesterday) = (DayBook.From(tag.GetIntArray("today")), DayBook.From(tag.GetIntArray("yesterday")));
	}
}

/// <summary>Walks to everybody who owes taxes, and brings the money to the hall. How much is still owed is known by the people themselves.</summary>
public class CollectTaxes : Order
{
	private const int Patience = 60 * 30, Way = 60 * 150, LookAgain = 90; // Updates.
	private const int UnseenEach = 4; // Seconds for one person while nobody is near.
	private const float Near = 56, SameFloor = 40, Far = 320; // Pixels.

	private readonly HashSet<int> missed = new();
	private int target, time, limit, all;
	private bool isSecondRound, isFar;

	public override float Wish => 32;

	/// <summary>Only on long ways, or the round lasts until the night.</summary>
	public override bool Hurries => isFar;

	private Economy Money => Place.Get<Economy>();
	private Population People => Place.Get<Population>();

	/// <summary>The governor only goes when there is nobody else for it.</summary>
	public override float Suits(Persona who) => who.Job.Collects ? 3 : who.Job.Governs && !People.All.Any(other => other.Job.Collects && other.Down == 0) ? 1 : 0;

	public override float DonePart => all == 0 ? 0 : 1 - People.All.Count(who => who.Owes > 0) / (float)all;

	public override void OnPosted() => all = People.All.Count(who => who.Owes > 0);

	private static bool CanPay(Persona who) => who is { Owes: > 0, Down: 0, IsAway: false };

	public override Progress Work(Worker worker)
	{
		if (worker.Persona.Owes > 0)
			Money.Collect(worker.Persona);
		foreach (Persona who in People.All) // Whoever is passed on the way pays then, and need not be walked to.
		{
			if (CanPay(who) && People.BodyOf(who) is NPC passed && IsWithReach(passed.Center - worker.NPC.Center))
				Money.Collect(who);
		}
		time++;
		if (People.ById(target) is not Persona next || !CanPay(next) || People.BodyOf(next) is not NPC body)
		{
			next = Next(worker.NPC.Center);
			if (next == null && missed.Count > 0 && !isSecondRound)
			{
				isSecondRound = true;
				missed.Clear();
				next = Next(worker.NPC.Center);
			}
			if (next == null)
				return Bring(worker);
			(target, time, limit) = (next.Id, 0, Patience + 2 * Distance(People.BodyOf(next).Center, worker.NPC.Center)); // People walk about one pixel in an update.
			return Progress.GoesOn;
		}
		Vector2 away = body.Center - worker.NPC.Center;
		isFar = Distance(body.Center, worker.NPC.Center) > Far;
		if (time > limit)
		{
			missed.Add(next.Id);
			(target, time) = (0, 0);
		}
		else if (time % LookAgain == 1 && Resident.GroundAt(body.Bottom.ToTileCoordinates() - new Point(0, 1)) is Point ground) // They move.
			worker.Body.GoTo(ground); // Not with the steps of the worker: nobody digs through a house for taxes.
		return Progress.GoesOn;
	}

	private Persona Next(Vector2 from) => People.All.Where(who => CanPay(who) && !missed.Contains(who.Id) && People.BodyOf(who) != null)
		.MinBy(who => Distance(People.BodyOf(who).Center, from));

	private static bool IsWithReach(Vector2 away) => Math.Abs(away.X) < Near && Math.Abs(away.Y) < SameFloor;

	/// <summary>In pixels. Storeys are climbed, which takes longer.</summary>
	private static int Distance(Vector2 one, Vector2 other) => (int)(Math.Abs(one.X - other.X) + 3 * Math.Abs(one.Y - other.Y));

	private Progress Bring(Worker worker)
	{
		if (target != 0)
			(target, time) = (0, 0);
		if (Money.Carried > 0 && Place.SpotsOf(Economy.Hall).Select(spot => (Point?)spot.Tile).FirstOrDefault() is Point hall && time < Way)
		{
			Vector2 away = hall.ToWorldCoordinates(8, 0) - worker.NPC.Bottom;
			if (Math.Abs(away.X) > Near || Math.Abs(away.Y) > SameFloor)
			{
				if (time % LookAgain == 1)
					worker.Body.GoTo(hall);
				return Progress.GoesOn;
			}
		}
		worker.Body.GoTo(null);
		Money.Deliver();
		return Progress.Done;
	}

	public override Progress WorkUnseen(Persona who)
	{
		if (++time % UnseenEach != 0)
			return Progress.GoesOn;
		if (People.All.FirstOrDefault(CanPay) is Persona next)
		{
			Money.Collect(next);
			return Progress.GoesOn;
		}
		Money.Deliver();
		return Progress.Done;
	}
}

/// <summary>Asks the one who governs how the place is doing.</summary>
public class AskMoney : ServerTopic
{
	public override float Order => 1.5f;
	public override bool Fits(Talk talk) => base.Fits(talk) && talk.Job.Governs;

	public override NetworkText Serve(Talk talk, int price, out bool works)
	{
		works = true;
		var money = talk.Place.Get<Economy>();
		static (int Gold, int Silver) Split(int copper) => (copper / 10_000, copper / 100 % 100);
		((int gold, int silver), DayBook day) = (Split(money.Treasury), money.Today);
		return Say("Money", gold, silver, money.Rate, day.Wages / 100, day.Meals / 100, day.Taxes / 100);
	}
}
