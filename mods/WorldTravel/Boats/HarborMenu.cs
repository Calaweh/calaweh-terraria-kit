using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;
using WindowKit;
using WorldTravel.Lands;

namespace WorldTravel.Boats;

/// <summary>The window that asks where to sail. Every world of this mod is listed by itself.</summary>
[Autoload(Side = ModSide.Client)]
public class HarborMenu : ChoiceWindow
{
	private const float MaxDistance = 12 * 16;

	private Point boat;

	private string Text(string key) => Mod.GetLocalization("Harbor." + key).Value;

	protected override string Question => Text("Title");

	public static void Open(Point topLeft)
	{
		var menu = ModContent.GetInstance<HarborMenu>();
		menu.boat = topLeft;
		menu.Open();
	}

	protected override IReadOnlyList<(string Text, Action Do)> Choices()
	{
		var choices = new List<(string Text, Action Do)>();
		if (Voyage.SideOf(boat) is not 0 and int side && SubworldSystem.Current is WideLands here && here.Beyond(side) is WideLands next && next != here)
			choices.Add((Mod.GetLocalization("Harbor.Onward").Format(next.DisplayName.Value), () => Sailor.SailOn(next, side)));
		if (SubworldSystem.Current != null)
			choices.Add((Text("Home"), Sailor.SailHome));
		foreach (Subworld world in ModContent.GetContent<Subworld>().Where(w => w.Mod == Mod && w != SubworldSystem.Current && w is not FarLands))
			choices.Add((world.DisplayName.Value, () => Sailor.SailTo(world)));
		choices.Add((Text("Stay"), () => { }));
		return choices;
	}

	protected override bool MayStay
	{
		get
		{
			Tile tile = Main.tile[boat.X, boat.Y];
			return tile.HasTile && tile.TileType == ModContent.TileType<BoatTile>() && Vector2.Distance(Main.LocalPlayer.Center, new Vector2(boat.X + BoatTile.Width / 2f, boat.Y + BoatTile.Height / 2f) * 16) <= MaxDistance;
		}
	}
}
