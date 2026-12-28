using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Places;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace PlaceKit.Sides;

/// <summary>Shows a player whom they fight: red swords over the head of everybody who lives there. Also how long the key has been held.</summary>
public class WarMarks : GlobalNPC
{
	private const int Above = 26;

	public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (npc.IsABestiaryIconDummy || npc.GetGlobalNPC<Member>().Home is not Place home || !War.IsAtWar(Main.LocalPlayer, home))
			return;
		Texture2D mark = ModContent.Request<Texture2D>("PlaceKit/Art/WarMark", AssetRequestMode.ImmediateLoad).Value;
		Vector2 place = npc.Top - screenPos - new Vector2(0, Above + 2 * MathF.Sin(Main.GlobalTimeWrappedHourly * 4));
		spriteBatch.Draw(mark, place.Floor(), null, Color.White, 0, mark.Size() / 2, 1, SpriteEffects.None, 0);
	}
}

[Autoload(Side = ModSide.Client)]
public class WarKeyText : ModSystem
{
	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int mouse = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
		if (mouse < 0)
			return;
		layers.Insert(mouse, new LegacyGameInterfaceLayer("PlaceKit: War", () =>
		{
			WarKey key = Main.LocalPlayer.GetModPlayer<WarKey>();
			if (key.Target is Place place && key.Held > 0)
				Main.instance.MouseText(Mod.GetLocalization("War.Hold").Format(place.DisplayName, key.Held));
			return true;
		}, InterfaceScaleType.UI));
	}
}
