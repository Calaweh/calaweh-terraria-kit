using System;
using System.Collections.Generic;
using System.Linq;
using ClassKit.Core;
using ClassKit.Game;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace Infuser.Medicine;

/// <summary>A syringe for every bar that a drug gave. It empties while the bar works.</summary>
[Autoload(Side = ModSide.Client)]
public class MeterBars : ModSystem
{
	private static readonly Rectangle Hole = new(26, 10, 80, 12); // In the picture.
	private const int FromBottom = 76, Between = 36;

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int bars = layers.FindIndex(layer => layer.Name == "Vanilla: Resource Bars");
		if (bars >= 0)
			layers.Insert(bars + 1, new LegacyGameInterfaceLayer("Infuser: Bars", Draw, InterfaceScaleType.UI));
	}

	private static bool Draw()
	{
		Player player = Main.LocalPlayer;
		if (player.dead || player.ghost)
			return true;
		int row = 0;
		foreach (DrugMeter meter in player.Build().Meters.OfType<DrugMeter>())
			Draw(player, meter, new Point(Main.screenWidth / 2, Main.screenHeight - FromBottom - Between * row++));
		return true;
	}

	private static void Draw(Player player, DrugMeter meter, Point middle)
	{
		Texture2D bar = ModContent.Request<Texture2D>("Infuser/Art/Bar", AssetRequestMode.ImmediateLoad).Value;
		Gauge gauge = player.Build().Gauge(meter);
		float fill = gauge.Released ? (float)gauge.Remaining / meter.Duration(player) : gauge.Fill;
		bool bright = gauge.Released || gauge.Full;
		Color[] colors = meter.Drug.Colors;
		var place = new Rectangle(middle.X - bar.Width / 2, middle.Y - bar.Height / 2, bar.Width, bar.Height);
		if (bright && Main.GameUpdateCount / 4 % 2 == 0)
			place.X += Main.rand.Next(-1, 2); // Trembles.

		Main.spriteBatch.Draw(bar, place, Color.White);
		int width = (int)(Hole.Width * Math.Clamp(fill, 0, 1)) / 2 * 2;
		int pulse = bright ? (int)(Main.GameUpdateCount / 6 % 2) : 0;
		var medicine = new Rectangle(place.X + Hole.X, place.Y + Hole.Y, width, Hole.Height);
		Fill(medicine, colors[1 + pulse]);
		Fill(new Rectangle(medicine.X, medicine.Y + 2, width, 6), colors[2 + pulse]);
		Fill(new Rectangle(medicine.X, medicine.Y + 2, width, 2), colors[3 + pulse]);
		if (width > 2)
			Fill(new Rectangle(medicine.Right - 2, medicine.Y, 2, Hole.Height), colors[4]);

		if (place.Contains(Main.MouseScreen.ToPoint()) && !Main.playerInventory)
			Main.instance.MouseText($"{meter.DisplayName} {fill:P0}\n{meter.Description}");
	}

	private static void Fill(Rectangle area, Color color) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, color);
}
