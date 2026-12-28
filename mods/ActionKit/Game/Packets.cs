using System.IO;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>What players do. The moves of monsters travel with the monsters.</summary>
internal static class Packets
{
	private enum Kinds : byte { Move, Built }

	private const float Reach = 200; // Tiles. Nobody builds further away.

	private static ModPacket Start(Kinds kind)
	{
		ModPacket packet = ModContent.GetInstance<ActionKit>().GetPacket(32);
		packet.Write((byte)kind);
		return packet;
	}

	public static void SendMove(int player, int number, Run<Player> run) => SendMove(player, number, run == null ? -1 : Moves<Player>.NumberOf(run.Move), run?.Aim ?? default, run?.Seed ?? 0);

	private static void SendMove(int player, int number, int type, Vector2 aim, int seed, int except = -1)
	{
		ModPacket packet = Start(Kinds.Move);
		packet.Write((byte)player);
		packet.Write((byte)number);
		packet.Write7BitEncodedInt(type + 1);
		if (type >= 0)
		{
			packet.WriteVector2(aim);
			packet.Write(seed);
		}
		packet.Send(-1, except);
	}

	public static void SendBuilt(int x, int y)
	{
		ModPacket packet = Start(Kinds.Built);
		packet.Write((short)x);
		packet.Write((short)y);
		packet.Send();
	}

	public static void Receive(BinaryReader reader, int from)
	{
		switch ((Kinds)reader.ReadByte())
		{
			case Kinds.Move:
				int player = reader.ReadByte(), number = reader.ReadByte(), type = reader.Read7BitEncodedInt() - 1;
				(Vector2 aim, int seed) = type >= 0 ? (reader.ReadVector2(), reader.ReadInt32()) : default;
				if (Main.netMode == NetmodeID.Server)
					player = from; // Nobody can move somebody else.
				Move<Player> move = Moves<Player>.Get(type);
				if (player >= Main.maxPlayers || !Main.player[player].active || type >= 0 && move == null || aim.HasNaNs())
					return;
				Main.player[player].GetModPlayer<PlayerActor>().Follow(move, aim, seed, number);
				if (Main.netMode == NetmodeID.Server)
					SendMove(player, number, type, aim, seed, from);
				break;
			case Kinds.Built:
				(int x, int y) = (reader.ReadInt16(), reader.ReadInt16());
				if (Main.netMode == NetmodeID.Server && WorldGen.InWorld(x, y, 1) && Main.player[from].Distance(new Vector2(x, y) * 16) < Reach * 16)
					Built.Note(x, y);
				break;
		}
	}
}
