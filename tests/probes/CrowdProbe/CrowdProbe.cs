using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CrowdKit;
using CrowdKit.Core;
using CrowdKit.Game;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CrowdProbe;

public class CrowdProbe : Mod { }

/// <summary>5000 goblins hunt a player on a real server.</summary>
public class Checks : ModSystem
{
	private const int Count = 5000;

	private static readonly string Output = Environment.GetEnvironmentVariable("CROWD_RESULT");

	private readonly List<string> lines = new();
	private readonly List<double> times = new();
	private int time;
	private long sent;
	private int before;
	private Vector2 home;
	private Band band;

	private void Say(string requirement, string what, double value, double limit, string unit = "") => lines.Add(FormattableString.Invariant($"{requirement}|{what}|{value:0.0000}|{limit}|{unit}"));
	private void Say(string requirement, string what, bool isGood) => Say(requirement, what, isGood ? 0 : 1, 0);
	private void Note(string text) => lines.Add("#" + text);

	private static NPC[] Real => Main.npc.Where(npc => npc.active && npc.type == NPCID.GoblinPeon).ToArray();

	public override void PostUpdateEverything()
	{
		if (Output == null || !Main.dedServ || Main.player.FirstOrDefault(player => player.active) is not Player player || time < 0)
			return;
		try
		{
			Step(player, ++time);
		}
		catch (Exception e)
		{
			Say("X8", "Exception " + e.ToString().Replace("\n", " ").Replace("|", "/"), 1, 0);
			Finish();
		}
	}

	private void Step(Player player, int now)
	{
		player.statLife = player.statLifeMax2;
		if (now == 1)
			home = player.position;
		else
			player.position = now < 1500 ? home : new Vector2(home.X > Main.maxTilesX * 8 ? 3000 : Main.maxTilesX * 16 - 6000, home.Y - 200);
		player.velocity = Vector2.Zero;
		if (now is 1505 or 1520 or 1540)
			Note($"{now}: player at {player.Center / 16}, {Crowds.Count} and {Real.Length}");
		if (now == 60)
		{
			Point middle = player.Center.ToTileCoordinates();
			before = NPC.killCount[Item.NPCtoBanner(NPCID.GoblinPeon)];
			band = Crowds.Hunt(NPCID.GoblinPeon, Enumerable.Range(0, Count).Select(i => new Point(middle.X + (i % 2 * 2 - 1) * Main.rand.Next(60, 300), middle.Y - 30)), player);
			Note($"{Crowds.Count} of {Count} have a place, {Crowds.Sent / 1000} KB to begin");
			Say("X1", "goblins without a place", Count - Crowds.Count, Count / 50);
			Say("X9", "KB for all of them at once", Crowds.Sent / 1000.0, 60, "KB");
		}
		if (now == 500)
			sent = Crowds.Sent;
		if (now is > 500 and <= 1400)
			times.Add(Crowds.Time);
		if (now == 1400)
		{
			times.Sort();
			Note(FormattableString.Invariant($"{Crowds.Count} in the crowd, {Real.Length} real: {times.Average():F2} ms on average, slowest 1% {times[(int)(times.Count * 0.99)]:F2} ms"));
			Say("X1", "5000 in the crowd, for each update", times.Average(), 4, "ms");
			Say("X6", "traffic for one player", (Crowds.Sent - sent) / 15.0 / 1000, 8, "KB/s");
			Say("X8", "nobody near the player becomes real", Real.Length > 10);
			Say("X8", "too many real ones", Math.Max(0, Real.Length - CrowdConfig.Rules.MostRealOnes), 0);
			var near = new List<int>();
			Crowds.Herd.Find(player.Center.X - 600, player.Center.Y - 600, player.Center.X + 600, player.Center.Y + 600, near);
			Say("X2", "the crowd does not come to the player", near.Count + Real.Length > 100);
		}
		if (now == 1410)
		{
			int walker = Enumerable.Range(0, Crowds.Herd.End).First(Crowds.Herd.IsAlive), life = Crowds.Herd.Life[walker], all = Crowds.Count;
			Crowds.Strike(walker, life - 1, 0, player);
			Say("X7", "a hit does not take life", Crowds.Herd.Life[walker] == 1);
			int deaths = 0;
			void Count(int type, Vector2 place, Player who) => deaths += type == NPCID.GoblinPeon && who == player ? 1 : 0;
			Crowds.Killed += Count;
			for (int i = 0; i < 60; i++)
				Crowds.Strike(Enumerable.Range(0, Crowds.Herd.End).First(Crowds.Herd.IsAlive), 1000, 0, player);
			Crowds.Killed -= Count;
			Say("X7", "the dead are still there", Crowds.Count == all - 60 && deaths == 60);
			Say("X7", "no loot", Main.item.Any(item => item.active));
			Say("X7", "kills do not count for the banner", NPC.killCount[Item.NPCtoBanner(NPCID.GoblinPeon)] - before >= 60);
			foreach (NPC npc in Real)
				npc.life = Math.Max(1, npc.lifeMax / 2);
			before = Crowds.Count + Real.Length;
		}
		if (now == 1560) // The player is far away since update 1500.
		{
			int half = Enumerable.Range(0, Crowds.Herd.End).Count(i => Crowds.Herd.IsAlive(i) && Crowds.Herd.Life[i] == Kind.Of(NPCID.GoblinPeon).Life / 2);
			int real = Main.npc.Count(npc => npc.active && npc.type == NPCID.GoblinPeon && npc.Distance(player.Center) > 80 * 16);
			Say("X8", "real ones that do not go back", real, 0);
			Say("X8", "they lose their wounds on the way back", half > 10);
			Say("X8", "somebody is lost on the way", Math.Abs(before - Crowds.Count - Real.Length), 3); // The game itself may take one away.
			Note($"{half} went back with half of their life");
			Crowds.Clear();
			Say("X8", "some stay after clearing", Crowds.Count, 0);
			Finish();
		}
	}

	private void Finish()
	{
		time = -1;
		File.WriteAllLines(Output + ".part", lines);
		File.Move(Output + ".part", Output, true);
	}
}
