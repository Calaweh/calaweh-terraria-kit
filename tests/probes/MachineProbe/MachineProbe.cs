using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WorldTravel.Machines;

namespace MachineProbe;

public class MachineProbe : Mod;

/// <summary>
/// Writes down the elevator and the players in every update, for tools/machine_test.py. Only with MACHINE set.
/// It also keeps a copy of the elevator that hears everything late, like the computer of a player far away.
/// </summary>
public class Recorder : ModSystem
{
	private const int Delay = 12;
	private static readonly string Log = Environment.GetEnvironmentVariable("MACHINE");

	private readonly Queue<(uint At, byte[] Data)> messages = new();
	private readonly Queue<float> past = new();
	private NPC copy;
	private bool described;
	private int sent;

	public override void Load() => On_NetMessage.SendData += (orig, type, remote, ignore, text, number, a, b, c, d, e, f) =>
	{
		orig(type, remote, ignore, text, number, a, b, c, d, e, f);
		if (Log == null || type != MessageID.SyncNPC || Main.npc[number].ModNPC is not Elevator elevator || remote >= 0)
			return;
		sent++;
		using var stream = new MemoryStream();
		elevator.SendExtraAI(new BinaryWriter(stream));
		messages.Enqueue((Main.GameUpdateCount + Delay, stream.ToArray()));
	};

	public override void PostUpdateEverything()
	{
		if (Log == null || Elevators.All.Count == 0)
			return;
		ElevatorShaft shaft = Elevators.All[0];
		if (!described)
		{
			described = true;
			File.WriteAllText(Log + ".info", $"{shaft.Left} {shaft.Low} {shaft.High} {shaft.Winch.X} {shaft.Winch.Y} {Gears.Axle.Type} {WorldTravel.Island.Rocks.Temple.Wall.Type} {ModContent.NPCType<Elevator>()} {Main.dedServ}");
		}
		Elevator[] elevators = Main.npc.Where(n => n.active && n.ModNPC is Elevator).Select(n => (Elevator)n.ModNPC).ToArray();
		if (elevators.Length == 0)
			return;
		Elevator lift = elevators[0];

		past.Enqueue(lift.Place.Y);
		float before = past.Count > Delay ? past.Dequeue() : lift.Place.Y;
		float difference = Follow() is { } late ? late - before : 0;

		string sizes = string.Concat(new[] { (10, 4), (7, 0), (3, 0) }.Select(o => Gears.SizeAt(new Point(shaft.Winch.X + o.Item1, shaft.Winch.Y + o.Item2))));
		string players = string.Join(" ", Main.player.Where(p => p.active).Select(p => FormattableString.Invariant($"{p.name}:{p.position.X:F1}:{p.position.Y + p.height:F2}:{p.velocity.Y:F2}:{p.statLife}")));
		File.AppendAllText(Log, FormattableString.Invariant($"{Main.GameUpdateCount} {elevators.Length} {lift.Place.Y:F2} {(lift.Powered ? 1 : 0)} {(lift.GoesUp ? 1 : 0)} {sizes} {sent} {difference:F2} {players}\n"));
	}

	/// <summary>Moves the copy by one update, the way it happens on a client.</summary>
	private float? Follow()
	{
		int mode = Main.netMode;
		Main.netMode = NetmodeID.MultiplayerClient;
		try
		{
			while (messages.TryPeek(out var next) && next.At <= Main.GameUpdateCount)
			{
				if (copy == null)
				{
					copy = new NPC();
					copy.SetDefaults(ModContent.NPCType<Elevator>());
				}
				((Elevator)copy.ModNPC).ReceiveExtraAI(new BinaryReader(new MemoryStream(messages.Dequeue().Data)));
			}
			if (copy == null)
				return null;
			copy.ModNPC.AI();
			return ((Elevator)copy.ModNPC).Place.Y;
		}
		finally
		{
			Main.netMode = mode;
		}
	}
}
