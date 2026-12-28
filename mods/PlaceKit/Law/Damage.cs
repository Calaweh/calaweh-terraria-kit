using Microsoft.Xna.Framework;
using PlaceKit.Hearts;
using PlaceKit.Layouts;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace PlaceKit.Law;

/// <summary>Notices which player breaks the buildings of a place: with tools, or with bombs. Walls behind do not count, because nobody remembers who has put them there.</summary>
internal static class Damage
{
	private static Rectangle last; // The rest of a piece of furniture falls in the same moment.
	private static uint when;

	/// <summary>Asked before the tile is gone, and before <see cref="Ground"/> forgets who has put it there.</summary>
	public static void Note(int x, int y)
	{
		if (Loot.Breaker is not Player player || Atlas.All.Count == 0 || Ground.IsNatural(Main.tile[x, y].TileType) || Atlas.At(x, y) is not Place place)
			return;
		if (when == Main.GameUpdateCount && last.Contains(x, y) || place.Get<Population>().All.Count == 0 || Worker.IsScaffold(new Point(x, y)) || TileLoader.GetTile(Main.tile[x, y].TileType) is AltarTile or LayoutFlagTile)
			return;
		var all = new Rectangle(x, y, 1, 1);
		if (TileObjectData.GetTileData(Main.tile[x, y]) is { } data && data.Width * data.Height > 1)
		{
			var corner = TileObjectData.TopLeft(x, y);
			all = new Rectangle(corner.X, corner.Y, data.Width, data.Height);
			(last, when) = (all, Main.GameUpdateCount);
		}
		var ground = place.Get<Ground>();
		for (int i = all.Left; i < all.Right; i++)
		{
			for (int j = all.Top; j < all.Bottom; j++)
			{
				if (ground.IsFromPlayer(i, j))
					return;
			}
		}
		place.Get<Favour>().Do<BrokeBuilding>(player);
	}
}
