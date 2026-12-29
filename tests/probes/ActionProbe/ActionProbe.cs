using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ActionKit;
using ActionKit.Core;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using PathKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ActionProbe;

public class ActionProbe : Mod { }

/// <summary>A boss, a digger and two players on a real server.</summary>
public partial class Checks : ModSystem
{
	private static readonly string Output = Environment.GetEnvironmentVariable("ACTION_RESULT");

	private readonly List<string> lines = new();
	private readonly List<(int Stage, string Move)> seen = new();
	private readonly List<string> followed = new();
	private int time, broken, startWait;
	private int left, floor;
	private NPC ogre, mole, arm, shield;
	private NPC[] crowd = Array.Empty<NPC>();

	private void Say(string requirement, string what, double value, double limit, string unit = "") => lines.Add(FormattableString.Invariant($"{requirement}|{what}|{value:0.0000}|{limit}|{unit}"));
	private void Say(string requirement, string what, bool isGood) => Say(requirement, what, isGood ? 0 : 1, 0);
	private void Note(string text) => lines.Add("#" + text);

	private static void Put(int x, int y, int type, int wall = 0)
	{
		Tile tile = Main.tile[x, y];
		tile.ClearEverything();
		if (type >= 0)
			(tile.HasTile, tile.TileType) = (true, (ushort)type);
		tile.WallType = (ushort)wall;
	}

	private static bool Has(int x, int y) => Main.tile[x, y].HasTile;

	private int CountIn(Rectangle area) => Enumerable.Range(area.X, area.Width).Sum(x => Enumerable.Range(area.Y, area.Height).Count(y => Has(x, y)));

	/// <summary>A server has no fonts, but some checks run as if it were a single player.</summary>
	public override void Load() => On_CombatText.NewText_Rectangle_Color_string_bool_bool += (_, _, _, _, _, _) => 0;

	public override void PostUpdateEverything()
	{
		if (Output == null || !Main.dedServ || time < 0 || Main.player.Count(player => player.active) < 2)
			return;
		try
		{
			Step(++time);
		}
		catch (Exception e)
		{
			Say("Z13", "Exception " + e.ToString().Replace("\n", " ").Replace("|", "/"), 1, 0);
			Finish();
		}
	}

	private void Step(int now)
	{
		Player one = Main.player.First(player => player.active);
		foreach (Player player in Main.ActivePlayers)
			player.statLife = player.statLifeMax2;
		if (now == 1)
		{
			(left, floor) = (Main.spawnTileX - 100, Main.spawnTileY - 120);
			for (int x = left; x < left + 260; x++)
			{
				for (int y = floor - 40; y < floor + 20; y++)
					Put(x, y, y >= floor ? TileID.Stone : -1);
			}
		}
		if (now == 5)
		{
			Rules();
			Kept();
			Mirror();
			Locally(one);
			CheckEffects();
		}
		Large(now);
		Dig(now);
		Fight(now);
		Follow(now);
		Speed(now);
		if (now == 1500)
			Finish();
	}

