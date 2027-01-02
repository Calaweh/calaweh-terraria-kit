using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.Law;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Realms;
using PlaceKit.Roles;
using PlaceKit.Sides;
using PlaceKit.Voices;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PlaceKit.Places;

/// <summary>Lets the host mark places by hand. Runs on the server.</summary>
public class PlaceCommand : ModCommand
{
	private const int Radius = 40, Largest = 400, MostPeople = 50, MostPlan = 60, VoiceWithin = 40;

	private static Point? corner;

	public override CommandType Type => CommandType.World;
	public override string Command => "place";
	public override string Usage => "/place add <name> [radius] [tags ...] | state <state> | people <count> | event [name] | plan start | plan end | tear start | tear end | wall start | wall end | house | rank [rank] | realm [found <name> | join <name> | leave] | offices | voice | orders | economy | trade | bonds | favour [points] | war [place] | peace [place] | remove | list";
	public override string Description => Mod.GetLocalization("Command.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		void Reply(string key, params object[] values) => caller.Reply(Mod.GetLocalization("Command." + key).Format(values), Color.LightGray);

		Player player = caller.Player;
		string word = args.FirstOrDefault() ?? "";
		if (word == "list")
		{
			foreach (Place place in Atlas.All)
				caller.Reply($"{place.DisplayName}: {place.State.DisplayName}, {place.Area.Width} x {place.Area.Height}, {string.Join(" ", place.Tags)}");
			Reply("Count", Atlas.All.Count);
			return;
		}
		if (Main.netMode == NetmodeID.Server && !NetMessage.DoesPlayerSlotCountAsAHost(player.whoAmI))
		{
			caller.Reply(Mod.GetLocalization("OnlyHost").Value);
			return;
		}

		Place here = Atlas.At(player.Center);
		switch (word)
		{
			case "add" when args.Length > 1:
				bool hasRadius = args.Length > 2 && int.TryParse(args[2], out _);
				int radius = hasRadius ? Math.Clamp(int.Parse(args[2]), 1, Largest) : Radius;
				Point center = player.Center.ToTileCoordinates();
				var added = new Place($"player/{Guid.NewGuid():N}")
				{
					Name = args[1],
					Area = new Rectangle(center.X - radius, center.Y - radius, radius * 2, radius * 2),
					Tags = args.Skip(hasRadius ? 3 : 2).ToHashSet(),
				};
				Atlas.Add(added);
				Reply("Added", added.DisplayName);
				break;
			case "remove" when here != null:
				Atlas.Remove(here);
				Reply("Removed", here.DisplayName);
				break;
			case "state" when here != null && args.Length > 1:
				if (PlaceContent.All<PlaceState>().FirstOrDefault(state => state.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase)) is not PlaceState chosen)
				{
					Reply("States", string.Join(", ", PlaceContent.All<PlaceState>().Select(state => state.Name)));
					break;
				}
				Atlas.SetState(here, chosen);
				Reply("State", here.DisplayName, chosen.DisplayName);
				break;
			case "people" when here != null && args.Length > 1 && int.TryParse(args[1], out int count):
				var people = here.Get<Population>();
				for (int i = 0; i < count && people.All.Count < MostPeople; i++)
					people.Add((Job)Main.rand.Next(PlaceContent.All<Job>().ToArray()));
				Reply("People", people.All.Count, here.DisplayName);
				break;
			case "event" when here != null:
				Happening happening = here.Get<Happening>();
				if (args.Length == 1)
					happening.Stop();
				else if (PlaceContent.All<PlaceEvent>().FirstOrDefault(what => what.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase)) is not PlaceEvent wanted || !happening.Start(wanted))
					Reply("Events", string.Join(", ", PlaceContent.All<PlaceEvent>().Where(what => ((PlaceEvent)what).Fits(here)).Select(what => what.Name)));
				break;
			case "plan" or "tear" or "wall" when here != null && args.Length > 1 && args[1] == "start":
				corner = FeetOf(player);
				Reply("CornerSet", word);
				break;
			case "tear" or "wall" when here != null && corner is Point one:
				Rectangle work = Rectangle.Intersect(Between(one, FeetOf(player)), here.Area);
				if (work.Width > MostPlan || work.Height > MostPlan || work.Width < 1 || work.Height < 1)
				{
					Reply("WorkSize", work.Width, work.Height, MostPlan);
					break;
				}
				if (word == "wall" && player.HeldItem.createWall <= 0)
				{
					Reply("NoWall");
					break;
				}
				here.Get<Board>().Post(word == "tear" ? new TearDown { Area = work } : Build.Walls(work, player.HeldItem.createWall));
				corner = null;
				Reply(word == "tear" ? "TearBegins" : "WallBegins", work.Width, work.Height);
				break;
			case "plan" when here != null && corner is Point first:
				Rectangle area = Between(first, FeetOf(player));
				if (area.Width > MostPlan || area.Height > MostPlan || area.Width < 4 || area.Height < 4)
				{
					Reply("PlanSize", area.Width, area.Height, MostPlan);
					break;
				}
				Blueprint plan = Blueprint.Take(area, clears: true);
				for (int x = 0; x < plan.Width; x++)
				{
					for (int y = 0; y < plan.Height; y++)
					{
						if (plan[x, y].Tile >= 0 && TileID.Sets.CanBeSleptIn[plan[x, y].Tile] && plan.CornerOf(x, y) is Rectangle bed && bed.Location == new Point(x, y))
							plan.Spots.Add(new Spot("bed", new Point(x + 1, bed.Bottom)));
					}
				}
				here.Get<Buildings>().Library.Add(plan);
				corner = null;
				Reply("PlanDone", plan.Count, plan.Spots.Count);
				break;
			case "rank" when here != null:
				var standing = here.Get<Standing>();
				if (args.Length > 1)
				{
					if (PlaceContent.All<Rank>().FirstOrDefault(rank => rank.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase)) is not Rank given)
					{
						Reply("Ranks", string.Join(", ", PlaceContent.All<Rank>().Select(rank => rank.Name)));
						break;
					}
					standing.Rank = given;
				}
				Reply("Rank", here.DisplayName, standing.Rank?.DisplayName.Value ?? "-", here.Get<Population>().All.Count, standing.MostPeople);
				if (standing.Rank?.Above(here) is Rank next)
					Reply("NextRank", next.DisplayName.Value, string.Join(", ", standing.Lacks(next).Select(lack => $"{Language.GetOrRegister("Mods.PlaceKit.Lacks." + lack.Key, () => lack.Key)} {lack.Value}")));
				break;
			case "realm" when here != null:
				string name = string.Join(" ", args.Skip(2));
				string task = args.ElementAtOrDefault(1);
				if (task == "leave")
					RealmAtlas.Leave(here);
				else if (task == "found" && name != "")
					RealmAtlas.Found("player/" + Guid.NewGuid().ToString("N"), name, Main.DiscoColor, here);
				else if (task == "join" && RealmAtlas.All.FirstOrDefault(realm => realm.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase)) is Realm wished)
					RealmAtlas.Join(wished, here);
				else if (task != null)
				{
					Reply("Realms", string.Join(", ", RealmAtlas.All.Select(realm => realm.DisplayName)));
					break;
				}
				if (RealmAtlas.Of(here) is Realm its)
					Reply("Realm", its.DisplayName, string.Join(", ", its.Places.Select(one => one.DisplayName)), its.Capital.Place?.DisplayName ?? its.Capital.Key);
				else
					Reply("NoRealm", here.DisplayName);
				break;
			case "house" when here != null:
				Reply(here.Get<Growth>().TryBuild(isWanted: true) ? "HouseBegins" : "HouseNowhere");
				break;
			case "trade" when here != null:
				if (here.Get<Trade>().Send() == null)
					Reply("NoTrade");
				break;
			case "bonds" when here != null:
				NetworkText[] bonds = here.Get<Bonds>().Tell(20).ToArray();
				foreach (NetworkText line in bonds)
					caller.Reply(line.ToString());
				if (bonds.Length == 0)
					caller.Reply(Language.GetTextValue("Mods.PlaceKit.Bonds.Nobody"));
				break;
			case "favour" when here != null:
				var favour = here.Get<Favour>();
				if (args.Length > 1 && int.TryParse(args[1], out int points))
					favour.Change(player, points - favour.Of(player));
				Reply("Favour", here.DisplayName, favour.Of(player), string.Join(", ", here.Get<Conduct>().Of(player).Select(what => what.DisplayName.Value).DefaultIfEmpty("-")), here.Get<Officials>().All.Count(), here.Get<Officials>().Wanted);
				foreach (Favour.Entry entry in favour.DeedsOf(player))
					Reply("Deed", favour.Today - entry.Day, entry.Points.ToString("+0;-0"), PlaceContent.Find<Deed>(entry.Deed)?.DisplayName.Value ?? entry.Deed);
				break;
			case "war" or "peace" when here != null:
				string named = string.Join(" ", args.Skip(1));
				Place enemy = named == "" ? args[0] == "peace" ? here.Get<Wars>().Enemies.FirstOrDefault() : Trade.Neighbours(here).FirstOrDefault() : Atlas.All.FirstOrDefault(place => place != here && place.DisplayName.Equals(named, StringComparison.OrdinalIgnoreCase));
				if (args[0] == "peace" && enemy != null && here.Get<Wars>().IsWith(enemy))
					here.Get<Wars>().MakePeace(enemy);
				else if (args[0] == "war" && enemy != null && here.Get<Wars>().Declare(enemy))
					here.Get<Wars>().March(enemy);
				else
					Reply("NoWar");
				break;
			case "economy" when here != null:
				var money = here.Get<Economy>();
				if (!money.IsActive)
				{
					Reply("NoEconomy", here.DisplayName);
					break;
				}
				static string Coins(int copper) => copper == 0 ? "0" : Main.ValueToCoins(copper);
				Reply("Economy", here.DisplayName, Coins(money.Treasury), money.Rate, Coins(here.Get<Population>().All.Sum(who => who.Coins)), Coins(money.Carried));
				foreach ((string key, DayBook day) in new[] { ("Today", money.Today), ("Yesterday", money.Yesterday) })
					Reply(key, Coins(day.Wages), Coins(day.Meals), Coins(day.Taxes));
				break;
			case "orders" when here != null:
				foreach (Order order in here.Get<Board>().All)
					caller.Reply($"{order.Kind.DisplayName}: {order.DonePart:P0}, {string.Join(", ", order.Workers.Select(id => here.Get<Population>().ById(id)?.DisplayName))}{(order.Missing > 0 ? " - " + Lang.GetItemNameValue(order.Missing) : "")}");
				Reply("Orders", here.Get<Board>().All.Count());
				break;
			case "offices" when here != null:
				foreach (Office office in PlaceContent.All<Office>())
					caller.Reply($"{office.DisplayName}: {string.Join(", ", here.Get<Offices>().HoldersOf(office).Select(who => who.DisplayName).DefaultIfEmpty("-"))} ({here.Get<Offices>().Strength(office):P0})");
				foreach (Faculty faculty in PlaceContent.All<Faculty>())
					caller.Reply($"{faculty.DisplayName}: {faculty.StrengthAt(here):P0}");
				Reply("Offices", here.DisplayName, PlaceContent.All<Office>().Count);
				break;
			case "voice" when Atlas.Nearest(player.Center, distance: VoiceWithin) is Place near: // In front of a gate is often outside.
				Point ground = FeetOf(player) + new Point(0, 1);
				Reply(near.Get<VoicePoints>().Close(ground) ? "VoiceGone" : near.Get<VoicePoints>().Open(ground) ? "Voice" : "VoiceFull", near.DisplayName);
				break;
			case "voice" or "offices" or "remove" or "state" or "people" or "event" or "plan" or "tear" or "wall" or "house" or "rank" or "realm" or "trade" or "bonds" or "favour" or "war" or "peace" or "orders" or "economy" when here == null:
				Reply("Nowhere");
				break;
			default:
				caller.Reply(Usage);
				break;
		}
	}

	private static Rectangle Between(Point one, Point other) => new(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Abs(one.X - other.X) + 1, Math.Abs(one.Y - other.Y) + 1);

	/// <summary>The lowest tile in which the player stands.</summary>
	private static Point FeetOf(Player player) => (player.Bottom - new Vector2(0, 8)).ToTileCoordinates();
}
