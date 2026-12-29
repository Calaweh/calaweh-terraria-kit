using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace WindowKit;

/// <summary>Updates and draws every <see cref="Window"/>.</summary>
[Autoload(Side = ModSide.Client)]
internal class Windows : ModSystem
{
	private (int, int) screen; // In units of the interface, so it also changes with its scale.

	public override void OnWorldUnload()
	{
		foreach (Window window in Window.All)
			window.Interface.SetState(null);
	}

	public override void UpdateUI(GameTime time)
	{
		bool isSteering = false, isOther = screen != (Main.screenWidth, Main.screenHeight);
		screen = (Main.screenWidth, Main.screenHeight);
		foreach (Window window in Window.All)
		{
			window.Look();
			if (!window.IsOpen)
				continue;
			if (isOther)
				window.Interface.Recalculate();
			if (!isSteering && window.UsesGamepad)
				isSteering = Pad.Steer(window);
			if (!window.IsOpen) // Closed with the gamepad.
				continue;
			window.Interface.Update(time);
			if (window.IsOpen && window.Interface.CurrentState.Children.Any(child => child.ContainsPoint(new Vector2(Main.mouseX, Main.mouseY))))
				Main.LocalPlayer.mouseInterface = true; // No weapon is used by a click on it.
		}
		if (!isSteering)
			Pad.Rest();
	}

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		foreach (Window window in Window.All.Where(window => window.IsOpen))
		{
			int place = window.After == null ? layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text") : layers.FindIndex(layer => layer.Name == window.After) + 1;
			if (place < 0 || place == 0 && window.After != null)
				continue;
			layers.Insert(place, new LegacyGameInterfaceLayer("WindowKit: " + window.FullName, () =>
			{
				if (!window.IsOpen)
					return true;
				Pad.Point();
				window.Interface.Draw(Main.spriteBatch, new GameTime());
				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
