using System.IO;
using CrowdKit.Game;
using Terraria.ModLoader;

namespace CrowdKit;

public class CrowdKit : Mod
{
	public override void HandlePacket(BinaryReader reader, int whoAmI) => Packets.Receive(reader, whoAmI);
}
