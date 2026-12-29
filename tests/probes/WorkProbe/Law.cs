using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Hearts;
using PlaceKit.Law;
using PlaceKit.Layouts;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorkProbe;

// Everything that another mod can add, each as one small class.

public class SangBadly : Deed
{
	public override float Change => -4;
	public override int MostPerDay => 10;
}

/// <summary>Good ones work in the same way.</summary>
public class Honoured : Consequence
{
	public override int Begins => 40;
	public override bool Fits(Place place) => place.Is("yardtown");
}

public class Lawtown : Rank
{
	public override int Height => 1;
	public override int MostPeople => 9;
	public override int MostOfficials => 3;
	public override bool Fits(Place place) => false; // Only given by hand.
}

public class Bailiff : Job
{
	public override string Spot => "yard";
	public override bool IsOfficial => true;
	public override int Seniority => 1;
	public override int Experience => 500;
	public override int[] Weapons => new int[] { ItemID.PlatinumBroadsword };
	public override int[] Gear => new int[] { ItemID.PlatinumHelmet, ItemID.PlatinumChainmail, ItemID.PlatinumGreaves };
	public override IEnumerable<Punishment> Punishments => new Punishment[] { ModContent.GetInstance<Lecture>(), ModContent.GetInstance<Parade>() };
}

/// <summary>An ordinary guard.</summary>
public class Watchman : Job
{
	public override string Spot => "yard";
	public override bool Fights => true;
	public override bool IsGuard => true;
	public override int[] Weapons => new int[] { ItemID.IronBroadsword };
}

public class Judge : Bailiff
{
	public override int Seniority => 2;
}

public class Lecture : Punishment
{
	public static int Given;

	public override Progress Work(Duty duty, Worker worker, Player player)
	{
		if (duty.Worked < 60)
			return Progress.GoesOn;
		Given++;
		return Progress.Done;
	}
}

public class Parade : Lecture
{
	public static bool IsOn;
	public override int People => 3;
	public override float Weight(Place place, Player player, Persona official) => IsOn ? 5 : 0;
}

/// <summary>What a heart could do later: they stand around the player at once, in a row, however far away the player is.</summary>
public class Beam : Approach
{
	public static bool IsOn;
	public static int Begun;
	public override float Weight(Place place, Player player, int count) => IsOn ? 9 : 0;
	public override void OnBegin(Place place, Player player, IReadOnlyList<Persona> group) => Begun = group.Count;
	public override void Lead(Duty duty, Worker worker, Player player) => worker.NPC.Center = player.Center + new Vector2(24 + 40 * duty.Index, 0);
}

/// <summary>What a place thinks of a player, and what follows.</summary>
public partial class Checks
{
	private static Place BuildLawtown(string key, int people = 1)
	{
		Place place = Build(key);
		for (int i = 0; i < people; i++)
			Add<Cook>(place);
		place.Get<Standing>().Rank = ModContent.GetInstance<Lawtown>();
		(Beam.IsOn, Parade.IsOn, Beam.Begun, Lecture.Given) = (false, false, 0, 0);
		return place;
	}

	private static void SetFavour(Place place, int points) => place.Get<Favour>().Change(Main.player[0], points - place.Get<Favour>().Of(Main.player[0]));

	private void CheckFavour()
	{
		Place place = BuildLawtown("favour");
		Player player = Main.player[0];
		var favour = place.Get<Favour>();
		int first = favour.Do<SangBadly>(player), second = favour.Do<SangBadly>(player), third = favour.Do<SangBadly>(player), fourth = favour.Do<SangBadly>(player);
		Say("LA1", $"the points or the limit of a day are wrong: {first} {second} {third} {fourth}", (first, second, third, fourth) == (-4, -4, -2, 0) && favour.Of(player) == -10);
		Say("LA9", "the same deed on one day is not one entry", favour.DeedsOf(player).Count == 1 && favour.DeedsOf(player)[0] == new Favour.Entry("WorkProbe/SangBadly", -10, 0));
		favour.Do<GaveGift>(player, 3);
		Say("LA9", "the entries do not add up to the number", favour.DeedsOf(player).Sum(entry => entry.Points) == favour.Of(player));

		var tag = new TagCompound();
		favour.Save(tag);
		var again = new Favour();
		again.Load(TagIO.Clone(tag));
		Say("LA9", "deeds are lost by saving", again.Of(player) == -7 && again.DeedsOf(player).SequenceEqual(favour.DeedsOf(player)));
		var old = new Favour();
		old.Load(new TagCompound { ["who"] = new List<string> { player.name }, ["much"] = new List<int> { 33 } });
		Say("LA1", "a world from before cannot be read", old.Of(player) == 33 && old.DeedsOf(player).Count == 0);
		var sent = new TagCompound();
		favour.Send(sent);
		Say("LA10", $"players are told more than the number: {string.Join(",", sent.Select(pair => pair.Key))}", sent.Count == 2);

		for (int i = 0; i < 1440 * 2 + 5; i++)
			favour.UpdateSecond();
		Say("LA1", $"after two days it has not become better by itself: {favour.Of(player)}", favour.Of(player) == -2 && favour.DeedsOf(player).Any(entry => entry.Deed == "PlaceKit/TimePassed"));
	}

