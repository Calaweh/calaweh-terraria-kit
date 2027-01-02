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

	// Guards who see enemies ring the bell of their village, or shout without one.
	[DefaultValue(true)]
	public bool AlarmBell;

	// So many enemies at once are enough to ring it.
	[DefaultValue(3)]
	[Range(1, 50)]
	public int AlarmEnemies;

	// One enemy with at least this much life is enough too.
	[DefaultValue(300)]
	[Range(20, 100000)]
	public int AlarmLife;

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

	// Places warn, punish and outlaw players who wreck or steal. How much a place likes a player goes from -100 to 100.
	[DefaultValue(true)]
	public bool PlacesPunish;

	[DefaultValue(-15)]
	[Range(-100, -1)]
	public int WarnAt;

	// Officials come at this number.
	[DefaultValue(-30)]
	[Range(-100, -1)]
	public int PunishAt;

	// Everybody is an enemy at this number.
	[DefaultValue(-60)]
	[Range(-100, -1)]
	public int OutlawAt;

	// So many broken parts of buildings cost one point.
	[DefaultValue(4)]
	[Range(1, 100)]
	public int PartsPerPoint;

	// Points that come back after a day without anything bad.
	[DefaultValue(5)]
	[Range(0, 100)]
	public int ForgivenPerDay;

	// No place has more officials than this, whatever its rank.
	[DefaultValue(5)]
	[Range(0, 20)]
	public int MostOfficials;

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

	// Groups of people without a village in the world at the same time. 0 for none.
	[DefaultValue(20)]
	[Range(0, 200)]
	public int MostBands;

	// Days until work that nobody can do is given up.
	[DefaultValue(3)]
	[Range(1, 30)]
	public int GiveUpWorkAfter;

	// Seconds that a player at war has to hold the square.
	[DefaultValue(60)]
	[Range(10, 600)]
	public int HoldSquareFor;
}
