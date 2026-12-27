using System.IO;
using ActionKit.Game;
using Terraria.ModLoader;

namespace ActionKit;

public class ActionKit : Mod
{
	public override void HandlePacket(BinaryReader reader, int whoAmI) => Packets.Receive(reader, whoAmI);
}