	private void CheckDamage()
	{
		Place place = BuildLawtown("damage");
		Player player = Main.player[0];
		var favour = place.Get<Favour>();
		int x = Left + 20, y = Floor - 10;
		int Points(int tile, bool isMine = false, bool byPlayer = true)
		{
			SetFavour(place, 0);
			for (int i = 0; i < 20; i++)
			{
				Main.tile[x + i, y].ResetToType((ushort)tile);
				if (isMine)
					typeof(Ground).GetMethod("Note", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { x + i, y });
				void Break() => WorldGen.KillTile(x + i, y, noItem: true);
				if (byPlayer)
					Loot.As(player, Break);
				else
					Break();
			}
			return favour.Of(player);
		}
		int bricks = Points(TileID.GrayBrick), earth = Points(TileID.Dirt), mine = Points(TileID.GrayBrick, isMine: true), others = Points(TileID.GrayBrick, byPlayer: false);
		Say("LA2", $"20 bricks cost {bricks} points", bricks == -5);
		Say("LA2", $"natural ground, own blocks or what others break cost something: {earth} {mine} {others}", earth == 0 && mine == 0 && others == 0);
		SetFavour(place, 0);
		for (int i = 0; i < 4; i++) // A table has six tiles, and is one thing.
		{
			for (int j = 0; j < 3; j++)
				Main.tile[x + j, y + 1].ResetToType(TileID.WoodBlock);
			WorldGen.PlaceObject(x + 1, y, TileID.Tables, true);
			Say("LA2", "there is no table", Main.tile[x, y].TileType == TileID.Tables);
			clock.SetValue(null, Main.GameUpdateCount + 1);
			Loot.As(player, () => WorldGen.KillTile(x, y, noItem: true));
		}
		Say("LA2", $"four tables cost {favour.Of(player)} points", favour.Of(player) == -1);
	}

	private void CheckConsequences()
	{
		Place place = BuildLawtown("outlaw");
		Player player = Main.player[0];
		(Favour favour, Conduct conduct) = (place.Get<Favour>(), place.Get<Conduct>());
		void Now(int points)
		{
			SetFavour(place, points);
			conduct.UpdateSecond();
		}
		Now(-14);
		Say("LA3", "it begins too early", !conduct.Of(player).Any());
		Now(-15);
		Say("LA3", "nobody warns", conduct.Has<Warned>(player) && !conduct.Has<Wanted>(player));
		Now(-10);
		Say("LA3", "it ends at once", conduct.Has<Warned>(player));
		Now(-7);
		Say("LA3", "it never ends", !conduct.Of(player).Any());
		Now(40);
		Say("LA8", "a consequence of another mod does not begin", conduct.Has<Honoured>(player));
		Now(20);
		Say("LA8", "or does not end", !conduct.Has<Honoured>(player));

		Now(-59);
		Say("LA4", "enemies too early", !War.IsAtWar(player, place));
		Now(-60);
		Say("LA4", "the people are no enemies", War.IsAtWar(player, place) && conduct.Has<Outlawed>(player));
		var tag = new TagCompound();
		conduct.Save(tag);
		var again = new Conduct();
		again.Load(TagIO.Clone(tag));
		Say("LA3", "it is lost by saving", again.Has<Outlawed>(player) && again.Has<Warned>(player));
		Now(-30);
		Say("LA4", "they stay enemies", !War.IsAtWar(player, place) && !conduct.Has<Outlawed>(player));
		Now(-80);
		typeof(War).GetMethod("MakePeace", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { place, player });
		for (int i = 0; i < 5; i++)
			conduct.UpdateSecond();
		Say("LA4", $"an apology does not last: {favour.Of(player)}", !War.IsAtWar(player, place) && !conduct.Has<Outlawed>(player) && !conduct.Has<Wanted>(player) && favour.DeedsOf(player).Any(entry => entry.Deed == "PlaceKit/Apologized"));

		var watch = Stopwatch.StartNew();
		for (int i = 0; i < 2000; i++)
			conduct.UpdateSecond();
		Say("LA10", "looking after 200 places, for each second", watch.Elapsed.TotalMilliseconds / 10, 1, "ms");
	}