	/// <summary>What may be broken, and what not.</summary>
	private void Rules()
	{
		NPC who = NPC.NewNPCDirect(null, (left + 10) * 16, floor * 16, NPCID.GoblinWarrior);
		int x = left + 5, y = floor + 3;
		bool May(int power = 100, int dx = 0) => Breaking.May(who, new Breaker(power), x + dx, y);
		Say("Z8", "stone is safe", May());
		Say("Z8", "air is broken", !Breaking.May(who, new Breaker(100), x, floor - 5));
		Say("Z8", "a breaker of only ice takes stone", !Breaking.May(who, new Breaker(100, Only: type => type == TileID.IceBlock), x, y));
		Put(x, y, TileID.Ebonstone);
		Say("Z8", "somebody weak breaks something hard", !May(power: 35) && May(power: 65));
		Put(x, y, TileID.GrayBrick);
		Say("Z8", "bricks are broken", !May());
		foreach (int type in new int[] { TileID.Containers, TileID.DemonAltar, TileID.LihzahrdBrick, TileID.BlueDungeonBrick, TileID.Heart })
		{
			Put(x, y, type);
			ActionConfig.Rules.AlsoBuildings = true;
			bool open = May(power: 300);
			Put(x, y - 1, type);
			Put(x, y, TileID.Stone);
			bool under = type is TileID.Containers or TileID.DemonAltar && May(power: 300);
			ActionConfig.Rules.AlsoBuildings = false;
			Say("Z8", $"tile {type} is not safe", !open && !under);
			Put(x, y - 1, TileID.Stone);
		}
		Built.Note(x, y);
		Say("Z9", "what a player has put there is broken", !May());
		ActionConfig.Rules.AlsoBuildings = true;
		Say("Z9", "the setting does not allow it", May());
		ActionConfig.Rules.AlsoBuildings = false;
		Built.Forget(x, y);
		Put(x + 1, y, TileID.Stone, WallID.Wood);
		Say("Z9", "the ground next to a house is broken", !May() && May(dx: -1));
		Put(x + 1, y, TileID.Stone);
		HolyGround.Area = new Rectangle(x, y, 1, 1);
		Say("Z8", "a rule of another mod does not count", !May() && May(dx: 1));
		HolyGround.Area = default;
		ActionConfig.Rules.MonstersBreakBlocks = false;
		Say("Z8", "the setting does not forbid it", !May());
		ActionConfig.Rules.MonstersBreakBlocks = true;
		Say("Z14", "a monster of the game has something of this mod", Actor.Of(who) == null);
		who.active = false;
	}

	private void Kept()
	{
		var random = new Random(1);
		Point[] tiles = Enumerable.Range(0, 5000).Select(i => new Point(left + 100 + i % 100, floor - 30 + i / 100)).Append(new Point(Main.maxTilesX - 20, Main.maxTilesY - 20)).ToArray();
		foreach (Point tile in tiles)
			Built.Note(tile.X, tile.Y);
		var tag = new TagCompound();
		var built = ModContent.GetInstance<Built>();
		built.SaveWorldData(tag);
		tag = TagIO.Clone(tag);
		built.ClearWorld();
		bool isEmpty = Built.Count == 0;
		built.LoadWorldData(tag);
		Say("Z9", "it forgets what players built", isEmpty && Built.Count == tiles.Length && tiles.All(tile => Built.IsFromPlayer(tile.X, tile.Y)));
		Say("Z9", "KB for 5000 tiles", tag.GetByteArray("built").Length / 1000.0, 6, "KB");
		WorldGen.PlaceTile(left + 100, floor - 30, TileID.Stone, mute: true, forced: true);
		WorldGen.KillTile(left + 100, floor - 30, noItem: true);
		Say("Z9", "it remembers what is gone", !Built.IsFromPlayer(left + 100, floor - 30));
		built.ClearWorld();
	}

	/// <summary>What the server writes is the same on another computer.</summary>
	private void Mirror()
	{
		NPC here = new(), there = new();
		here.SetDefaults(ModContent.NPCType<Ogre>());
		there.SetDefaults(ModContent.NPCType<Ogre>());
		void Send()
		{
			here.TryGetGlobalNPC(out Actor from);
			there.TryGetGlobalNPC(out Actor to);
			using var stream = new MemoryStream();
			using var writer = new BinaryWriter(stream);
			var bits = new BitWriter();
			using var body = new MemoryStream();
			using var bodyWriter = new BinaryWriter(body);
			from.SendExtraAI(here, bits, bodyWriter);
			bits.Flush(writer);
			writer.Write(body.ToArray());
			stream.Position = 0;
			using var reader = new BinaryReader(stream);
			int old = Main.netMode;
			Main.netMode = NetmodeID.MultiplayerClient;
			try
			{
				to.ReceiveExtraAI(there, new BitReader(reader), reader);
			}
			finally
			{
				Main.netMode = old;
			}
			Say("Z4", "bytes that are left over", stream.Length - stream.Position, 0);
			Say("Z13", "bytes for one move", stream.Length, 24, "bytes");
		}
		Performer<NPC> mine = Actor.Of(here), theirs = Actor.Of(there);
		mine.Ask(Moves<NPC>.Find("ActionProbe/Combo"), new Vector2(3, 4));
		for (int i = 0; i < 7; i++)
			mine.Update();
		Send();
		Run<NPC> a = mine.Current, b = theirs.Current;
		Say("Z4", "another move on the other computer", b != null && a.Move == b.Move && a.Age == b.Age && a.Aim == b.Aim && a.Seed == b.Seed);
		theirs.Update();
		Send();
		Say("Z4", "a second message begins it again", theirs.Current == b);
		mine.Stop();
		Send();
		Say("Z4", "a move that was broken off goes on there", theirs.Current == null);
	}

