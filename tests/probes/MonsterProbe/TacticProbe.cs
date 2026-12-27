using System;
using System.IO;
using MonsterKit.Core;
using MonsterKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>Writes down every change of order and every hostile projectile, for tactic_test.py. Only with TACTICS set.</summary>
public class TacticProbe : ModSystem
{
	private static readonly string Path = Environment.GetEnvironmentVariable("TACTICS");
	private static readonly Role[] Last = new Role[Main.maxNPCs];
	private static readonly int[] Target = new int[Main.maxNPCs];
	private static readonly Strategy[] Logic = new Strategy[Main.maxNPCs];
	private static readonly bool[] Flying = new bool[Main.maxProjectiles];

	public override void PostUpdateEverything()
	{
		if (Path == null)
			return;
		using StreamWriter file = File.AppendText(Path);
		for (int i = 0; i < Main.maxNPCs; i++)
		{
			NPC npc = Main.npc[i];
			if (!npc.active || npc.ModNPC is not ICoordinatedMonster)
			{
				if (Last[i] != Role.Free || Logic[i] != Strategy.Own) // Health above 0 means that nobody killed it. A townsperson with a weapon may have.
				{
					NPC near = null;
					foreach (NPC other in Main.ActiveNPCs)
					{
						if (other.townNPC && (near == null || other.Distance(npc.Center) < near.Distance(npc.Center)))
							near = other;
					}
					file.WriteLine($"{Main.GameUpdateCount} gone {i} {npc.TypeName.Replace(" ", "")} {npc.life} {near?.TypeName.Replace(" ", "") ?? "nobody"} {near?.Distance(npc.Center) ?? 0:F0}");
				}
				Last[i] = Role.Free;
				Logic[i] = Strategy.Own;
				continue;
			}
			CoordinatedNPC monster = npc.GetGlobalNPC<CoordinatedNPC>();
			if (monster.Strategy != Logic[i])
			{
				Logic[i] = monster.Strategy;
				file.WriteLine($"{Main.GameUpdateCount} logic {i} {npc.ModNPC.Name} {monster.Strategy}");
			}
			Order order = monster.Order;
			if (order.Role == Last[i] && order.Target == Target[i])
				continue;
			Last[i] = order.Role;
			Target[i] = order.Target;
			var from = npc.Center - Main.player[order.Target].Center;
			file.WriteLine($"{Main.GameUpdateCount} order {i} {npc.ModNPC.Name} {order.Role} {from.X:F0} {from.Y:F0} {order.Target}");
		}
		for (int i = 0; i < Main.maxProjectiles; i++)
		{
			Projectile projectile = Main.projectile[i];
			bool flies = projectile.active && projectile.hostile;
			if (flies && !Flying[i])
				file.WriteLine($"{Main.GameUpdateCount} shot {i} {projectile.Name.Replace(" ", "")}");
			Flying[i] = flies;
		}
	}
}