	private void CheckOfficials()
	{
		Place place = BuildLawtown("officials", 2);
		Player player = Main.player[0];
		var officials = place.Get<Officials>();
		Live(70);
		Say("LA5", $"after a minute there are {officials.All.Count()} instead of 1", officials.All.Count() == 1);
		Live(200);
		Persona[] all = officials.All.ToArray();
		Say("LA5", $"{all.Length} officials instead of 3", all.Length == 3 && officials.Wanted == 3);
		Say("LA5", "one post is never filled", all.Any(who => who.Job is Judge) && all.Any(who => who.Job is Bailiff and not Judge));
		Persona cook = place.Get<Population>().All.First(who => who.Job is Cook);
		Say("LA5", $"they are not stronger or do not wear their armour: {all[0].Get<MaxLife>()} life, {all[0].Outfit.Defense}", all[0].Get<MaxLife>() >= cook.Get<MaxLife>() + 50 && all[0].Outfit.Defense >= 15);
		place.Get<Population>().Remove(all[0]);
		Live(130);
		Say("LA5", "somebody who is gone is replaced at once", officials.All.Count() == 2);

		Live(2, () => Body(all[1], place) != null);
		var talk = new Talk(player, Body(all[1], place), 1);
		var common = new Talk(player, Body(cook, place), 1);
		bool CanHire(Talk with) => PlaceContent.All<Topic>().OfType<Hire>().Any(topic => topic.Fits(with));
		Say("LA6", "they can be hired", !CanHire(talk));
		Say("LA6", "nobody else can be hired", CanHire(common));
	}