	/// <summary>As if this were a single player's computer: hits and controls.</summary>
	private void Locally(Player player)
	{
		(int mode, int me) = (Main.netMode, Main.myPlayer);
		(Main.netMode, Main.myPlayer) = (NetmodeID.SinglePlayer, player.whoAmI);
		try
		{
			player.Center = new Vector2(left + 60, floor - 3) * 16;
			NPC target = NPC.NewNPCDirect(null, (int)player.Center.X, (int)player.Center.Y, NPCID.GoblinWarrior), friend = NPC.NewNPCDirect(null, (int)player.Center.X, (int)player.Center.Y, NPCID.Guide);
			(target.lifeMax, target.life) = (100000, 100000);
			Performer<Player> performer = PlayerActor.Of(player);
			Punch punch = ModContent.GetInstance<Punch>();
			int hits = 0;
			performer.Ask(punch);
			bool isBusy = !PlayerLoader.CanUseItem(player, new Item(ItemID.CopperShortsword));
			for (int i = 0; i < 30; i++)
			{
				int before = target.life;
				performer.Update();
				hits += target.life < before ? 1 : 0;
			}
			Say("Z12", $"hits of one punch: {hits}", hits == 1 && friend.life == friend.lifeMax);
			Say("Z12", "weapons work during a move, or not after it", isBusy && PlayerLoader.CanUseItem(player, new Item(ItemID.CopperShortsword)));
			Vulnerable(player);
			performer.Ask(punch);
			performer.Update();
			player.Hurt(Terraria.DataStructures.PlayerDeathReason.LegacyEmpty(), 5, 1);
			Say("Z12", "a hit does not break off the windup", performer.Current == null);
			Say("Z12", "a move has no key of its own", HasKey("Dodge") && !HasKey("Punch"));

			Vulnerable(player);
			NPC npc = NPC.NewNPCDirect(null, (int)player.Center.X, floor * 16, ModContent.NPCType<Ogre>());
			npc.Bottom = new Vector2(player.Center.X, floor * 16);
			player.Bottom = npc.Bottom;
			Performer<NPC> boss = Actor.Of(npc);
			HolyGround.Area = new Rectangle(left, floor, 260, 20);
			boss.Ask(ModContent.GetInstance<Slam>());
			(int life, int warned) = (player.statLife, 0);
			for (int i = 0; i < 80; i++)
			{
				boss.Update();
				warned += player.statLife == life ? 1 : 0;
				player.immune = false;
			}
			HolyGround.Area = default;
			Say("Z7", $"a warning of {warned} updates, and {life - player.statLife} of life", warned == 40 && player.statLife < life && player.statLife > life - 60);
			(target.active, friend.active, npc.active, player.statLife) = (false, false, false, player.statLifeMax2);
		}
		finally
		{
			(Main.netMode, Main.myPlayer) = (mode, me);
		}
	}

	private static void Vulnerable(Player player)
	{
		player.immune = false;
		(player.immuneTime, player.statLife) = (0, player.statLifeMax2);
		Array.Clear(player.hurtCooldowns);
	}

	private static bool HasKey(string name) => Controls.Of(Moves<Player>.Find("ActionProbe/" + name)).Key != null;

