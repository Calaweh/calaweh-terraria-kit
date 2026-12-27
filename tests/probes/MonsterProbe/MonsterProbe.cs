using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MonsterKit.Core;
using MonsterKit.Examples;
using MonsterKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterProbe;

public class MonsterProbe : Mod
{
}

/// <summary>
/// Controlled through files next to $PROBE, so a script can drive it:
/// .measure exists = keep times, removed = write .times; .kill = kill all captains; .dump = write all orders to .orders;
/// .spawn = place monsters, each line NAME X Y in pixels from the first player; .slay = kill one of each NAME;
/// .foreign = check a monster of another mod and all vanilla monsters.
/// </summary>
public class Probe : ModSystem
{
	// Each world has its own server. The one of the other world listens to files that start with $PROBE-other.
	private static readonly string Base = (Environment.GetEnvironmentVariable("PROBE") ?? "/tmp/none")
		+ (Program.LaunchParameters.ContainsKey("-subworld") ? "-other" : "");

	private delegate void Orig(Coordination self);

	private readonly List<double> updates = new(), coordination = new(), monsters = new();
	private long updateStart, npcStart;
	private double lastCoordination;
	private bool measuring;
	private uint foreignCheck;

	public override void Load() => MonoModHooks.Add(typeof(Coordination).GetMethod(nameof(Coordination.PreUpdateNPCs)), Time);

	private void Time(Orig orig, Coordination self)
	{
		long start = Stopwatch.GetTimestamp();
		orig(self);
		lastCoordination = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
	}

	public override void PreUpdateEntities() => updateStart = Stopwatch.GetTimestamp();
	public override void PreUpdateNPCs() => npcStart = Stopwatch.GetTimestamp();

	public override void PostUpdateNPCs()
	{
		if (measuring)
			monsters.Add(Stopwatch.GetElapsedTime(npcStart).TotalMilliseconds);
	}

	public override void PostUpdateEverything()
	{
		if (measuring)
		{
			updates.Add(Stopwatch.GetElapsedTime(updateStart).TotalMilliseconds);
			coordination.Add(lastCoordination);
		}

		if (Main.GameUpdateCount % 6 != 0)
			return;

		bool want = File.Exists(Base + ".measure");
		if (want && !measuring)
		{
			updates.Clear();
			coordination.Clear();
			monsters.Clear();
		}
		else if (!want && measuring)
		{
			Write(".times", string.Join("\n", new[] { updates, coordination, monsters }.Select(list => string.Join(" ", list.Select(v => v.ToString("F4"))))));
		}
		measuring = want;

		if (Take(".kill"))
		{
			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (npc.ModNPC is Captain)
					npc.StrikeInstantKill();
			}
		}

		foreach (string line in Lines(".spawn"))
		{
			string[] words = line.Split(' ');
			Player player = Main.player.First(p => p.active);
			int type = ModContent.GetContent<ModNPC>().First(n => n.Name == words[0]).Type;
			NPC.NewNPC(null, (int)player.Center.X + int.Parse(words[1]), (int)player.Center.Y + int.Parse(words[2]), type);
		}
		foreach (string name in Lines(".slay"))
			Main.npc.FirstOrDefault(n => n.active && n.ModNPC?.Name == name)?.StrikeInstantKill();

		if (Take(".foreign"))
			foreignCheck = Main.GameUpdateCount + 60;
		if (foreignCheck == Main.GameUpdateCount + 60)
		{
			Player player = Main.player.First(p => p.active);
			for (int i = 0; i < 5; i++)
				NPC.NewNPC(null, (int)player.Center.X + i * 50, (int)player.Center.Y - 200, ModContent.NPCType<Outsider>());
		}
		else if (foreignCheck == Main.GameUpdateCount)
		{
			NPC[] outsiders = Main.npc.Where(n => n.active && n.ModNPC is Outsider).ToArray();
			int obeying = outsiders.Count(n => n.GetGlobalNPC<CoordinatedNPC>().Order.Role != Role.Free);
			int vanilla = ContentSamples.NpcsByNetId.Values.Count(n => n.ModNPC == null && n.TryGetGlobalNPC<CoordinatedNPC>(out _));
			Write(".foreign-result", $"{outsiders.Length} {obeying} {vanilla}");
			foreach (NPC npc in outsiders)
				npc.active = false;
		}

		if (Take(".dump"))
			Write(".orders", string.Join("\n", Main.npc.Where(n => n.active && n.ModNPC is ICoordinatedMonster).Select(n =>
			{
				var monster = n.GetGlobalNPC<CoordinatedNPC>();
				var order = monster.Order;
				return $"{n.whoAmI} {n.ModNPC.Name} {(int)monster.Strategy} {(int)order.Role} {order.Target} {order.Place} {n.Center.X:F0} {n.Center.Y:F0}";
			})));
	}

	// Written under another name first by the script, so the file is always complete.
	private static string[] Lines(string name)
	{
		if (!File.Exists(Base + name))
			return Array.Empty<string>();
		string[] lines = File.ReadAllLines(Base + name);
		File.Delete(Base + name);
		return lines;
	}

	private static bool Take(string name)
	{
		if (!File.Exists(Base + name))
			return false;

		File.Delete(Base + name);
		return true;
	}

	// Written under another name first, so the script never reads half a file.
	private static void Write(string name, string text)
	{
		File.WriteAllText(Base + name + ".part", text);
		File.Move(Base + name + ".part", Base + name, true);
	}
}
