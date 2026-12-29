using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace PlaceProbe;

/// <summary>Another mod that knows nothing of PlaceKit but its name. This file must not use its types.</summary>
public class CallChecks : ILoadable
{
	private static readonly List<string> diary = new();
	private static bool isOpen;
	private static object added;

	private static Mod Kit => ModLoader.GetMod("PlaceKit");

	public void Load(Mod mod) => added = Kit.Call("AddEvent", mod, "Fair", 3, 0f, (Func<string, bool>)(key => isOpen && key == "test/hamlet"), (Action<string>)(key => diary.Add("begins " + key)), (Action<string, bool?>)((key, won) => diary.Add("ends " + won)));

	public void Unload() { }

	public static void Run(Action<string, string, bool> say, Action<int> seconds)
	{
		const string village = "test/hamlet";
		var info = (Dictionary<string, object>)Kit.Call("PlaceInfo", village);
		var area = (Rectangle)info["area"];
		say("GA10", "a place cannot be found", ((string[])Kit.Call("Places")).Contains(village) && ((string[])Kit.Call("Places", "no such tag")).Length == 0);
		say("GA10", "the place at a point is wrong", Kit.Call("PlaceAt", area.Center.ToVector2() * 16) is string && Kit.Call("PlaceAt", Vector2.Zero) == null);
		say("GA10", $"what is told about a place is wrong: {string.Join(", ", info.Select(one => one.Key + "=" + one.Value))}", info["name"] is string { Length: > 0 } && info["people"] is int && info["state"] is string state && state.StartsWith("PlaceKit/") && info["event"] == null);

		Player player = Main.player[0];
		int before = (int)Kit.Call("Favour", village, player);
		int up = (int)Kit.Call("ChangeFavour", village, player, before > 0 ? -4 : 4), after = (int)Kit.Call("Favour", village, player);
		say("GA10", $"favour is wrong: {before}, {up}, {after}", Math.Abs(up) == 4 && after == before + up);
		Kit.Call("ChangeFavour", village, player, -up);

		say("GA10", $"an event was not added: {added}", added is "PlaceProbe/Fair");
		bool early = (bool)Kit.Call("StartEvent", village, added);
		isOpen = true;
		bool begins = (bool)Kit.Call("StartEvent", village, added);
		object during = ((Dictionary<string, object>)Kit.Call("PlaceInfo", village))["event"];
		seconds(5);
		isOpen = false;
		say("GA10", $"the event goes wrong: {early}, {begins}, {during}, {string.Join(", ", diary)}", !early && begins && during is "PlaceProbe/Fair" && diary.SequenceEqual(new[] { "begins " + village, "ends True" }));

		object[][] wrong = { null, Array.Empty<object>(), new object[] { "Nonsense" }, new object[] { 5 }, new object[] { "Favour", village }, new object[] { "Favour", player, village }, new object[] { "PlaceInfo", "nowhere" }, new object[] { "StartEvent", village, "No/Event" }, new object[] { "AddEvent", ModContent.GetInstance<PlaceProbe>(), "Late", 3, 0f, (Func<string, bool>)(_ => true) } };
		say("GA10", "a wrong call has an answer", wrong.All(call => Kit.Call(call) == null)); // place_test.py looks for the explanations in the log.
	}
}
