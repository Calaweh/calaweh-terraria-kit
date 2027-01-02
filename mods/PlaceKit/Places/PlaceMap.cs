using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Layouts;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;

namespace PlaceKit.Places;

/// <summary>
/// Shows places on the map of a player who has seen them. The map of the game remembers what each player has seen, so nothing is saved or sent for this.
/// <see cref="GlobalPlace.IsOnMap"/> and <see cref="GlobalPlace.MapIcon"/> change what is shown.
/// </summary>
public class PlaceMap : ModMapLayer
{
	private const float Larger = 1.25f; // Under the mouse.

	public override void Draw(ref MapOverlayDrawContext context, ref string text)
	{
		foreach (Place place in Atlas.All)
		{
			if (!IsShown(place, Main.Map.IsRevealed))
				continue;
			Texture2D icon = IconOf(place).Value;
			if (context.Draw(icon, place.Area.Center.ToVector2(), Color.White, new SpriteFrame(1, 1), 1, Larger, Alignment.Center).IsMouseOver)
				text = TextOf(place);
		}
	}

	/// <param name="isSeen">Whether the player has seen this tile.</param>
	public static bool IsShown(Place place, Func<int, int, bool> isSeen)
	{
		bool isOnMap = !place.IsBand; // Nobody knows where they are now.
		Atlas.ForGlobals(global => isOnMap &= global.IsOnMap(place));
		return isOnMap && (IsSeen(place.Area.Center) || place.Spots.Any(spot => IsSeen(spot.Tile)));

		bool IsSeen(Point tile) => WorldGen.InWorld(tile.X, tile.Y) && isSeen(tile.X, tile.Y);
	}

	/// <summary>The name, and the rank if it has one.</summary>
	public static string TextOf(Place place) => place.Get<Standing>().Rank is Rank rank ? $"{place.DisplayName} ({rank.DisplayName.Value})" : place.DisplayName;

	private static Asset<Texture2D> IconOf(Place place)
	{
		Asset<Texture2D> icon = null;
		Atlas.ForGlobals(global => icon ??= global.MapIcon(place));
		return icon ?? ModContent.Request<Texture2D>(ModContent.GetInstance<LayoutFlag>().Texture, AssetRequestMode.ImmediateLoad);
	}
}
