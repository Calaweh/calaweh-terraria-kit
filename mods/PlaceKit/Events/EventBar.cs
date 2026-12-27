using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Places;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace PlaceKit.Events;

/// <summary>Shows what is going on at the nearest place, at the top of the screen.</summary>
[Autoload(Side = ModSide.Client)]
public class EventBar : ModSystem
{
	private const int Width = 300, Height = 58, Top = 24;

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int inventory = layers.FindIndex(layer => layer.Name == "Vanilla: Inventory");
		if (inventory >= 0)
			layers.Insert(inventory, new LegacyGameInterfaceLayer("PlaceKit: Event", Draw, InterfaceScaleType.UI));
	}

	private static Happening Nearest()
	{
		Happening found = null;
		float best = Happening.Near;
		foreach (Place place in Atlas.All)
		{
			if (place.Get<Happening>() is { Event: not null } happening && place.DistanceTo(Main.LocalPlayer.Center) is float distance && distance < best)
				(found, best) = (happening, distance);
		}
		return found;
	}

	private static bool Draw()
	{
		if (Main.playerInventory || Nearest() is not Happening happening)
			return true;
		string Text(string key, params object[] values) => Language.GetTextValue("Mods.PlaceKit.EventBar." + key, values);

		SpriteBatch batch = Main.spriteBatch;
		var box = new Rectangle((Main.screenWidth - Width) / 2, Top, Width, Height);
		Utils.DrawInvBG(batch, box, new Color(40, 32, 58) * 0.85f);
		Utils.DrawBorderString(batch, $"{happening.Event.DisplayName} - {happening.Place.DisplayName}", new Vector2(box.Center.X, box.Y + 7), Color.White, 0.85f, 0.5f);

		var bar = new Rectangle(box.X + 14, box.Y + 28, box.Width - 28, 8);
		batch.Draw(TextureAssets.MagicPixel.Value, bar, Color.Black * 0.6f);
		batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(bar.X, bar.Y, (int)(bar.Width * happening.Progress), bar.Height), new Color(236, 154, 60));

		var details = new List<string>();
		if (happening.Count is { All: > 0, Now: > 0 } count)
			details.Add(Text("Wave", count.Now, count.All));
		if (happening.Direction != 0)
			details.Add(Text(happening.Direction < 0 ? "Left" : "Right"));
		Utils.DrawBorderString(batch, string.Join("   ", details), new Vector2(box.Center.X, box.Y + 39), Color.LightGray, 0.7f, 0.5f);
		return true;
	}
}
