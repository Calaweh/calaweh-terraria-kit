using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceProbe;

internal sealed class Caller(Player player) : CommandCaller
{
	public string Said = "";
	public CommandType CommandType => CommandType.World;
	public Player Player => player;
	public void Reply(string text, Color color = default) => Said += text;
}

/// <summary>People in a small village in the air: two houses with doors, a square between them and an oven.</summary>
public partial class Recorder
{
	private const int Left = 700, Floor = 130, Width = 90;

	private static Place Build()
	{
		for (int x = Left - 2; x < Left + Width + 2; x++)
		{
			for (int y = Floor - 25; y < Floor + 4; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y >= Floor)
					WorldGen.PlaceTile(x, y, TileID.Stone, true, true);
			}
		}
		foreach (int house in new[] { Left + 5, Left + 65 })
		{
			for (int x = house; x <= house + 14; x++)
				WorldGen.PlaceTile(x, Floor - 7, TileID.WoodBlock, true, true);
			foreach (int side in new[] { house, house + 14 })
			{
				for (int y = Floor - 6; y < Floor - 3; y++)
					WorldGen.PlaceTile(side, y, TileID.WoodBlock, true, true);
				WorldGen.PlaceTile(side, Floor - 1, TileID.ClosedDoor, true, true);
			}
		}
		var place = new Place("test/hamlet")
		{
			Name = "Hamlet",
			Area = new Rectangle(Left, Floor - 25, Width, 29),
			Tags = { "village" },
			Spots =
			{
				new Spot("bed", new Point(Left + 8, Floor)), new Spot("bed", new Point(Left + 15, Floor)), new Spot("bed", new Point(Left + 70, Floor)),
				new Spot("oven", new Point(Left + 30, Floor)), new Spot("square", new Point(Left + 45, Floor)),
			},
		};
		Atlas.Add(place);
		return place;
	}

	private static void SetHour(float hour)
	{
		Main.dayTime = hour is >= 4.5f and < 19.5f;
		Main.time = (Main.dayTime ? hour - 4.5f : (hour + 24 - 19.5f) % 24) * 3600;
	}

	private static IEnumerable<Resident> Bodies(Place place) => place.Get<Population>().All.Select(persona => place.Get<Population>().BodyOf(persona)?.ModNPC as Resident).Where(body => body != null);

	/// <summary>Damage draws numbers, and a server has no letters for them unless it knows that it is one.</summary>
	private static void AsServer(Action action)
	{
		int mode = Main.netMode;
		Main.netMode = NetmodeID.Server;
		action();
		Main.netMode = mode;
	}

	/// <summary>Lets the people live for some seconds. The time of day stands still.</summary>
	private static void Live(Place place, int seconds)
	{
		for (int i = 0; i < seconds * 60; i++)
		{
			PathKit.Game.Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			AsServer(() => Bodies(place).ToList().ForEach(body => body.NPC.UpdateNPC(body.NPC.whoAmI)));
			if (i % 60 == 0)
				Atlas.UpdateSecond(place);
		}
	}

	private void CheckPeople()
	{
		Place place = Build();
		var people = place.Get<Population>();
		Player player = Main.player[One];
		(bool day, double time, bool rain) = (Main.dayTime, Main.time, Main.raining);
		player.Center = new Vector2(100, 100) * 16;
		Main.player[Two].Center = player.Center;
		Main.netMode = NetmodeID.Server; // Numbers over the heads need letters, which a server does not have.
		Main.raining = false;

		Persona baker = people.Add(Get<Baker>(), temper: Get<Friendly>()), old = people.Add(Get<Resting>(), temper: Get<Shy>()), watch = people.Add(Get<Watch>(), temper: Get<Friendly>());
		Say("V1", "two people have the same name or bed", people.All.Select(p => p.Name).Distinct().Count() == 3 && people.All.Select(p => p.Bed).Distinct().Count() == 3);
		Say("V1", "a name is missing", people.All.All(p => p.DisplayName.Length > 0 && !p.DisplayName.Contains("Mods.")));
		Seconds(place, 5);
		Say("V8", "people stand around although nobody is near", !Bodies(place).Any());

		SetHour(10);
		player.Center = place.Center;
		Live(place, 2);
		Say("V2", "people do not appear when a player comes", Bodies(place).Count() == 3 && Bodies(place).All(body => body.Persona != null && body.Home == place));
		Resident Body(Persona persona) => (Resident)people.BodyOf(persona).ModNPC;
		string Doing() => string.Join(" ", Bodies(place).Select(body => body.Habit.Name));
		bool At(Persona persona, string kind, int number = 0) => Math.Abs(Body(persona).NPC.Center.X / 16 - 0.5f - place.SpotsOf(kind).ElementAt(number).Tile.X) < 2;
		Say("V3", "nobody works in the morning: " + Doing(), Body(baker).Habit is Work && Body(old).Habit is Stroll && At(baker, "oven"));

		// The way home leads through a door.
		SetHour(23);
		Live(place, 60);
		Say("V3", "people do not go to bed at night: " + Doing(), Bodies(place).All(body => body.Habit is Sleep && body.HasArrived));
		Say("V4", "people sleep in the wrong bed", people.All.All(persona => At(persona, "bed", persona.Bed)));
		Say("V4", "doors stay open", new[] { 5, 19, 65, 79 }.All(x => Main.tile[Left + x, Floor - 1].TileType == TileID.ClosedDoor));
		SetHour(10);
		float farthest = 0, before = Body(baker).NPC.Center.X;
		for (int i = 0; i < 40 * 60; i++)
		{
			PathKit.Game.Paths.Planner?.Update(1000); // Every way at once: what happens must not depend on how fast this computer is.
			Body(baker).NPC.UpdateNPC(Body(baker).NPC.whoAmI);
			farthest = Math.Max(farthest, Math.Abs(Body(baker).NPC.Center.X - before));
			before = Body(baker).NPC.Center.X;
		}
		Say("V4", "the baker does not come out of the house by foot", At(baker, "oven") && farthest < 16);

		SetHour(12.5f);
		Live(place, 60);
		Say("V3", "people do not meet at noon: " + Doing(), Bodies(place).All(body => body.Habit is Meet && Math.Abs(body.NPC.Center.X / 16 - Left - 45) < 9));
		SetHour(10);
		(Main.raining, int surface) = (true, (int)Main.worldSurface);
		Live(place, 3);
		Say("V3", "people stay in the rain: " + Doing(), Bodies(place).All(body => body.Habit is Shelter));
		Main.raining = false;
		Atlas.SetState<Party>(place);
		for (int i = 0; i < 70; i++)
		{
			foreach (Resident body in Bodies(place).ToList())
				body.NPC.UpdateNPC(body.NPC.whoAmI);
		}
		Say("V3", "a habit of another mod does not work: " + Doing(), Bodies(place).All(body => body.Habit is Dance));

		// Danger.
		Atlas.SetState<Attacked>(place);
		NPC goblin = Appear<Attacker>(new Vector2(Left + 40, Floor - 3) * 16);
		goblin.Bottom = new Vector2(Left + 40, Floor) * 16;
		Member.Join(goblin, Side.Group("raiders"));
		place.Get<Relations>().Declare(Side.Group("raiders"), lasting: true);
		Live(place, 30);
		Say("V3", "people do not hide: " + Doing(), Body(old).Habit is Hide && Body(old).HasArrived);
		Say("V10", "the watch does not fight: " + Doing(), Body(watch).Habit is Defend && goblin.life < goblin.lifeMax);
		goblin.active = false;
		Live(place, 2);
		Say("V10", "the watch fights against nobody: " + Doing(), Body(watch).Habit is Hide);

		// Those who would rather hide.
		Live(place, 15); // Until he is at home.
		Body(baker).NPC.life = Body(baker).NPC.lifeMax;
		goblin = Raider(Body(baker).NPC.Bottom + new Vector2(30, 0));
		goblin.damage = 0;
		Live(place, 3);
		Say("V11", "somebody with an enemy at the bed does not fight back: " + Doing(), Body(baker).Habit is Defend && goblin.life < goblin.lifeMax);
		Say("V11", "the shy fight: " + Doing(), Body(old).Habit is Hide);
		Body(baker).NPC.life = 10;
		Live(place, 2);
		Say("V11", "somebody who is badly hurt goes on fighting: " + Doing(), Body(baker).Habit is Hide);
		goblin.active = false;
		Persona archer = people.Add(Get<Archer>(), temper: Get<Friendly>());
		Seconds(place, 1);
		NPC shooter = people.BodyOf(archer);
		shooter.Bottom = new Vector2(Left + 34, Floor) * 16;
		goblin = Raider(new Vector2(Left + 50, Floor) * 16);
		float nearest = float.MaxValue;
		bool isSafe = true;
		for (int i = 0; i < 5 * 60; i++)
		{
			AsServer(() => shooter.UpdateNPC(shooter.whoAmI));
			foreach (Projectile arrow in Main.projectile.Where(arrow => arrow.active && arrow.type == ProjectileID.WoodenArrowFriendly))
			{
				isSafe &= !arrow.GetGlobalProjectile<Thrown>().CanHitPlayer(arrow, player);
				AsServer(() => arrow.Update(arrow.whoAmI));
			}
			nearest = Math.Min(nearest, shooter.Distance(goblin.Center));
		}
		Say("V11", "arrows do not hit: " + Body(archer).Habit.Name, Body(archer).Habit is Shoot && goblin.life < goblin.lifeMax);
		Say("V11", "the archer walks up to the enemy", nearest > 10 * 16);
		Say("V11", "arrows can hit players at peace", isSafe);
		goblin.active = false;
		people.Remove(archer);
		Seconds(place, 2);

		NPC Raider(Vector2 ground)
		{
			NPC raider = Appear<Attacker>(ground);
			raider.Bottom = ground;
			Member.Join(raider, Side.Group("raiders"));
			return raider;
		}

		NPC hurt = people.BodyOf(old);
		hurt.SimpleStrikeNPC(9999, 1);
		Say("V9", "somebody dies", hurt.active && hurt.life > 0 && Body(old).IsDown);
		Live(place, 4);
		Say("V9", "somebody who fell stays", people.BodyOf(old) == null && old.Down > 0 && people.All.Count == 3);
		Atlas.SetState<Calm>(place);
		Seconds(place, 721);
		Say("V9", "nobody comes back the next day", old.Down == 0 && people.BodyOf(old) != null);

		CheckTalk(place, baker, player, Body(baker));

		// Saving.
		var tag = new TagCompound();
		people.Save(tag);
		tag = TagIO.Clone(tag);
		tag.GetList<TagCompound>("people")[0]["job"] = "GoneMod/Wizard";
		people.Load(tag);
		var again = new TagCompound();
		people.Save(again);
		Say("V2", "people are lost by saving", people.All.Count == 3 && people.All[1].Name == old.Name && people.All[1].Seed == old.Seed && people.All[2].Job is Watch && people.All[2].Bed == watch.Bed);
		Say("V2", "a job of a missing mod is lost", people.All[0].Job is Resting && again.GetList<TagCompound>("people")[0].GetString("job") == "GoneMod/Wizard");
		Seconds(place, 1);
		Say("V2", "people are doubled after loading", Main.npc.Count(npc => npc.active && npc.ModNPC is Resident) == 3);

		var caller = new Caller(player);
		Main.netMode = NetmodeID.SinglePlayer; // On a server only the host may do it.
		Get<PlaceCommand>().Action(caller, "", new[] { "people", "2" });
		Main.netMode = NetmodeID.Server;
		Say("V1", "the command does not add people: " + caller.Said, people.All.Count == 5 && caller.Said.Contains('5'));

		// How much it costs.
		for (int i = 0; i < 45; i++)
			people.Add(Get<Resting>());
		SetHour(10);
		Live(place, 3);
		Resident[] all = Bodies(place).ToArray();
		// The fastest of several rounds, because other programs also use the processor.
		double Measure() => Enumerable.Range(0, 25).Min(_ =>
		{
			System.Threading.Thread.Sleep(60); // .NET improves code that runs often, but in the background and only after a while.
			long begin = Stopwatch.GetTimestamp();
			for (int i = 0; i < 100; i++)
			{
				foreach (Resident body in all)
					body.NPC.UpdateNPC(body.NPC.whoAmI);
			}
			return Stopwatch.GetElapsedTime(begin).TotalMilliseconds / 100;
		});
		Say("V8", $"{all.Length} people, time per update with the work of the game", Measure(), 1.5, "ms");
		foreach (Resident body in all)
			body.NPC.active = false;
		player.Center = new Vector2(100, 100) * 16;
		Seconds(place, 1);
		Say("V8", "people stay after the player left", !Main.npc.Any(npc => npc.active && npc.ModNPC is Resident));
		// The fastest of several rounds here too, with the same pauses. Each is long enough for the work that comes once in a minute.
		double unseen = Enumerable.Range(0, 15).Min(_ =>
		{
			System.Threading.Thread.Sleep(60);
			long start = Stopwatch.GetTimestamp();
			Seconds(place, 100);
			return Stopwatch.GetElapsedTime(start).TotalMilliseconds / 100;
		});
		Say("V8", "50 people while nobody is near, time per second", unseen, 0.05, "ms");

		(Main.dayTime, Main.time, Main.raining) = (day, time, rain);
	}

	private void CheckTalk(Place place, Persona baker, Player player, Resident body)
	{
		Main.netMode = NetmodeID.SinglePlayer;
		SetHour(14);
		string Key(string line) => "Mods.PlaceKit.Remarks." + line;
		bool IsFrom(string text, string remark, int lines) => Enumerable.Range(1, lines).Any(i => text == new Talk(player, body, 0).Fill(Terraria.Localization.Language.GetText(Key($"{remark}.Line{i}"))));
		(string First, string Second) Buttons()
		{
			(string first, string second) = ("", "");
			body.SetChatButtons(ref first, ref second);
			return (first, second);
		}
		string Press(bool isFirst)
		{
			string shop = null;
			body.OnChatButtonClicked(isFirst, ref shop);
			Say("V5", "a shop opens", shop == null);
			return Main.npcChatText;
		}
		string Title(string mod, string topic) => Terraria.Localization.Language.GetTextValue($"Mods.{mod}.Topics.{topic}.Title");
		string Greet() => body.GetChat();

		player.GetModPlayer<Memory>().LoadData(new TagCompound());
		// Greetings are picked by chance: many of them, so that only the weights decide. Hunger or tiredness may take a part.
		int first = Enumerable.Range(0, 200).Count(_ => IsFrom(Greet(), "FirstMeeting", 3));
		Say("V6", $"the first meeting is like any other: {first} of 200, {place.State.Name}, {baker.Trouble}", first > 100 && player.GetModPlayer<Memory>().TimesMet(place, baker) == 1);
		var tag = new TagCompound();
		player.GetModPlayer<Memory>().SaveData(tag);
		tag["times"] = new List<int> { 9 };
		player.GetModPlayer<Memory>().LoadData(TagIO.Clone(tag));
		string[] later = Enumerable.Range(0, 30).Select(_ => Greet()).ToArray();
		Say("V6", "an old friend is a stranger", player.GetModPlayer<Memory>().TimesMet(place, baker) == 9 && later.Any(text => IsFrom(text, "OldFriend", 3)) && !later.Any(text => IsFrom(text, "FirstMeeting", 3)));
		Say("V5", "a text has gaps", later.All(text => text.Length > 3 && !text.Contains('{') && !text.Contains("Mods.")));

		// Everything is in the menu at once, and one click is enough.
		Greet();
		List<Topic> Topics() => Conversation.TopicsWith(body).ToList();
		string[] titles = Topics().Select(topic => topic.Title.Value).ToArray();
		Say("V5", "topics are missing: " + string.Join(", ", titles), titles.SequenceEqual(new[] { "AskWork", "AskPlace", "AskPeople", "AskOrders", "AskNeighbours", "AskBag", "", "HaggleGently", "HaggleHard", "HireDigger", "HireWoodcutter", "HireFighter", "HireGuard", "Fight" }.Select(name => name == "" ? Title("PlaceProbe", "AskBread") : Title("PlaceKit", name))));
		Say("V12", "the buttons of the game are still in the way", Buttons() == ("", ""));
		Say("V12", "a topic stands in the wrong column", Topics().All(topic => topic.Group == (topic is Hire or PlaceKit.Life.Bargain ? TopicGroup.Work : topic is PlaceKit.People.Fight or Apologize ? TopicGroup.Peace : TopicGroup.Chat)));
		foreach (Topic topic in Topics().Where(topic => topic is not PlaceKit.People.Fight))
		{
			Conversation.Choose(topic);
			string answer = Main.npcChatText; // For hiring, this is the question with the price.
			Say("V5", $"no answer to {topic.Title.Value}: {answer}", answer.Length > 3 && !answer.Contains('{') || topic.Name == "AskBread" || topic is AskWork); // The probe has no texts.
			Say("V12", $"{topic.Name} asks at the wrong time", topic.Question == null == (Conversation.Asked == null));
			if (Conversation.Asked != null)
				Press(false); // No, thank you.
			Say("V12", $"{topic.Name} is still asked after No", Conversation.Asked == null && !baker.IsHired);
		}

		// War is asked twice.
		Topic Of<T>() => Topics().Find(topic => topic is T);
		Conversation.Choose(Of<PlaceKit.People.Fight>());
		Say("R7", "one click is enough for a war", !War.IsAtWar(player, place) && Conversation.Asked is PlaceKit.People.Fight);
		Press(false);
		Say("R7", "a war begins after No", !War.IsAtWar(player, place));
		Conversation.Choose(Of<PlaceKit.People.Fight>());
		Conversation.Choose(Of<PlaceKit.People.Fight>());
		Say("R7", "clicking twice at the same place is enough for a war", !War.IsAtWar(player, place));
		Press(true);
		Say("R7", "war cannot be declared by talking", War.IsAtWar(player, place));
		Say("V5", "people are friendly in a war", Enumerable.Range(0, 10).All(_ => IsFrom(Greet(), "AtWar", 2)) && Topics().Single() is Apologize);
		player.inventory[0] = new Item(ItemID.GoldCoin, 5);
		Conversation.Choose(Of<Apologize>());
		bool still = War.IsAtWar(player, place);
		Press(true);
		Say("R8", "an apology by talking does not work", still && !War.IsAtWar(player, place) && Topics()[0].Title.Value == titles[0]);
		Main.netMode = NetmodeID.Server;
		Atlas.SetState<Calm>(place);
	}
}
