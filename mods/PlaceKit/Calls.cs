using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;

namespace PlaceKit;

/// <summary>
/// What other mods can ask with <see cref="Mod.Call"/>, without a reference to PlaceKit. Only types of the game and of .NET go in and out, and a place is named by its key.
/// The commands and their names never change; new ones may be added. A wrong call says in the log what is wrong and returns null.
/// </summary>
internal static class Calls
{
	private sealed record Command(string Usage, int Least, Func<Arguments, object> Answer);

	private sealed class WrongCall(string message) : Exception(message);

	private static readonly Dictionary<string, Command> commands = new(StringComparer.OrdinalIgnoreCase)
	{
		["Places"] = new("Places, [string tag] -> string[] keys", 0, a => Atlas.All.Where(place => a.Count == 0 || place.Is(a.Get<string>(0))).Select(place => place.Key).ToArray()),
		["PlaceAt"] = new("PlaceAt, Vector2 world -> string key, or null when there is none", 1, a => Atlas.At(a.Get<Vector2>(0))?.Key),
		["PlaceInfo"] = new("PlaceInfo, string key -> Dictionary<string, object> with name, area (Rectangle, in tiles), tags (string[]), state, event (or null), people (int), rank (or null)", 1, a => InfoOf(a.Place(0))),
		["Favour"] = new("Favour, string key, Player player -> int from -100 to 100", 2, a => a.Place(0).Get<Favour>().Of(a.Get<Player>(1))),
		["ChangeFavour"] = new("ChangeFavour, string key, Player player, int points -> int points that were added. Only in single player or on the server, elsewhere 0", 3, a => Change(a.Place(0).Get<Favour>(), a.Get<Player>(1), a.Get<int>(2))),
		["StartEvent"] = new("StartEvent, string key, string \"Mod/Event\" -> bool. Only in single player or on the server, elsewhere false", 2, a => a.Place(0).Get<Happening>().Start(PlaceContent.Find<PlaceEvent>(a.Get<string>(1)) ?? throw new WrongCall($"there is no event \"{a.Get<string>(1)}\""))),
		["AddEvent"] = new("AddEvent, Mod yours, string name, int seconds, float chancePerDay, Func<string, bool> fits, [Action<string> begins], [Action<string, bool?> ends] -> string \"Mod/Event\". Only in the Load of your mod", 5, a => Add(a)),
	};

	public static object Answer(object[] given)
	{
		string name = given?.Length > 0 ? given[0] as string : null;
		Command command = name == null ? null : commands.GetValueOrDefault(name);
		try
		{
			if (command == null)
				throw new WrongCall($"there is no command \"{(given?.Length > 0 ? given[0] : null) ?? "null"}\"");
			var arguments = new Arguments(given);
			if (arguments.Count < command.Least)
				throw new WrongCall($"values after the name: {arguments.Count}, but {command.Least} are needed");
			return command.Answer(arguments);
		}
		catch (WrongCall problem)
		{
			ModContent.GetInstance<PlaceKit>().Logger.Error($"Mod.Call: {problem.Message}. Usage: {command?.Usage ?? string.Join("; ", commands.Values.Select(one => one.Usage))}");
			return null;
		}
	}

	private static Dictionary<string, object> InfoOf(Place place) => new()
	{
		["name"] = place.DisplayName,
		["area"] = place.Area,
		["tags"] = place.Tags.ToArray(),
		["state"] = place.State.FullName,
		["event"] = place.Get<Happening>().Event?.FullName,
		["people"] = place.Get<Population>().All.Count,
		["rank"] = place.Get<Standing>().Rank?.FullName,
	};

	private static int Change(Favour favour, Player player, int points)
	{
		int before = favour.Of(player);
		favour.Change(player, points);
		return favour.Of(player) - before;
	}

	private static string Add(Arguments a)
	{
		if (a.Get<int>(2) <= 0)
			throw new WrongCall("the event must last at least one second");
		var added = new CalledEvent(a.Get<string>(1), a.Get<int>(2), a.Get<float>(3), a.Get<Func<string, bool>>(4), a.Get<Action<string>>(5, true), a.Get<Action<string, bool?>>(6, true));
		try
		{
			a.Get<Mod>(0).AddContent(added);
		}
		catch (Exception error) // Too late, or the name is used twice.
		{
			throw new WrongCall("the event could not be added: " + error.Message);
		}
		return added.FullName;
	}

	private sealed class Arguments(object[] given)
	{
		public int Count => given.Length - 1;

		public T Get<T>(int number, bool mayBeMissing = false)
		{
			object value = number < Count ? given[number + 1] : null;
			if (value is T right)
				return right;
			if (value == null && mayBeMissing)
				return default;
			if (value is IConvertible && value is not string && (typeof(T) == typeof(int) || typeof(T) == typeof(float)))
				return (T)Convert.ChangeType(value, typeof(T), System.Globalization.CultureInfo.InvariantCulture); // A byte or a double is meant as well.
			throw new WrongCall($"value {number + 1} must be a {typeof(T)}, but it is {(value == null ? "null" : "a " + value.GetType())}");
		}

		public Place Place(int number) => Atlas.Find(Get<string>(number)) ?? throw new WrongCall($"there is no place \"{Get<string>(number)}\"");
	}
}

/// <summary>An event that another mod has added with <see cref="Calls"/>. Its texts are in the language files of that mod, like those of any event.</summary>
[Autoload(false)]
internal sealed class CalledEvent(string name, int seconds, float chance, Func<string, bool> fits, Action<string> begins, Action<string, bool?> ends) : PlaceEvent
{
	public override string Name => name;

	public override bool Fits(Place place) => fits(place.Key);
	public override float ChancePerDay(Place place) => chance;
	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[] { new Lasting(seconds) };
	public override void OnBegin(Place place) => begins?.Invoke(place.Key);
	public override void OnEnd(Place place, bool? won) => ends?.Invoke(place.Key, won);
}
