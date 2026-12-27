using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using ClassKit.Core;
using ClassKit.Game;
using Infuser.Chair;
using Infuser.Core;
using Infuser.Medicine;
using Infuser.Talents;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace SeatProbe;

public class SeatProbe : Mod;

// Another mod adds a drug and talents without a change in Infuser.

public class Rage : Drug
{
	public override Color[] Colors { get; } = { new(74, 13, 36), new(143, 23, 52), new(217, 47, 63), new(255, 112, 89), new(255, 208, 166) };
	public override Meter Meter => ModContent.GetInstance<RageMeter>();
	public override int Grade => 2;
}

public class RageMeter : DrugMeter
{
	public override Drug Drug => ModContent.GetInstance<Rage>();
	protected override int BaseDuration => 100;
}

public class Free : Talent
{
	public override int Cost => 0;
}

/// <summary>Plays one player in a real world on the server, without any connection, and writes down where a chair for the bots stands. Only with SEATS set.</summary>
public class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("SEATS");
	private readonly List<string> lines = new();
	private Point corner;

	public override void PostUpdateEverything()
	{
		if (Folder != null && Main.GameUpdateCount % 5 == 0)
			Save("state.json", JsonSerializer.Serialize(Main.player.Where(p => p.active).ToDictionary(p => p.name, p => new
			{
				seated = p.GetModPlayer<Sitter>().Seat != null,
				stage = p.GetModPlayer<Sitter>().Injection.Stage.ToString(),
				drug = p.GetModPlayer<Sitter>().Drug?.Name,
			})));
	}

	public override void OnWorldLoad()
	{
		if (Folder == null || File.Exists($"{Folder}/owner.txt"))
			return;
		(int me, int mode) = (Main.myPlayer, Main.netMode);
		Player[] before = Main.player.ToArray();
		try
		{
			for (int i = 0; i < Main.maxPlayers; i++)
				Main.player[i] = new Player { whoAmI = i, active = i == 0, statLife = 100, name = "Owner" + i };
			(Main.myPlayer, Main.netMode) = (0, NetmodeID.SinglePlayer);
			Check(Main.player[0]);
			Measure();
		}
		catch (Exception e)
		{
			Say("Q9", "error: " + e.ToString().Replace('\n', ' '), false);
		}
		finally
		{
			(Main.myPlayer, Main.netMode) = (me, mode);
			before.CopyTo(Main.player, 0);
		}
		corner = Place(Main.spawnTileX + 10, Main.spawnTileY - 30, 1);
		Vector2 seat = SeatOf(corner);
		Save("place.json", JsonSerializer.Serialize(new { x = seat.X, y = seat.Y, drugs = Drug.All.ToDictionary(drug => drug.Name, drug => drug.Type) }));
		Save("owner.txt", string.Join("\n", lines));
	}

	private static void Save(string name, string text)
	{
		File.WriteAllText($"{Folder}/{name}.new", text);
		File.Move($"{Folder}/{name}.new", $"{Folder}/{name}", true);
	}

	private void Say(string requirement, string what, bool right) => lines.Add($"{requirement}|{what}|{(right ? 0 : 1)}|0|");

	private static T Get<T>() where T : class => ModContent.GetInstance<T>();

	/// <summary>Makes a floor in the sky with a chair on it.</summary>
	/// <param name="side">0 for a player who looks to the left, 1 for right.</param>
	private static Point Place(int left, int floor, int side)
	{
		for (int x = left - 8; x < left + 12; x++)
		{
			for (int y = floor - 9; y <= floor; y++)
			{
				Main.tile[x, y].ClearEverything();
				if (y == floor)
					(Main.tile[x, y].TileType, Main.tile[x, y].Get<TileWallWireStateData>().HasTile) = (TileID.Stone, true);
			}
		}
		int type = ModContent.TileType<ChairTile>(), direction = side == 1 ? 1 : -1;
		if (TileObject.CanPlace(left + 1, floor - 1, type, 0, direction, out TileObject chair))
			TileObject.Place(chair);
		return new Point(left, floor - ChairTile.Height);
	}

	private static Vector2 SeatOf(Point corner) => new(corner.X * 16 + 32, corner.Y * 16 + 58); // Where the feet are.

	private static void Update(Player player, int updates = 1, bool jump = false)
	{
		for (int i = 0; i < updates; i++)
		{
			player.ResetEffects();
			PlayerLoader.PreUpdate(player);
			player.controlJump = jump;
			player.controlLeft = false;
			PlayerLoader.SetControls(player);
			Main.sittingManager.ClearPlayerAnchors(); // The game counts the players on each chair anew in every update.
			player.sitting.UpdateSitting(player);
			PlayerLoader.PostUpdateMiscEffects(player);
			PlayerLoader.PostUpdate(player);
		}
	}

	private static bool Sit(Player player, Point corner)
	{
		Main.sittingManager.ClearPlayerAnchors();
		player.sitting.SitUp(player, false);
		player.Bottom = SeatOf(corner) + new Vector2(-28, 20);
		player.sitting.SitDown(player, corner.X + 2, corner.Y + 4);
		return player.sitting.isSitting;
	}

	/// <summary>Until the chair is ready. Returns the updates that took.</summary>
	private static int Finish(Player player, bool jump = false)
	{
		int time = 0;
		do
			Update(player, 1, jump);
		while (++time < 1000 && !player.GetModPlayer<Sitter>().IsReady);
		return time;
	}

	private void Check(Player player)
	{
		BuildPlayer build = player.Build();
		Sitter sitter = player.GetModPlayer<Sitter>();
		Point left = Place(Main.spawnTileX - 40, Main.spawnTileY - 30, 0), right = Place(Main.spawnTileX - 70, Main.spawnTileY - 30, 1);

		Say("Q1", "the chair cannot be made", Main.recipe.Any(recipe => recipe.createItem.type == ModContent.ItemType<InfuserChair>()));
		Say("Q1", "the chair cannot be placed in both directions", ChairTile.CornerAt(left.X, left.Y) == left && ChairTile.CornerAt(right.X + 3, right.Y + 4) == right && ChairTile.Facing(left) == -1 && ChairTile.Facing(right) == 1);
		foreach (Point chair in new[] { left, right })
			Say("Q1", "nobody can sit on it from every tile", Enumerable.Range(0, 20).All(i =>
			{
				Main.sittingManager.ClearPlayerAnchors();
				player.sitting.SitUp(player, false);
				player.Bottom = SeatOf(chair) + new Vector2(-28, 20);
				player.sitting.SitDown(player, chair.X + i % 4, chair.Y + i / 4);
				return player.sitting.isSitting && player.Bottom == SeatOf(chair) && player.direction == ChairTile.Facing(chair);
			}));

		// The first time.
		Say("Q2", "sitting down", Sit(player, right));
		Update(player, Sitter.OpeningTime);
		Say("Q2", "the injection begins before the chair is open", sitter.Injection.Stage == Stage.None && !build.IsUnlocked(Get<AdrenalineMeter>()));
		Update(player, 5);
		Say("Q4", "the first injection does not begin by itself", sitter.Injection.Stage == Stage.Clamp && sitter.Drug is Adrenaline);
		int updates = 5;
		while (sitter.Injection.Stage != Stage.Blast && updates < 500)
		{
			Update(player, 1);
			updates++;
			if (sitter.Injection.Stage != Stage.Blast && build.IsUnlocked(Get<AdrenalineMeter>()))
				Say("Q2", "the medicine works before it strikes", false);
		}
		Say("Q4", "the first injection gives no bar", build.Meters.SingleOrDefault() is AdrenalineMeter);
		player.controlLeft = player.controlJump = player.controlUseItem = player.controlHook = player.controlMount = true;
		PlayerLoader.SetControls(player);
		Say("Q2", "the player can move during the injection", !player.controlLeft && !player.controlJump && !player.controlUseItem && !player.controlHook && !player.controlMount);
		updates += Finish(player);
		Say("Q2", $"the injection takes {updates} updates instead of 145", updates is > 135 and < 155);
		Say("Q2", "the player stood up", sitter.Seat == right);
		Update(player, 200);
		Say("Q4", "it is injected again and again", sitter.IsReady);

		// The tree.
		(ThickBlood blood, HardSkin skin, SecondWind wind, LastStand stand) = (Get<ThickBlood>(), Get<HardSkin>(), Get<SecondWind>(), Get<LastStand>());
		Say("Q5", "a talent can be chosen without the chair's injection", build.Choose(blood) == ChoiceResult.Locked);
		Say("Q5", "wrong reasons", sitter.Ask(skin) == Answer.NeedsGrade && sitter.Ask(blood) == Answer.Ready && sitter.Ask(Get<Free>()) == Answer.Ready);
		Say("Q5", "a talent cannot be injected", sitter.TryChoose(blood) && !sitter.TryChoose(Get<QuickNerves>()));
		int hurried = Finish(player, jump: true);
		Say("Q5", "the talent does nothing", build.Has<ThickBlood>() && player.statLifeMax2 == player.statLifeMax + 20);
		Say("Q2", "jumping does not hurry", hurried < 60);
		Say("Q2", "jumping makes the player stand up", sitter.Seat == right);

		// Hurt in the middle.
		sitter.TryChoose(Get<QuickNerves>());
		Update(player, 30);
		PlayerLoader.OnHurt(player, new Player.HurtInfo { Damage = 1, DamageSource = PlayerDeathReason.ByOther(0) });
		Say("Q2", "a hurt player is still held", !sitter.Injection.Holds && sitter.Injection.Stage == Stage.Release);
		Finish(player);
		Say("Q2", "an injection that was broken off gives something", !build.Talents.Contains(Get<QuickNerves>()) && !build.IsUnlocked(Get<QuickNerves>()));
		Say("Q5", "talents can be chosen in a fight", sitter.Ask(Get<QuickNerves>()) == Answer.InCombat && !sitter.TryChoose(Get<QuickNerves>()));
		Update(player, 301);

		// Parts.
		var frame = (ChairPart)new Item(ModContent.ItemType<ExoFrame>()).ModItem;
		var core = (ChairPart)new Item(ModContent.ItemType<SingularityCore>()).ModItem;
		Say("Q6", "a part fits while somebody sits", !frame.TryFit(right));
		player.sitting.SitUp(player, false);
		Update(player);
		Say("Q6", "parts fit in the wrong order", !core.TryFit(right) && !core.Item.IsAir);
		Say("Q6", "the first part does not fit", frame.TryFit(right) && frame.Item.IsAir && ChairTile.Grade(right) == 2 && ChairTile.Facing(right) == 1);
		Sit(player, right);
		Finish(player);
		Say("Q3", "another drug cannot be taken", sitter.CanTake(Get<Rage>()) && sitter.TryTake(Get<Rage>()));
		Finish(player, jump: true);
		Say("Q3", "another drug gives no bar", build.Meters.Count == 2 && build.Meters.Contains(Get<RageMeter>()) && sitter.Drug is Rage && !sitter.CanTake(Get<Rage>()));
		foreach (Talent talent in new Talent[] { skin, wind })
		{
			sitter.TryChoose(talent);
			Finish(player, jump: true);
		}
		Say("Q5", "talents of grade 2 cannot be chosen", build.Talents.Count == 3 && TalentRules.PointsLeft(player) == 2);
		player.sitting.SitUp(player, false);
		Update(player);
		Say("Q6", "the second part does not fit", core.TryFit(right) && ChairTile.Grade(right) == 3);
		Sit(player, right);
		Finish(player);
		Say("Q5", "the last talent cannot be chosen", sitter.TryChoose(stand));
		Finish(player, jump: true);
		Say("Q5", "more talents than points", sitter.Ask(Get<QuickNerves>()) == Answer.NoPoints && TalentRules.PointsLeft(player) == 0);
		CheckMeter(player);
		Update(player, 301);
		Say("Q5", "what needs a removed talent stays", TalentRules.Remove(player, blood) && build.Talents.Count == 0);

		player.sitting.SitUp(player, false);
		Update(player);
		Say("Q2", "the injection goes on without a player", sitter.Seat == null && sitter.Injection.Stage == Stage.None);
		int[] drops = Get<ChairTile>().GetItemDrops(right.X, right.Y).Select(item => item.type).Order().ToArray();
		Say("Q6", "parts are lost when the chair is taken away", drops.SequenceEqual(new[] { ModContent.ItemType<InfuserChair>(), ModContent.ItemType<ExoFrame>(), ModContent.ItemType<SingularityCore>() }.Order()));
		foreach (Item item in Main.item)
			item?.TurnToAir();
		WorldGen.KillTile(right.X + 2, right.Y + 2);
		Say("Q1", "the chair does not break as a whole", ChairTile.CornerAt(right.X, right.Y) == null && ChairTile.CornerAt(right.X + 3, right.Y + 4) == null);
		Say("Q6", "wrong items lie on the ground", Main.item.Where(item => item is { active: true, IsAir: false }).Select(item => item.type).Order().SequenceEqual(drops));
		foreach (Item item in Main.item)
			item?.TurnToAir();
		foreach ((int box, int part) in new[] { ((int)ItemID.LockBox, ModContent.ItemType<ExoFrame>()), (ItemID.ObsidianLockbox, ModContent.ItemType<SingularityCore>()) })
			Say("Q6", "a part cannot be found", Main.ItemDropsDB.GetRulesForItemID(box).OfType<CommonDrop>().Any(rule => rule.itemId == part));
	}

	private void CheckMeter(Player player)
	{
		BuildPlayer build = player.Build();
		AdrenalineMeter meter = Get<AdrenalineMeter>();
		Gauge gauge = build.Gauge(meter);
		gauge.Clear();
		Update(player, 700); // Calm.
		NPC enemy = new NPC(), dummy = new NPC();
		enemy.SetDefaults(NPCID.Zombie);
		dummy.SetDefaults(NPCID.TargetDummy);
		var sword = new Item(ItemID.CopperShortsword);
		var hit = new NPC.HitInfo { Damage = 10 };
		PlayerLoader.OnHitNPCWithItem(player, sword, dummy, hit, 10);
		Say("Q4", "a dummy fills the bar", gauge.Fill == 0);
		for (int i = 0; i < 10; i++)
			PlayerLoader.OnHitNPCWithItem(player, sword, enemy, hit, 10);
		float once = gauge.Fill;
		Say("Q4", "ten hits at once count ten times", once is > 0 and < 0.05f);
		Update(player, 60);
		Say("Q4", "the bar empties in a fight", gauge.Fill == once);
		Update(player, 600);
		Say("Q4", "the bar does not empty when it is quiet", gauge.Fill == 0);

		player.statLife = 10;
		Update(player);
		Say("Q5", "the last stand does not fill the bars", gauge.Full && build.Gauge(Get<RageMeter>()).Full);
		player.statLifeMax = 100;
		Main.netMode = NetmodeID.Server; // Otherwise the number over the head is drawn, and a server has no letters for that.
		Say("Q4", "the bar cannot be released", build.Release(meter));
		Main.netMode = NetmodeID.SinglePlayer;
		Say("Q5", "the second wind does not heal", player.statLife == 10 + SecondWind.Life);
		player.statLife = 10;
		Update(player);
		Say("Q4", "a released bar does nothing", player.GetDamage(DamageClass.Generic).Additive > 1.2f);
		Update(player, 400);
		Say("Q4", "the bar does not end", !gauge.Released);
		Say("Q5", "the last stand works again and again", !gauge.Full);
		player.statLife = 100;
	}

	/// <summary>16 players on chairs in the middle of an injection.</summary>
	private void Measure()
	{
		Sitter[] sitters = Main.player.Take(16).Select(player => player.GetModPlayer<Sitter>()).ToArray();
		Point corner = Place(Main.spawnTileX - 100, Main.spawnTileY - 30, 1);
		foreach (Sitter sitter in sitters)
		{
			sitter.Player.active = true;
			sitter.Player.Bottom = SeatOf(corner);
			sitter.Player.sitting.isSitting = true;
		}
		const int Updates = 4000;
		long start = 0;
		for (int i = 0; i < Updates * 2; i++)
		{
			if (i == Updates) // The first half only warms up.
				start = Stopwatch.GetTimestamp();
			foreach (Sitter sitter in sitters)
			{
				sitter.Injection.Start();
				sitter.SetControls();
				sitter.PostUpdate();
			}
		}
		lines.Add(FormattableString.Invariant($"Q9|16 players, time per update|{Stopwatch.GetElapsedTime(start).TotalMilliseconds / Updates:F4}|0.05|ms"));
	}
}
