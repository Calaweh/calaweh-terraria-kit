using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ClassKit.Game;

/// <summary>
/// The only traffic: what a player chose, that a meter was released, and that a bond was triggered. Nothing is sent while nothing happens.
/// The server passes it on to the others.
/// </summary>
internal static class Packets
{
	private enum Kind : byte { Choices, Release, Trigger }

	public static void SendChoices(Player player, int to = -1, int except = -1)
	{
		if (Start(Kind.Choices, player) is not ModPacket packet)
			return;
		BuildPlayer build = player.Build();
		Write(packet, build.Classes);
		Write(packet, build.Talents);
		Write(packet, build.Meters);
		packet.Send(to, except);
	}

	public static void SendRelease(Player player, Meter meter, bool isNew, int to = -1, int except = -1)
	{
		if (Start(Kind.Release, player) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(meter.Type);
		packet.Write7BitEncodedInt(player.Build().Gauge(meter).Remaining);
		packet.Write(isNew);
		packet.Send(to, except);
	}

	public static void SendTrigger(Player player, Bond bond, int except = -1)
	{
		if (Start(Kind.Trigger, player) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(bond.Type);
		packet.Send(-1, except);
	}

	private static ModPacket Start(Kind kind, Player player)
	{
		if (Main.netMode == NetmodeID.SinglePlayer)
			return null;
		ModPacket packet = ModContent.GetInstance<ClassKit>().GetPacket();
		packet.Write((byte)kind);
		packet.Write((byte)player.whoAmI);
		return packet;
	}

	private static void Write<T>(BinaryWriter writer, IReadOnlyList<T> perks) where T : Perk
	{
		writer.Write((byte)perks.Count);
		foreach (T perk in perks)
			writer.Write7BitEncodedInt(perk.Type);
	}

	/// <summary>Unknown numbers become null.</summary>
	private static List<T> Read<T>(BinaryReader reader) where T : Perk
	{
		var perks = new List<T>();
		for (int count = reader.ReadByte(); count > 0; count--)
			perks.Add(Perks.Get<T>(reader.Read7BitEncodedInt()));
		return perks;
	}

	public static void Receive(BinaryReader reader, int whoAmI)
	{
		bool isServer = Main.netMode == NetmodeID.Server;
		var kind = (Kind)reader.ReadByte();
		int named = reader.ReadByte();
		Player player = Main.player[isServer ? whoAmI : named]; // A player can only speak for themselves.
		BuildPlayer build = player.Build();
		switch (kind)
		{
			case Kind.Choices:
				build.Receive(Read<CharacterClass>(reader), Read<Talent>(reader), Read<Meter>(reader));
				if (isServer)
					SendChoices(player, except: whoAmI);
				break;
			case Kind.Release:
				var meter = Perks.Get<Meter>(reader.Read7BitEncodedInt());
				int remaining = reader.Read7BitEncodedInt();
				bool isNew = reader.ReadBoolean();
				if (meter == null)
					break;
				build.ReceiveRelease(meter, System.Math.Min(remaining, meter.Duration(player)), isNew);
				if (isServer && build.Gauge(meter).Released)
					SendRelease(player, meter, isNew, except: whoAmI);
				break;
			case Kind.Trigger:
				if (Perks.Get<Bond>(reader.Read7BitEncodedInt()) is not Bond bond)
					break;
				build.StartBond(bond);
				if (isServer)
					SendTrigger(player, bond, whoAmI);
				break;
		}
	}
}
