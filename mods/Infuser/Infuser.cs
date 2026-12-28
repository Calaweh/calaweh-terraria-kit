using System.IO;
using Infuser.Chair;
using Infuser.Medicine;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Infuser;

/// <summary>The only traffic: that an injection began or was broken off, so that the others see it. What it gives is sent by ClassKit.</summary>
public class Infuser : Mod
{
	private const byte Stopped = byte.MaxValue; // Instead of the number of a drug.

	/// <param name="drug">Null when the injection was broken off.</param>
	internal static void Send(Player player, Drug drug, int except = -1)
	{
		if (Main.netMode == NetmodeID.SinglePlayer)
			return;
		ModPacket packet = ModContent.GetInstance<Infuser>().GetPacket();
		packet.Write((byte)player.whoAmI);
		packet.Write((byte)(drug?.Type ?? Stopped));
		packet.Send(-1, except);
	}

	public override void HandlePacket(BinaryReader reader, int whoAmI)
	{
		int named = reader.ReadByte();
		int type = reader.ReadByte();
		bool isServer = Main.netMode == NetmodeID.Server;
		Player player = Main.player[isServer ? whoAmI : named]; // A player can only speak for themselves.
		if (type != Stopped && type >= Drug.All.Count)
			return;
		Drug drug = type == Stopped ? null : Drug.All[type];
		player.GetModPlayer<Sitter>().Hear(drug);
		if (isServer)
			Send(player, drug, whoAmI);
	}
}
