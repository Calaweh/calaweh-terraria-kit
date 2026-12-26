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
				Last[i] = Role.Free;
				continue;
			}
			Order order = npc.GetGlobalNPC<CoordinatedNPC>().Order;
			if (order.Role == Last[i])
				continue;
			Last[i] = order.Role;
			var from = npc.Center - Main.player[order.Target].Center;
			file.WriteLine($"{Main.GameUpdateCount} order {i} {npc.ModNPC.Name} {order.Role} {from.X:F0} {from.Y:F0}");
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
