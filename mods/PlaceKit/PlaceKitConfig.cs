using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace PlaceKit;

/// <summary>The rules. The server decides.</summary>
public class PlaceKitConfig : Settings
{
	public static PlaceKitConfig Rules => ModContent.GetInstance<PlaceKitConfig>();

	// Whether players may attack the people of a place at all.
	[DefaultValue(true)]
	public bool PlayersMayAttack;

	// Seconds that an attacker has to stay away until there is peace again.
	[DefaultValue(120)]
	[Range(10, 3600)]
	public int PeaceAfter;

	// Seconds that people are angry afterwards. A day has 1440.
	[DefaultValue(1440)]
	[Range(0, 14400)]
	public int GrudgeSeconds;

	// What an apology costs, in silver coins.
	[DefaultValue(200)]
	[Range(0, 10000)]
	public int ApologySilver;

	// When off, people are only knocked out and stand up again.
	[DefaultValue(false)]
	public bool PeopleCanDie;

	// People dig through natural ground when there is no other way, and when somebody pays them for it.
	[DefaultValue(true)]
	public bool PeopleMayDig;

	// People repair their buildings, with material out of their storehouse.
	[DefaultValue(true)]
	public bool PeopleRepair;

	[DefaultValue(true)]
	public bool PeopleCanBeHired;

	// Somebody with a bad character may rob a player who carries much money. They say so before, and whoever knocks them out gets all of it back.
	[DefaultValue(true)]
	public bool PeopleMayRob;

	// Places with enough food and material build new houses, and somebody moves in.
	[DefaultValue(true)]
	public bool PlacesGrow;

	// Places send goods to each other, and guards to friends in danger.
	[DefaultValue(true)]
	public bool PlacesTrade;

	// Places that dislike each other very much go to war, a day after a warning. Buildings stay as they are.
	[DefaultValue(true)]
	public bool PlacesMayFight;

	// A place is lost for good when enemies destroy its heart. When off, a heart cannot be destroyed.
	[DefaultValue(true)]
	public bool PlacesCanFall;

	// How much a heart can take. It heals within three days.
	[DefaultValue(6000)]
	[Range(100, 100000)]
	public int HeartLife;

	// The flag also takes back the blocks that players dug out themselves during the danger, and the people put them back.
	[DefaultValue(false)]
	public bool TakeBackOwnDigging;

	// Money, in copper coins: for an hour of work, and for one meal. 100 are one silver coin.
	[DefaultValue(200)]
	[Range(0, 10000)]
	public int WagePerHour;

	[DefaultValue(600)]
	[Range(0, 10000)]
	public int MealPrice;

	// Percent of what somebody owns, once a day. The mayor chooses between these two.
	[DefaultValue(5)]
	[Range(0, 100)]
	public int LowestTax;

	[DefaultValue(25)]
	[Range(0, 100)]
	public int HighestTax;

	// Percent of the usual price for work that a player pays for.
	[DefaultValue(100)]
	[Range(10, 1000)]
	public int HirePrices;

	// A place does not grow by itself beyond this.
	[DefaultValue(20)]
	[Range(1, 50)]
	public int MostPeople;

	// Days until work that nobody can do is given up.
	[DefaultValue(3)]
	[Range(1, 30)]
	public int GiveUpWorkAfter;

	// Seconds that a player at war has to hold the square.
	[DefaultValue(60)]
	[Range(10, 600)]
	public int HoldSquareFor;
}
