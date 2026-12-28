using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using PlaceKit;
using PlaceKit.Events;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceProbe;

/// <summary>Checks the rules in a real world on the server, then does what place_test.py writes into a file. Only with PLACES set.</summary>
public partial class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("PLACES");
	private readonly List<string> lines = new();
	private bool isDone;
	private const int One = 0, Two = 1; // Players of the checks.

	private static T Get<T>() where T : class => ModContent.GetInstance<T>();

	private static void Save(string name, string text)
	{
		File.WriteAllText($"{Folder}/{name}.new", text);
		File.Move($"{Folder}/{name}.new", $"{Folder}/{name}", true);
	}

	private void Say(string requirement, string what, bool right) => lines.Add($"{requirement}|{what}|{(right ? 0 : 1)}|0|");
	private void Say(string requirement, string what, double value, double limit, string unit) => lines.Add(FormattableString.Invariant($"{requirement}|{what}|{value:F4}|{limit}|{unit}"));

	public override void PostUpdateEverything()
	{
		if (Folder == null)
			return;
		// The server marks everybody without a connection as gone, so the checks need the places of two real players.
		if (!isDone && Main.player.Count(player => player.active) < 2)
			return;
		if (!isDone)
		{
			isDone = true;
			Say("R2", "a place made by code is missing", Atlas.All.Count == 1 && Atlas.All[0].Is("camp") && Atlas.All[0].DisplayName == "Camp");
			AsOwner();
			Save("owner.txt", string.Join("\n", lines));
		}
		string order = Folder + "/order.txt";
		if (Main.GameUpdateCount % 5 != 0)
			return;
		if (File.Exists(order))
		{
			string[] words = File.ReadAllText(order).Split(' ');
			File.Delete(order);
			Obey(words[0], words.Skip(1).ToArray());
		}
		Save("state.json", JsonSerializer.Serialize(new
		{
			places = Atlas.All.ToDictionary(place => place.Key, place => new { place.Id, state = place.State.Name, enemies = place.Get<Relations>().Enemies, angry = Main.player.Where(p => p.active && place.Get<Relations>().HoldsGrudge(Side.Of(p))).Select(p => p.name) }),
			people = Main.npc.Where(npc => npc.active && npc.ModNPC is Person and not Attacker).ToDictionary(npc => npc.whoAmI, npc => npc.life),
			happening = Atlas.Find("PlaceProbe/Camp")?.Get<Happening>() is { Event: PlaceEvent what } now ? $"{what.Name} {now.PhaseNumber} {now.Count.Now}" : "",
			residents = Main.npc.Where(npc => npc.active && npc.ModNPC is Resident).ToDictionary(npc => npc.whoAmI, npc => npc.life),
			down = Atlas.All.Sum(place => place.Get<Population>().All.Count(persona => persona.Down > 0)),
			here = Main.player.Where(p => p.active).ToDictionary(p => p.name, p => p.GetModPlayer<PlacePlayer>().Here?.Key),
		}));
	}

	private static void Obey(string word, string[] rest)
	{
		Place camp = Atlas.Find("PlaceProbe/Camp");
		switch (word)
		{
			case "person":
				NPC npc = NPC.NewNPCDirect(null, Main.spawnTileX * 16, Main.spawnTileY * 16, ModContent.NPCType<Person>());
				Member.Join(npc, camp);
				break;
			case "people":
				camp.Get<Relations>().SetFearsWild(false); // A slime that passes by would look like damage from a player.
				for (int i = 0; i < 3; i++)
					camp.Get<Population>().Add(ModContent.GetInstance<Baker>());
				break;
			case "party":
				Atlas.SetState<Party>(camp);
				break;
			case "raid":
				(Raid.Goals, Raid.Seconds) = (() => new Beat(), 2);
				camp.Get<Happening>().Start<Raid>();
				break;
			case "stop":
				camp.Get<Happening>().Stop();
				break;
			case "add":
				Atlas.Add(new Place("PlaceProbe/New") { Name = "New", Area = new Rectangle(100, 100, 20, 20) });
				break;
			case "remove":
				Atlas.Remove(Atlas.Find("PlaceProbe/New"));
				break;
			case "patience":
				PlaceKitConfig.Rules.PeaceAfter = int.Parse(rest[0]);
				break;
			case "forbid":
				PlaceKitConfig.Rules.PlayersMayAttack = false;
				break;
		}
	}

	private void AsOwner()
	{
		(int me, int mode) = (Main.myPlayer, Main.netMode);
		Player[] before = Main.player.ToArray();
		try
		{
			for (int i = 0; i < Main.maxPlayers; i++)
				Main.player[i] = new Player { whoAmI = i, active = i is One or Two, statLife = 100, name = "Owner" + (i - One) };
			(Main.myPlayer, Main.netMode) = (One, NetmodeID.SinglePlayer);
			CheckPlaces();
			CheckRelations();
			CheckAttacks();
			CheckPeople();
			CheckEvents();
			CheckEconomy();
		}
		catch (Exception e)
		{
			Say("R4", "error: " + e.ToString().Replace('\n', ' ').Replace('|', ' '), false);
		}
		finally
		{
			Main.netMode = NetmodeID.Server;
			foreach (Place place in Atlas.All.Where(place => place.Key.StartsWith("test")).ToList())
				Atlas.Remove(place);
			foreach (NPC npc in Main.npc)
				npc.active = npc.active && npc.ModNPC is not (Person or Resident);
			foreach (Projectile projectile in Main.projectile)
				projectile.active = false;
			(Main.myPlayer, Main.netMode) = (me, mode);
			before.CopyTo(Main.player, 0);
		}
	}

	private static Place New(string name, int x, int y, int size, params string[] tags)
	{
		var place = new Place("test/" + name) { Name = name, Area = new Rectangle(x, y, size, size), Tags = tags.ToHashSet() };
		return Atlas.Add(place) ? place : null;
	}

	private static void Seconds(Place place, int count)
	{
		for (int i = 0; i < count; i++)
			Atlas.UpdateSecond(place);
	}

	private void CheckPlaces()
	{
		Place town = New("town", 500, 200, 100, "village"), house = New("house", 520, 220, 10, "house"), far = New("far", 1500, 200, 50, "village", "harbor");
		Say("R1", "the wrong place is found", Atlas.At(501, 201) == town && Atlas.At(525, 225) == house && Atlas.At(499, 201) == null && Atlas.At(600, 200) == null && Atlas.At(599, 299) == town);
		Say("R1", "the nearest is wrong", Atlas.Nearest(new Vector2(1400, 210) * 16, "village") == far && Atlas.Nearest(new Vector2(700, 210) * 16, "village") == town
			&& Atlas.Nearest(new Vector2(700, 210) * 16, "harbor") == far && Atlas.Nearest(new Vector2(700, 210) * 16, "village", 50) == null && Atlas.Nearest(new Vector2(530, 225) * 16) is not null);
		Say("R1", "the same key can be used twice", New("town", 1, 1, 5) == null);

		Listener.Heard.Clear();
		Player player = Main.player[One];
		foreach (int x in new[] { 510, 525, 700 })
		{
			player.Center = new Vector2(x, 225) * 16;
			PlayerLoader.PostUpdate(player);
		}
		Say("R1", "coming and going is not heard", Listener.Heard.SequenceEqual(new[] { "entered test/town Owner0", "left test/town Owner0", "entered test/house Owner0", "left test/house Owner0" }));

		Listener.Heard.Clear();
		Atlas.SetState<Party>(town);
		Atlas.SetState<Party>(town);
		Say("R3", "a state of another mod does not work", town.State is Party && Listener.Heard.SequenceEqual(new[] { "Calm Party" }));
		Seconds(town, 1);
		bool still = town.State is Party;
		Seconds(town, 1);
		Say("R3", "a state does not end on time", still && town.State is Calm);

		// Saving, also with something from a mod that is missing.
		town.Get<Visits>().Count = 7;
		town.Get<Relations>().Declare(Side.Group("goblins"), lasting: true);
		Atlas.SetState<Party>(far);
		var tag = new TagCompound();
		Get<Atlas>().SaveWorldData(tag);
		TagCompound first = tag.GetList<TagCompound>("places").First(saved => saved.GetString("key") == "test/town");
		first["state"] = "GoneMod/Magic";
		first.GetCompound("data")["GoneMod/Gold"] = new TagCompound { ["gold"] = 5 };
		int count = Atlas.All.Count;
		for (int i = 0; i < 2; i++) // Saved again without the mod.
		{
			tag = TagIO.Clone(tag);
			Get<Atlas>().ClearWorld();
			Get<Atlas>().LoadWorldData(tag);
			tag = new TagCompound();
			Get<Atlas>().SaveWorldData(tag);
		}
		town = Atlas.Find("test/town");
		first = tag.GetList<TagCompound>("places").First(saved => saved.GetString("key") == "test/town");
		Say("R4", "places are lost by saving", Atlas.All.Count == count && town.Area == new Rectangle(500, 200, 100, 100) && town.Is("village") && Atlas.At(525, 225).Name == "house" && Atlas.Find("PlaceProbe/Camp").SpotsOf("fire").Single().Tile == new Point(Main.spawnTileX, Main.spawnTileY));
		Say("R4", "what a place knows is lost by saving", town.Get<Visits>().Count == 7 && town.Get<Relations>().IsEnemy(Side.Group("goblins")) && Atlas.Find("test/far").State is Party);
		Say("R4", "what belongs to a missing mod is lost", town.State is Calm && first.GetString("state") == "GoneMod/Magic" && first.GetCompound("data").GetCompound("GoneMod/Gold").GetInt("gold") == 5);

		for (int i = 0; i < 1000; i++)
			New("many" + i, 50 + i % 40 * 60, 50 + i / 40 * 30, 25, "many");
		long found = 0;
		const int Questions = 20_000;
		// The fastest of several rounds, because other programs also use the processor.
		double time = Enumerable.Range(0, 25).Min(_ =>
		{
			System.Threading.Thread.Sleep(20);
			long start = Stopwatch.GetTimestamp();
			for (int i = 0; i < Questions; i++)
				found += Atlas.At(50 + i * 7 % 2400, 50 + i * 13 % 750) == null ? 0 : 1;
			return Stopwatch.GetElapsedTime(start).TotalMicroseconds / Questions;
		});
		Say("R1", "1000 places, time to ask what is here", time, 0.5, "us");
		Say("R1", "nothing was found", found > 0);
		foreach (Place many in Atlas.All.Where(place => place.Is("many")).ToList())
			Atlas.Remove(many);
	}

	private void CheckRelations()
	{
		Place town = Atlas.Find("test/town"), far = Atlas.Find("test/far");
		Relations relations = town.Get<Relations>();
		(Player one, Player two) = (Main.player[One], Main.player[Two]);
		one.Center = two.Center = town.Center;

		Say("R5", "there is war without a reason", !War.IsAtWar(one, town) && !Side.AreEnemies(Side.Of(one), Side.Of(town)) && !Side.AreEnemies(Side.Of(far), Side.Of(town)));
		War.Ask(town);
		Say("R7", "war cannot be declared", War.IsAtWar(one, town) && town.State is Alert);
		Say("R7", "others are dragged into the war", !War.IsAtWar(two, town) && !War.IsAtWar(one, far));
		far.Get<Relations>().Declare(Side.Of(town), lasting: true);
		Say("R5", "two places cannot fight each other", Side.AreEnemies(Side.Of(town), Side.Of(far)) && Side.AreEnemies(Side.Of(far), Side.Of(town)) && !Side.AreEnemies(Side.Of(far), Side.Of(one)));

		int patience = PlaceKitConfig.Rules.PeaceAfter;
		Seconds(town, patience + 5);
		Say("R8", "the war ends although the enemy is there", War.IsAtWar(one, town));
		one.Center = new Vector2(1200, 200) * 16;
		Seconds(town, patience - 1);
		bool still = War.IsAtWar(one, town);
		Seconds(town, 1);
		Say("R8", "the war does not end after the enemy left", still && !War.IsAtWar(one, town) && relations.HoldsGrudge(Side.Of(one)));
		Say("R8", "a war of a group ends by itself", relations.IsEnemy(Side.Group("goblins")));
		Seconds(town, PlaceKitConfig.Rules.GrudgeSeconds);
		Say("R10", "nobody ever forgives", !relations.HoldsGrudge(Side.Of(one)));

		War.Ask(town);
		Say("R7", "war can be declared from far away", !War.IsAtWar(one, town));
		one.Center = town.Center;
		War.Ask(town);
		Say("R8", "an apology is free", !War.Apologize(town) && War.IsAtWar(one, town));
		(one.inventory[0], one.inventory[1]) = (new Item(ItemID.GoldCoin, 3), new Item());
		Say("R8", "an apology does not help", War.Apologize(town) && !War.IsAtWar(one, town) && !relations.HoldsGrudge(Side.Of(one)));
		Say("R8", "an apology has the wrong price", one.inventory.Where(item => item.type == ItemID.GoldCoin).Sum(item => item.stack) == 1);
		PlaceKitConfig.Rules.PlayersMayAttack = false;
		War.Ask(town);
		Say("R11", "war although the host forbids it", !War.IsAtWar(one, town));
		PlaceKitConfig.Rules.PlayersMayAttack = true;
	}

	private static NPC Appear<T>(Vector2 place) where T : ModNPC => NPC.NewNPCDirect(null, (int)place.X, (int)place.Y, ModContent.NPCType<T>());

	/// <summary>Real weapons against real people.</summary>
	private void CheckAttacks()
	{
		Place town = Atlas.Find("test/town"), far = Atlas.Find("test/far");
		(Player one, Player two) = (Main.player[One], Main.player[Two]);
		NPC person = Appear<Person>(town.Center), other = Appear<Person>(town.Center);
		Member.Join(person, town);
		Member.Join(other, far);
		var sword = new Item(ItemID.CopperBroadsword);
		(int Type, string What, bool Hurts)[] weapons =
		{
			(ProjectileID.WoodenArrowFriendly, "arrow", true), (ProjectileID.JestersArrow, "piercing arrow", true), (ProjectileID.MagicMissile, "guided magic", true),
			(ProjectileID.ChlorophyteBullet, "homing bullet", false), (ProjectileID.Grenade, "grenade", false), (ProjectileID.RocketI, "rocket", false),
			(ProjectileID.BabySlime, "minion", false), (ProjectileID.ImpFireball, "shot of a minion", false),
		};

		// Loss of life by one attack.
		int Shoot(Player player, int type, NPC target, bool splinter = false)
		{
			target.life = target.lifeMax;
			Array.Clear(target.immune);
			IEntitySource source = splinter ? new EntitySource_Parent(player) : new EntitySource_ItemUse(player, sword);
			Projectile shot = Projectile.NewProjectileDirect(source, target.Center, Vector2.Zero, type, 50, 0, player.whoAmI);
			(shot.friendly, shot.hostile) = (true, false);
			(shot.timeLeft, shot.ai[0], shot.localAI[0]) = (3, 0, 0);
			shot.usesLocalNPCImmunity = shot.usesIDStaticNPCImmunity = false;
			shot.Center = target.Center;
			Main.netMode = NetmodeID.Server; // Otherwise the number is drawn, and a server has no letters for that.
			shot.Damage();
			Main.netMode = NetmodeID.SinglePlayer;
			shot.active = false;
			return target.lifeMax - target.life;
		}

		bool? Swing(Player player, NPC target) => CombinedHooks.CanPlayerHitNPCWithItem(player, sword, target);

		foreach ((int type, string what, _) in weapons)
			Say("R6", $"{what} hurts in peace", Shoot(one, type, person) == 0);
		Say("R6", "a sword hurts in peace", Swing(one, person) == false);

		War.Ask(town);
		foreach ((int type, string what, bool hurts) in weapons)
			Say("R9", $"{what} {(hurts ? "does not hurt" : "hurts")} in a war", Shoot(one, type, person) > 0 == hurts);
		Say("R9", "splinters hurt in a war", Shoot(one, ProjectileID.WoodenArrowFriendly, person, splinter: true) == 0);
		Say("R9", "a sword does not hurt in a war", Swing(one, person) == true);
		one.MinionAttackTargetNPC = person.whoAmI;
		Say("R9", "a minion does not attack a marked target", Shoot(one, ProjectileID.BabySlime, person) > 0);
		one.MinionAttackTargetNPC = -1;
		Say("R6", "somebody of another place is hurt", Shoot(one, ProjectileID.WoodenArrowFriendly, other) == 0 && Swing(one, other) == false);
		(Main.myPlayer, bool friendIsSafe) = (Two, Swing(two, person) == false);
		Say("R6", "a friend of the attacker can hurt too", friendIsSafe && Shoot(two, ProjectileID.WoodenArrowFriendly, person) == 0);
		Main.myPlayer = One;

		// Monsters.
		NPC wild = Appear<Attacker>(town.Center), goblin = Appear<Attacker>(town.Center), bandit = Appear<Attacker>(town.Center);
		Member.Join(goblin, Side.Group("goblins"));
		Member.Join(bandit, Side.Group("bandits"));
		bool Bites(NPC attacker) => NPCLoader.CanHitNPC(attacker, person);
		Say("R5", "wrong monsters attack", Bites(wild) && Bites(goblin) && !Bites(bandit) && !NPCLoader.CanHitNPC(goblin, other));
		town.Get<Relations>().SetFearsWild(false);
		Say("R5", "wild monsters attack friends", !Bites(wild) && Bites(goblin));
		town.Get<Relations>().SetFearsWild(true);
		foreach ((NPC shooter, bool hurts) in new[] { (goblin, true), (bandit, false) })
		{
			person.life = person.lifeMax;
			Array.Clear(person.immune);
			Projectile shot = Projectile.NewProjectileDirect(new EntitySource_Parent(shooter), person.Center, Vector2.Zero, ProjectileID.WoodenArrowHostile, 50, 0, Main.myPlayer);
			Say("R5", "a shot of the wrong side hurts", CombinedHooks.CanHitNPCWithProj(shot, person) == hurts);
			shot.active = false;
		}
	}
}
