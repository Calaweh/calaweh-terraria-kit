using System.IO;
using ClassKit.Game;
using Microsoft.Xna.Framework.Input;
using Terraria.ModLoader;

namespace ClassKit;

public class ClassKit : Mod
{
	/// <summary>One key for each meter, in the order in which the player chose them.</summary>
	public static ModKeybind[] MeterKeys { get; private set; }

	public override void Load() => MeterKeys = new[]
	{
		KeybindLoader.RegisterKeybind(this, "Meter1", Keys.V),
		KeybindLoader.RegisterKeybind(this, "Meter2", Keys.G),
		KeybindLoader.RegisterKeybind(this, "Meter3", "None"),
		KeybindLoader.RegisterKeybind(this, "Meter4", "None"),
	};

	public override void PostSetupContent() => Perks.ConnectClasses();

	public override void HandlePacket(BinaryReader reader, int whoAmI) => Packets.Receive(reader, whoAmI);

	public override void Unload()
	{
		MeterKeys = null;
		Perks.Clear();
	}
}
