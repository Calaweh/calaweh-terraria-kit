using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Boats;
using WorldTravel.Lands;
using WorldTravel.Machines;
using WorldTravel.Worlds;

namespace WorldTravel.Powers;

/// <summary>Finds people and spots by a word, and brings the player there. Only alone: the people and the time belong to the server.</summary>
public class Guide : ModPlayer
{
	private const int Settle = 60, LongestSearch = 900; // Updates: until the world is ready, and until somebody appears.
	private const int Near = 12;

	/// <summary>What is still to be done. Static, so that it goes on in the next world.</summary>
	private static Preparation wanted;
	private static string target;
	private static int wait, searched;

	/// <summary>How often each word was asked for, so that the next time shows the next one.</summary>
	private static readonly Dictionary<string, int> asked = new();

	private static string Say(string key, params object[] values) => ModContent.GetInstance<WorldTravel>().GetLocalization("Guide." + key).Format(values);

	/// <summary>All spots with this name in this world: the work of people, a kind of spot, or a village by its name or kind.</summary>
	/// <remarks>People are first searched where they live, because far from the player they have no body.</remarks>
	public static List<(Point Tile, Place Place, Persona Who)> Find(string word)
	{
		bool Matches(params string[] names) => names.Any(name => name.Replace(" ", "").Equals(word, StringComparison.OrdinalIgnoreCase));
		var found = new List<(Point, Place, Persona)>();
		foreach (Place place in Atlas.All)
		{
			foreach (Persona who in place.Get<Population>().All.Where(who => Matches(who.Job.Name, who.Job.DisplayName.Value, who.DisplayName)))
			{
				if (Entrance(place, who.Job.Spot) is Point home)
					found.Add((home, place, who));
			}
		}
		if (found.Count > 0)
			return found;
		foreach (Place place in Atlas.All)
		{
			if (Matches(place.DisplayName) || place.Tags.Any(tag => Matches(tag)))
			{
				if (Entrance(place, "square") is Point middle)
					found.Add((middle, place, null));
				continue;
			}
			found.AddRange(place.Spots.Where(spot => Matches(spot.Kind)).Select(spot => (spot.Tile, place, (Persona)null)));
		}
		if (found.Count == 0 && Matches("pier") && Voyage.PierOn(1) is Point pier)
			found.Add((pier, null, null));
		if (found.Count == 0 && Matches("winch") && Elevators.All.Count > 0)
			found.Add((Elevators.All[0].Winch + new Point(Near / 2, 4), null, null));
		return found;
	}

	private static Point? Entrance(Place place, string spot) => place.SpotsOf(spot).Concat(place.SpotsOf("square")).Concat(place.Spots).Select(one => (Point?)one.Tile).FirstOrDefault();

	/// <summary>False when nothing here has this name.</summary>
	public static bool Go(string word)
	{
		if (Find(word).Count == 0)
			return false;
		(target, wait, searched) = (word, 0, 0);
		asked[word] = asked.GetValueOrDefault(word, -1) + 1;
		return true;
	}

	/// <summary>Travels first, when it has to be in another world.</summary>
	public static void Prepare(Preparation what)
	{
		(wanted, target, wait) = (what, null, 0);
		if (what.IsAtHome && SubworldSystem.Current != null)
			SubworldSystem.Exit();
		else if (what.World != null && SubworldSystem.Current?.Name != what.World)
			Sailor.SailTo(TravelCommand.Find(what.World));
	}

	public override void OnEnterWorld() => wait = Settle;

	public override void PostUpdate()
	{
		if (Player.whoAmI != Main.myPlayer || Main.netMode != NetmodeID.SinglePlayer || wait-- > 0)
			return;
		wait = 0;
		if (wanted is Preparation now && (now.World == null || SubworldSystem.Current?.Name == now.World) && !(now.IsAtHome && SubworldSystem.Current != null))
		{
			wanted = null;
			now.Apply(Player);
			if (now.Target != null && !Go(now.Target))
				Main.NewText(Say("Nowhere", now.Target), Color.LightGray);
			Main.NewText(Mod.GetLocalization("Ready." + now.Name).Value, Color.Gold);
		}
		if (target != null)
			Search();
	}

	private void Search()
	{
		var all = Find(target);
		if (all.Count == 0)
		{
			target = null;
			return;
		}
		(Point tile, Place place, Persona who) = all[asked.GetValueOrDefault(target) % all.Count];
		NPC body = who == null ? null : place.Get<Population>().BodyOf(who);
		if (searched++ == 0 && body == null)
			Bring(tile.ToWorldCoordinates(8, 0));
		if (who != null && body == null && searched < LongestSearch)
			return; // They appear when a player is near.
		if (body != null)
		{
			Bring(body.Bottom);
			Main.NewText(Say("Person", who.DisplayName, who.Job.DisplayName.Value), Color.Gold);
		}
		target = null;
	}

	private static void Bring(Vector2 feet)
	{
		if (TeleportAim.TryFindSpace(feet, Near, out Vector2 place))
			TeleportAim.Teleport(place);
	}

	/// <summary>Sets the clock, in hours of the day.</summary>
	public static void SetTime(float hour)
	{
		const float dawn = 4.5f, dusk = 19.5f;
		Main.dayTime = hour >= dawn && hour < dusk;
		Main.time = (Main.dayTime ? hour - dawn : (hour - dusk + 24) % 24) * 3600;
	}

	public override void Unload() => asked.Clear();
}

/// <summary><c>/go Mayor</c>. The same word again shows the next one.</summary>
public class GoCommand : ModCommand
{
	public override string Command => "go";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/go <job, village or spot>";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = string.Join("", args);
		if (Main.netMode != NetmodeID.SinglePlayer)
			caller.Reply(Mod.GetLocalization("Guide.Alone").Value);
		else if (word == "" || !Guide.Go(word))
			caller.Reply(Mod.GetLocalization("Guide.Which").Format(string.Join(", ", Atlas.All.SelectMany(place => place.Get<Population>().All).Select(who => who.Job.DisplayName.Value).Concat(Atlas.All.Select(place => place.DisplayName)).Distinct())), Color.LightGray);
	}
}

/// <summary><c>/time night</c> or <c>/time 14</c>.</summary>
public class TimeCommand : ModCommand
{
	private static readonly Dictionary<string, float> names = new(StringComparer.OrdinalIgnoreCase) { ["morning"] = 7, ["noon"] = 12, ["evening"] = 19, ["night"] = 22 };

	public override string Command => "time";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/time <morning | noon | evening | night | 0-23>";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = args.FirstOrDefault() ?? "";
		if (Main.netMode != NetmodeID.SinglePlayer)
			caller.Reply(Mod.GetLocalization("Guide.Alone").Value);
		else if (names.TryGetValue(word, out float hour) || int.TryParse(word, out int number) && number is >= 0 and < 24 && (hour = number) >= 0)
		{
			Guide.SetTime(hour);
			caller.Reply(Mod.GetLocalization("Guide.Time").Format(hour), Color.Gold);
		}
		else
			caller.Reply(Usage, Color.LightGray);
	}
}
