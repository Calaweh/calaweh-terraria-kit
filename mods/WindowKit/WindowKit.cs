using Terraria.ModLoader;

namespace WindowKit;

public class WindowKit : Mod
{
	public override void Unload() => Window.All.Clear();
}