	/// <summary>A large hole takes several updates.</summary>
	private void Large(int now)
	{
		var area = new Rectangle((left + 5) * 16, (floor + 1) * 16, 20 * 16, 15 * 16);
		var tiles = new Rectangle(left + 5, floor + 1, 20, 15);
		if (now == 10)
		{
			foreach (Item item in Main.item)
				item.active = false;
			ogre = NPC.NewNPCDirect(null, (left + 15) * 16, (floor - 2) * 16, NPCID.GoblinWarrior);
			Breaking.Broken += Count;
			int hit = Breaking.Hit(ogre, new Breaker(210), area);
			Say("Z8", "tiles of a large hole", Math.Abs(hit - 300), 0);
			Say("Z8", "the same tile is hit twice at once", Breaking.Hit(ogre, new Breaker(210), area), 0);
		}
		if (now == 20)
			Say("Z13", "too many tiles in one update", 300 - CountIn(tiles), Breaking.MostAtOnce * 11);
		if (now == 60)
		{
			Breaking.Broken -= Count;
			Say("Z8", "tiles that are still there", CountIn(tiles), 0);
			Say("Z8", "tiles that nobody was told about", 300 - broken, 0);
			Say("Z8", "items on the ground", Main.item.Count(item => item.active), 0);
			ogre.active = false;
		}
	}

	private void Count(NPC who, Point tile, int type) => broken += who == ogre && type == TileID.Stone ? 1 : 0;

	/// <summary>Through a hill of dirt, but not through a wall of bricks beside it.</summary>
	private void Dig(int now)
	{
		int hill = left + 130;
		if (now == 60)
		{
			for (int x = hill; x < hill + 8; x++)
			{
				for (int y = floor - 12; y < floor; y++)
					Put(x, y, y < floor - 6 ? TileID.GrayBrick : TileID.Dirt);
			}
			mole = NPC.NewNPCDirect(null, (hill - 10) * 16, floor * 16, ModContent.NPCType<Mole>());
			Mole.Goal = new Point(hill + 20, floor);
		}
		if (now == 960)
		{
			int bricks = CountIn(new Rectangle(hill, floor - 12, 8, 6)), dirt = CountIn(new Rectangle(hill, floor - 6, 8, 6));
			Say("Z10", $"the digger is {Math.Abs(mole.Center.X / 16 - Mole.Goal.X):F0} tiles away: {Walker.Of(mole)}", Math.Abs(mole.Center.X / 16 - Mole.Goal.X) < 3);
			Say("Z10", $"bricks {bricks} of 48, dirt {dirt} of 48", bricks == 48 && dirt is < 48 and > 10);
			mole.active = false;
		}
	}

	/// <summary>A boss with stages and parts.</summary>
	private void Fight(int now)
	{
		if (now == 70)
		{
			Main.player.First(player => player.active).Center = new Vector2(left + 70, floor - 3) * 16;
			ogre = NPC.NewNPCDirect(null, (left + 60) * 16, floor * 16, ModContent.NPCType<Ogre>());
			Actor.Of(ogre).Began += run =>
			{
				seen.Add((Actor.StageOf(ogre), run.Move.GetType().Name));
				Ogre.Last = (run.Move, run.Move == Ogre.Last.Move ? Ogre.Last.Times + 1 : 1);
			};
			(arm, shield) = (BodyPart.Attach<Arm>(ogre, 0), BodyPart.Attach<Arm>(ogre, 1));
		}
		if (now > 70 && now < 700)
		{
			Main.player.First(player => player.active).Center = new Vector2(ogre.Center.X + 100, ogre.Center.Y);
			ogre.timeLeft = 600;
		}
		if (now == 400)
		{
			Say("Z11", "a part is not where it belongs", arm.Distance(ogre.Center + new Vector2(50, 0)) < 12 && shield.Distance(ogre.Center - new Vector2(50, 0)) < 12);
			int life = ogre.life;
			arm.SimpleStrikeNPC(50, 1);
			bool shared = ogre.life < life;
			life = ogre.life;
			shield.SimpleStrikeNPC(50, 1);
			Say("Z11", "the life of the parts", shared && ogre.life == life && shield.life < shield.lifeMax);
			shield.SimpleStrikeNPC(500, 1);
			Say("Z11", "a part cannot be shot off", !shield.active && ogre.active);
			Say("Z7", $"the first stage: {string.Join(" ", seen)}", seen.Count(entry => entry.Move == "Slam") > 0 && seen.Count(entry => entry.Move == "Rush") > 0 && seen.All(entry => entry.Stage == 0) && Roar.Count == 0);
			seen.Clear();
			ogre.life = ogre.lifeMax / 3;
		}
		if (now == 700)
		{
			Say("Z7", $"the second stage: {string.Join(" ", seen)}", seen.Count > 2 && seen[0] == (1, "Roar") && seen.Skip(1).All(entry => entry.Stage == 1 && entry.Move.StartsWith("Chain")) && Roar.Count == 1);
			ogre.SimpleStrikeNPC(99999, 1);
		}
		if (now == 705)
			Say("Z11", "a part stays without its owner", !ogre.active && !arm.active);
	}