	private void CheckPunishment()
	{
		Place place = BuildLawtown("punish");
		Player player = Main.player[0];
		(Favour favour, Officials officials) = (place.Get<Favour>(), place.Get<Officials>());
		for (int i = 0; i < 3; i++)
			officials.TryAppoint();
		Live(3);
		player.Center = new Vector2(Left + 30, Floor).ToWorldCoordinates() - new Vector2(0, 32);
		SetFavour(place, -35);
		Live(3);
		Duty[] sent = place.Get<Board>().All.OfType<Duty>().ToArray();
		Say("LA7", $"{sent.Length} officials come instead of one, or not the highest", sent.Length == 1 && place.Get<Population>().ById(sent[0].For).Job is Judge);
		int time = Live(60, () => !place.Get<Board>().All.OfType<Duty>().Any());
		Note($"punished after {time} s, {favour.Of(player)} points");
		Say("LA7", "the punishment is not carried out, or settles nothing", Lecture.Given == 1 && favour.Of(player) == -15);
		Live(3);
		Say("LA7", "they come again although it is settled", !place.Get<Conduct>().Has<Wanted>(player) && !place.Get<Board>().All.OfType<Duty>().Any());

		// Whoever runs away. They are looked for in vain at the other end, high up.
		typeof(Officials).GetField("resting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(officials, new Dictionary<string, int>());
		player.Center = new Vector2(Left + 30, Floor - 40).ToWorldCoordinates();
		SetFavour(place, -35);
		Live(3);
		Duty duty = place.Get<Board>().All.OfType<Duty>().FirstOrDefault();
		var tag = new TagCompound();
		duty?.Save(tag);
		var again = new Duty();
		again.Load(tag);
		Say("LA7", "an official on the way is lost by saving", duty != null && again.Player == player.name && again.Punishment is Lecture && again.Approach is OnFoot);
		Live(70, () => !place.Get<Board>().All.OfType<Duty>().Any());
		Say("LA7", $"running away costs nothing: {favour.Of(player)}", favour.Of(player) == -43 && Lecture.Given == 1);

		// The parts of other mods: another punishment with three people, and another way to come.
		typeof(Officials).GetField("resting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(officials, new Dictionary<string, int>());
		(Beam.IsOn, Parade.IsOn) = (true, true);
		SetFavour(place, -35);
		Live(2, () => Beam.Begun > 0);
		Say("LA8", $"another approach brings {Beam.Begun} instead of 3", Beam.Begun == 3);
		int near = 0;
		Live(8, () =>
		{
			near = Math.Max(near, officials.All.Count(who => Body(who, place)?.NPC.Distance(player.Center) < 160));
			return false;
		});
		Say("LA8", $"{near} of 3 stand around the player, or it is not done", near == 3 && Lecture.Given == 2 && !place.Get<Board>().All.OfType<Duty>().Any());
		(Beam.IsOn, Parade.IsOn) = (false, false);
	}

	private static void Floored(int from, int to)
	{
		for (int x = from; x <= to; x++)
		{
			for (int y = Floor - 12; y < Floor + 6; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y >= Floor)
					WorldGen.PlaceTile(x, y, TileID.Stone, true, true);
			}
		}
	}

	/// <summary>The captain and the guards: who goes, how they arrive and stand, and that they defend themselves.</summary>
	private void CheckEnforcers()
	{
		Place place = BuildLawtown("enforcers");
		Player player = Main.player[0];
		(Favour favour, Officials officials, Board board, Population people) = (place.Get<Favour>(), place.Get<Officials>(), place.Get<Board>(), place.Get<Population>());
		for (int i = 0; i < 3; i++)
			officials.TryAppoint();
		Persona[] watch = Enumerable.Range(0, 4).Select(_ => Add<Watchman>(place)).ToArray();
		AddAltar(place);
		Live(3);
		void Rested() => typeof(Officials).GetField("resting", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(officials, new Dictionary<string, int>());
		Duty[] Sent(int points)
		{
			foreach (Duty one in board.All.OfType<Duty>().ToList())
				board.End(one, false);
			Rested();
			SetFavour(place, points);
			officials.TrySend(player);
			return board.All.OfType<Duty>().OrderBy(one => one.Index).ToArray();
		}
		bool IsWatch(Duty one) => people.ById(one.For).Job is Watchman;

		Duty[] mild = Sent(-33), bad = Sent(-58);
		Say("LA15", $"not one captain and then guards, more of them when it is worse: {mild.Length} {bad.Length}", mild.Length == 2 && bad.Length == 3 && !IsWatch(bad[0]) && bad.Skip(1).All(IsWatch));
		var guard = new Talk(player, Body(people.ById(bad[1].For), place), 1);
		Say("LA15", "a guard on duty can be hired", !PlaceContent.All<Topic>().OfType<Hire>().Any(topic => topic.Fits(guard)));
		var worker = new Worker(Body(people.ById(bad[1].For), place));
		int Side(Duty one) => Math.Sign(ModContent.GetInstance<Surround>().Stand(one, worker, player).X - (int)(player.Center.X / 16));
		Say("LA14", $"the two others do not stand on both sides of the player: {Side(bad[1])} {Side(bad[2])}", Side(bad[1]) * Side(bad[2]) == -1);
		Persona leader = people.ById(bad[0].For);
		typeof(Persona).GetProperty("Down").SetValue(leader, 100);
		Live(3);
		Say("LA15", "a captain who is knocked out keeps the others waiting for ever", !board.All.OfType<Duty>().Any(one => one.For == leader.Id));
		typeof(Persona).GetProperty("Down").SetValue(leader, 0);
		foreach (Duty one in board.All.OfType<Duty>().ToList())
			board.End(one, false);

		// Far away: only the heart can bring them.
		Floored(220, 290);
		Vector2 far = new Point(255, Floor).ToWorldCoordinates() - new Vector2(0, 24);
		player.Center = far;
		SetFavour(place, 0);
		Live(3);
		Say("LA13", "the people still stand in the village although nobody is near", !people.IsShown);
		(Lecture.Given, Parade.IsOn) = (0, false);
		Duty[] called = Sent(-45);
		int Near() => called.Count(one => people.ById(one.For) is Persona who && people.BodyOf(who) is NPC npc && npc.Distance(far) < 30 * 16);
		Say("LA13", $"the heart does not bring them: {called.Length} sent, {Near()} near", called.Length == 3 && called[0].Approach is HeartCall && Near() == 3);
		Live(2);
		Say("LA13", "they act before the player has seen them", Lecture.Given == 0);
		Live(30, () => !board.All.OfType<Duty>().Any());
		Say("LA13", "it is not done after they have been brought", Lecture.Given == 1);
		Live(2);
		Say("LA13", $"they stay far from home: {Near()}", Near() == 0);
		place.Spots.RemoveAll(spot => spot.Kind == Heart.Spot);
		Say("LA13", "they are brought without a heart", ModContent.GetInstance<HeartCall>().Weight(place, player, 1) == 0);

		// A monster beside a guard who is away from the village.
		player.Center = place.SpotsOf("square").First().World - new Vector2(0, 24);
		SetFavour(place, 0);
		Persona cook = people.All.First(who => who.Job is Cook);
		Live(3);
		Floored(390, 450);
		float Struck(Persona who)
		{
			Body(who, place).NPC.Bottom = new Point(420, Floor).ToWorldCoordinates(8, 0);
			NPC monster = NPC.NewNPCDirect(null, 425 * 16, Floor * 16, NPCID.Zombie);
			(monster.lifeMax, monster.life) = (10000, 10000);
			Live(8);
			float lost = monster.lifeMax - monster.life;
			monster.active = false;
			return lost;
		}
		float byGuard = Struck(watch[0]);
		foreach (Persona who in watch)
			people.Remove(who);
		float byCook = Struck(cook);
		Say("LA16", $"a guard does not defend themselves outside, or everybody does: {byGuard} {byCook}", byGuard > 0 && byCook == 0 && !place.State.IsDangerous);
	}
}
