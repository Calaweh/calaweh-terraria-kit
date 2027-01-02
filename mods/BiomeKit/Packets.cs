using System.Collections.Generic;
using System.IO;
using BiomeKit.Biomes;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeKit;

/// <summary>Only changes are sent. Nothing is sent while nothing happens.</summary>
internal static class Packets
{
	private enum Kind : byte { Biomes }

	private static ModPacket Start(Kind kind)
	{
		ModPacket packet = ModContent.GetInstance<BiomeKit>().GetPacket();
		packet.Write((byte)kind);
		return packet;
	}

	public static void SendBiomes(int player, List<(int Biome, byte Strength)> changes, int to = -1, int except = -1)
	{
		if (Main.netMode == NetmodeID.SinglePlayer)
			return;
		ModPacket packet = Start(Kind.Biomes);
		packet.Write((byte)player);
		packet.Write7BitEncodedInt(changes.Count);
		foreach ((int biome, byte strength) in changes)
		{
			packet.Write7BitEncodedInt(biome);
			packet.Write(strength);
		}
		packet.Send(to, except);
	}

	public static void Receive(BinaryReader reader, int from)
	{
		switch ((Kind)reader.ReadByte())
		{
			case Kind.Biomes:
				ReceiveBiomes(reader, from);
				break;
		}
	}

	private static void ReceiveBiomes(BinaryReader reader, int from)
	{
		int number = reader.ReadByte();
		if (Main.netMode == NetmodeID.Server)
			number = from; // Nobody can speak for somebody else.
		int count = reader.Read7BitEncodedInt(), most = BiomeContent.All<Biome>().Count;
		if (count < 0 || count > most || number >= Main.maxPlayers || !Main.player[number].TryGetModPlayer(out BiomePlayer player))
			return;
		var changes = new List<(int, byte)>(count);
		for (int i = 0; i < count; i++)
		{
			(int biome, byte strength) = (reader.Read7BitEncodedInt(), reader.ReadByte());
			if (biome < 0 || biome >= most)
				continue;
			player.Hear(biome, strength);
			changes.Add((biome, strength));
		}
		if (Main.netMode == NetmodeID.Server && changes.Count > 0)
			SendBiomes(number, changes, except: from);
	}
}
