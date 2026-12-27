using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using ClassKit;
using ClassKit.Game;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ClassProbe;

/// <summary>Writes down what works for every player, and checks once what only the computer of a player does. Only with CLASSES set.</summary>
public class Recorder : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("CLASSES");
	public static int Releases;

	private readonly List<string> lines = new();

	public override void PostUpdateEverything()
	{
		if (Folder == null || !Main.ActivePlayers.GetEnumerator().MoveNext())
			return;
		if (Main.GameUpdateCount % 10 == 0)
		{
			Save("world-" + Main.worldName + "-" + Main.maxTilesX + ".json", JsonSerializer.Serialize(Main.player.Where(p => p.active).ToDictionary(p => p.name, p => new
			{
				active = p.Build().Active.ToDictionary(pair => pair.Perk.Name, pair => pair.Strength),
				classes = p.Build().Classes.Select(c => c.Name),
				defense = (int)p.statDefense,
				mana = p.statManaMax2,
				minions = p.maxMinions,
				magic = p.GetTotalDamage(DamageClass.Magic).Additive,
				gadget = p.GetTotalDamage<Gadget>().Additive,
				releases = Releases,
			})));
		}
	}

	/// <summary>Before anybody can connect. Later, another thread of the game marks all players without a connection as gone.</summary>
	public override void OnWorldLoad()
	{
		if (Folder == null || File.Exists($"{Folder}/owner.txt"))
			return;
		Save("perks.json", JsonSerializer.Serialize(Perks.All.ToDictionary(perk => perk.Name, perk => perk.Type)));
		AsOwner();
		Save("owner.txt", string.Join("\n", lines));
	}

	private static void Save(string name, string text)
	{
		File.WriteAllText($"{Folder}/{name}.new", text);
		File.Move($"{Folder}/{name}.new", $"{Folder}/{name}", true);
	}

	private void Say(string requirement, string what, bool right) => lines.Add($"{requirement}|{what}|{(right ? 0 : 1)}|0|");

	/// <summary>For a moment, this server is the computer of a player in single player.</summary>
	private void AsOwner()
	{
		(int me, int mode) = (Main.myPlayer, Main.netMode);
		Player[] before = Main.player.ToArray();
		try
		{
			for (int i = 0; i < Main.maxPlayers; i++)
				Main.player[i] = NewPlayer(i, active: i == 0);
			(Main.myPlayer, Main.netMode) = (0, NetmodeID.SinglePlayer);
			Check(Main.player[0]);
			Measure();
		}
		catch (Exception e)
		{
			Say("K9", "error: " + e.ToString().Replace('\n', ' '), false);
		}
		finally
		{
			(Main.myPlayer, Main.netMode) = (me, mode);
			before.CopyTo(Main.player, 0);
		}
	}

	private static Player NewPlayer(int slot, bool active) => new() { name = "Owner" + slot, whoAmI = slot, active = active, statLife = 100, position = new Vector2(8000, 4000) };

	private static T Get<T>() where T : class => ModContent.GetInstance<T>();

	private static void Step(Player player, int updates)
	{
		for (int i = 0; i < updates; i++)
		{
			player.ResetEffects();
			PlayerLoader.PreUpdate(player);
			PlayerLoader.PostUpdateMiscEffects(player);
		}
	}

	private void Check(Player player)
	{
		ClassKitConfig rules = ClassKitConfig.Rules;
		BuildPlayer build = player.Build();

		Say("K1", "ClassKit has a class of its own", Perks.All.All(perk => perk.Mod.Name != "ClassKit"));
		Say("K2", "first class cannot be chosen", build.Choose(Get<Mage>()) == ChoiceResult.Done);
		Say("K2", "second class cannot be chosen", build.Choose(Get<Summoner>()) == ChoiceResult.Done);
		Say("K2", "a third class fits", build.Choose(Get<Tinkerer>()) == ChoiceResult.NoRoom);
		Step(player, 11);
		Say("K2", "strength of the first and second class", build.Strength<Mage>() == 1 && build.Strength<Summoner>() == 0.5f);
		Say("K5", "the classes of one player do not help each other", build.Strength<ManaFlow>() == 0.5f && player.statManaMax2 == player.statManaMax + 50);
		build.AddExperience(Get<Mage>(), 350);
		Say("K2", "changing the order", build.MoveToFront(Get<Summoner>()) == ChoiceResult.Done);
		Say("K2", "changing the class", build.Remove(Get<Mage>()) == ChoiceResult.Done && build.Choose(Get<Tinkerer>()) == ChoiceResult.Done);
		Step(player, 11);
		Say("K2", "the old class still works", !build.Has<Mage>() && build.Strength<Tinkerer>() == 0.5f);
		Say("K2", "a class lost its experience", build.Level(Get<Mage>()) == 3 && build.Level(Get<Tinkerer>()) == 1);

		Say("K3", "talent cannot be chosen", build.Choose(Get<Tough>()) == ChoiceResult.Done);
		Say("K3", "talents beyond the points", build.Choose(Get<Quick>()) == ChoiceResult.NoRoom);
		Say("K3", "a locked talent can be chosen", build.Choose(Get<Secret>()) == ChoiceResult.Locked);
		build.Unlock(Get<Secret>());
		Say("K3", "an unlocked talent cannot be chosen", build.Choose(Get<Secret>()) == ChoiceResult.Done);
		Step(player, 1);
		Say("K3", "the talent does nothing", player.statDefense >= 10);

		Fury fury = Get<Fury>();
		build.Choose(fury);
		NPC target = Main.npc[Main.maxNPCs - 1] = new NPC { whoAmI = Main.maxNPCs - 1 };
		target.SetDefaults(NPCID.TargetDummy);
		var item = new Item(ItemID.CopperShortsword);
		var hit = new NPC.HitInfo { Damage = 10 };
		PlayerLoader.OnHitNPCWithItem(player, item, target, hit, 10);
		Say("K4", "a half full meter can be released", !build.Release(fury) && build.Gauge(fury).Fill == 0.5f);
		Step(player, 10);
		Say("K4", "the meter does not lose its filling", MathF.Abs(build.Gauge(fury).Fill - 0.4f) < 0.001f);
		PlayerLoader.OnHitNPCWithItem(player, item, target, hit, 10);
		PlayerLoader.OnHitNPCWithItem(player, item, target, hit, 10);
		Say("K4", "damage before the release", Damage(player, item, target) == 10);
		Say("K4", "a full meter cannot be released", build.Release(fury) && !build.Release(fury));
		Step(player, 1);
		Say("K4", "the released meter does nothing", Damage(player, item, target) == 30);
		Step(player, 118);
		bool until = build.Has<Fury>();
		Step(player, 1);
		Say("K4", "the effect does not end on time", until && !build.Has<Fury>());

		var hurt = new Player.HurtInfo { Damage = 1, DamageSource = PlayerDeathReason.ByOther(0) };
		PlayerLoader.OnHurt(player, hurt);
		Say("K6", "changing right after a hit", build.Remove(Get<Tough>()) == ChoiceResult.InCombat);
		Step(player, rules.CalmSeconds * 60);
		Main.CurrentFrameFlags.AnyActiveBossNPC = true;
		Say("K6", "changing during a boss fight", build.Remove(Get<Tough>()) == ChoiceResult.InCombat);
		Main.CurrentFrameFlags.AnyActiveBossNPC = false;
		Say("K6", "no changing after the fight", build.Remove(Get<Tough>()) == ChoiceResult.Done && build.Choose(Get<Tough>()) == ChoiceResult.Done);

		// Another mod's class is missing: it must still be there after saving again.
		var tag = new TagCompound();
		build.SaveData(tag);
		tag["classes"] = new List<string> { "GoneMod/Pirate" }.Concat(tag.GetList<string>("classes")).ToList();
		Player second = NewPlayer(1, false), third = NewPlayer(2, false);
		second.Build().LoadData(TagIO.Clone(tag));
		var again = new TagCompound();
		second.Build().SaveData(again);
		third.Build().LoadData(again);
		third.Build().Refresh();
		Say("K7", "choices lost by saving", third.Build().Classes.SequenceEqual(build.Classes) && third.Build().Talents.SequenceEqual(build.Talents) && third.Build().Meters.SequenceEqual(build.Meters));
		Say("K7", "experience or unlocked talents lost by saving", third.Build().Level(Get<Mage>()) == 3 && third.Build().IsUnlocked(Get<Secret>()));
		Say("K7", "choice of a missing mod forgotten", again.GetList<string>("classes").Contains("GoneMod/Pirate"));
		int points = rules.TalentPoints;
		rules.TalentPoints = 1;
		third.Build().Refresh();
		bool fewer = third.Build().Talents.Count == 1;
		rules.TalentPoints = points;
		third.Build().Refresh();
		Say("K7", "talents lost by a change of the rules", fewer && third.Build().Talents.Count == 2);

		player.dead = true;
		Step(player, 1);
		Say("K4", "something works for a dead player", build.Active.Count == 0);
		player.dead = false;
	}

	private static int Damage(Player player, Item item, NPC target)
	{
		var modifiers = new NPC.HitModifiers();
		PlayerLoader.ModifyHitNPCWithItem(player, item, target, ref modifiers);
		return (int)MathF.Round(modifiers.FinalDamage.ApplyTo(10));
	}

	/// <summary>16 players side by side, all with as much as the rules allow.</summary>
	private void Measure()
	{
		Player[] players = Main.player.Take(16).ToArray();
		foreach (Player player in players)
		{
			player.active = true;
			player.dead = false;
			Main.myPlayer = player.whoAmI;
			foreach (Perk perk in new Perk[] { Get<Mage>(), player.whoAmI % 2 == 0 ? Get<Summoner>() : Get<Tinkerer>(), Get<Tough>(), Get<Fury>() })
				player.Build().Choose(perk);
		}
		const int Updates = 2000;
		long start = 0;
		for (int i = 0; i < Updates * 2; i++)
		{
			if (i == Updates) // The first half only warms up.
				start = Stopwatch.GetTimestamp();
			foreach (Player player in players)
			{
				player.Build().PreUpdate();
				player.Build().PostUpdateMiscEffects();
			}
		}
		double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds / Updates;
		Say("K5", "no bonds between the measured players", players.All(p => p.Build().Active.Any(pair => pair.Perk is Bond)));
		lines.Add(FormattableString.Invariant($"K9|16 players, time per update|{time:F4}|0.1|ms"));
	}
}
