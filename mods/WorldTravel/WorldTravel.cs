using Terraria.ModLoader;

namespace WorldTravel;

public class WorldTravel : Mod
{
	public override void Load()
	{
		for (int i = 1; i < Lands.FarLands.Maps; i++)
			AddContent(new Lands.FarLands(i));
	}
}
