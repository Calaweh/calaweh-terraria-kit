using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace WorldTravel.Boats;

/// <summary>The window that asks where to sail. Every world of this mod is listed by itself.</summary>
[Autoload(Side = ModSide.Client)]
public class HarborMenu : ModSystem
{
	private const float MaxDistance = 12 * 16, PanelWidth = 320, RowHeight = 44;

	private static UserInterface window;
	private static Point boat;
	private static LocalizedText title, home, stay;

	public static bool IsOpen => window?.CurrentState != null;

	public override void Load()
	{
		window = new UserInterface();
		title = Mod.GetLocalization("Harbor.Title");
		home = Mod.GetLocalization("Harbor.Home");
		stay = Mod.GetLocalization("Harbor.Stay");
	}

	public override void Unload() => window = null;

	public static void Open(Point topLeft)
	{
		boat = topLeft;
		Main.playerInventory = false; // Opening the inventory with Escape closes this window.
		Main.npcChatText = "";
		Main.LocalPlayer.SetTalkNPC(-1);
		window.SetState(Build());
		SoundEngine.PlaySound(SoundID.MenuOpen);
	}

	public static void Close()
	{
		if (!IsOpen)
			return;

		window.SetState(null);
		SoundEngine.PlaySound(SoundID.MenuClose);
	}

	private static UIState Build()
	{
		var choices = new List<(string Text, Action Do)>();
		if (SubworldSystem.Current != null)
			choices.Add((home.Value, Sailor.SailHome));
		foreach (Subworld world in ModContent.GetContent<Subworld>().Where(w => w.Mod == ModContent.GetInstance<WorldTravel>() && w != SubworldSystem.Current))
			choices.Add((world.DisplayName.Value, () => Sailor.SailTo(world)));
		choices.Add((stay.Value, () => { }));

		var panel = new UIPanel { HAlign = 0.5f, VAlign = 0.35f };
		panel.Width.Set(PanelWidth, 0);
		panel.Height.Set(RowHeight * (choices.Count + 1) + 24, 0);
		panel.OnUpdate += element =>
		{
			if (element.IsMouseHovering)
				Main.LocalPlayer.mouseInterface = true;
		};
		panel.Append(new UIText(title, 1.1f) { HAlign = 0.5f, Top = { Pixels = 8 } });

		for (int i = 0; i < choices.Count; i++)
		{
			(string text, Action action) = choices[i];
			var button = new UITextPanel<string>(text) { HAlign = 0.5f, Width = { Percent = 1 }, Top = { Pixels = RowHeight * (i + 1) } };
			Color normal = button.BackgroundColor;
			button.OnMouseOver += (_, _) =>
			{
				button.BackgroundColor = new Color(73, 94, 171);
				SoundEngine.PlaySound(SoundID.MenuTick);
			};
			button.OnMouseOut += (_, _) => button.BackgroundColor = normal;
			button.OnLeftClick += (_, _) =>
			{
				Close();
				action();
			};
			panel.Append(button);
		}

		var state = new UIState();
		state.Append(panel);
		return state;
	}

	public override void UpdateUI(GameTime gameTime)
	{
		if (!IsOpen)
			return;

		Player player = Main.LocalPlayer;
		bool far = Vector2.Distance(player.Center, new Vector2(boat.X + BoatTile.Width / 2f, boat.Y + BoatTile.Height / 2f) * 16) > MaxDistance;
		if (far || player.dead || Main.playerInventory || !Main.tile[boat.X, boat.Y].HasTile || Main.tile[boat.X, boat.Y].TileType != ModContent.TileType<BoatTile>())
			Close();
		else
			window.Update(gameTime);
	}

	public override void OnWorldUnload() => window?.SetState(null);

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int mouse = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
		if (mouse < 0)
			return;

		layers.Insert(mouse, new LegacyGameInterfaceLayer("WorldTravel: Harbor", () =>
		{
			if (IsOpen)
				window.Draw(Main.spriteBatch, new GameTime());
			return true;
		}, InterfaceScaleType.UI));
	}
}