	/// <summary>The test sends moves as a real client does.</summary>
	private void Follow(int now)
	{
		Player[] players = Main.player.Where(player => player.active).ToArray();
		if (now == 710)
		{
			foreach (Player player in players)
				PlayerActor.Of(player).Began += run => followed.Add($"{player.name}:{run.Move.GetType().Name}:{run.Aim.X}:{run.Seed}");
			File.WriteAllText(Output + ".go", string.Join("\n", Moves<Player>.NumberOf(ModContent.GetInstance<Dodge>()), players[0].name));
		}
		if (now is > 710 and < 950 && startWait == 0 && followed.Count > 0)
			startWait = now;
		if (now == 950)
			Say("Z12", $"the server knows of: {string.Join(" ", followed)}", followed.SequenceEqual(new[] { "Mover:Dodge:123:77" }));
	}

	private void Speed(int now)
	{
		if (now == 970)
		{
			crowd = Enumerable.Range(0, 100).Select(i => NPC.NewNPCDirect(null, (left + 20 + i * 2) * 16, floor * 16, ModContent.NPCType<Ogre>())).ToArray();
			HolyGround.Area = new Rectangle(left, floor, 260, 20);
			File.WriteAllText(Output + ".count", "");
		}
		if (now is > 970 and < 1450)
		{
			foreach (NPC npc in crowd)
				npc.timeLeft = 600;
		}
		if (now == 1451)
		{
			Say("Z13", "bosses that do nothing", crowd.Count(npc => Actor.Of(npc).Number < 3), 0);
			double best = double.MaxValue;
			var actors = crowd.Select(npc => (npc, npc.TryGetGlobalNPC(out Actor actor) ? actor : null)).ToArray();
			for (int round = 0; round < 30; round++)
			{
				long start = Stopwatch.GetTimestamp();
				for (int i = 0; i < 10; i++)
				{
					foreach ((NPC npc, Actor actor) in actors)
						actor.AI(npc);
				}
				best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds / 10);
			}
			Say("Z13", "100 bosses, for each update", best, 0.3, "ms");
			foreach (NPC npc in crowd)
				npc.active = false;
			HolyGround.Area = default;

			NPC who = NPC.NewNPCDirect(null, (left + 10) * 16, floor * 16, NPCID.GoblinWarrior);
			var breaker = new Breaker(210);
			int found = 0;
			best = double.MaxValue;
			for (int round = 0; round < 20; round++)
			{
				long start = Stopwatch.GetTimestamp();
				for (int i = 0; i < 1000; i++)
					found += Breaking.May(who, breaker, left + 40 + i % 50, floor + i / 50 % 20) ? 1 : 0;
				best = Math.Min(best, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
			}
			Say("Z13", "1000 questions about tiles", found > 0 ? best : 99, 1, "ms");
			who.active = false;
		}
	}

	private void Finish()
	{
		time = -1;
		File.WriteAllLines(Output + ".part", lines);
		File.Move(Output + ".part", Output, true);
	}
}
