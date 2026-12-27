using System.IO;
using Microsoft.Xna.Framework.Input;
using Terraria.ModLoader;

namespace PlaceKit;

public class PlaceKit : Mod
{
	/// <summary>Held for a second to attack the place under the mouse.</summary>
	public static ModKeybind AttackKey { get; private set; }

	public override void Load() => AttackKey = KeybindLoader.RegisterKeybind(this, "Attack", Keys.K);

	public override void Unload() => AttackKey = null;

	public override void HandlePacket(BinaryReader reader, int whoAmI) => Packets.Receive(reader, whoAmI);
}
