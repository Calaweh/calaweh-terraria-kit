using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.UI;

namespace WorldTravel;

/// <summary>A small window with a question and one button for each answer.</summary>
public static class ChoicePanel
{
	private const float Width = 320, WidthWithNote = 420, RowHeight = 44;

	/// <param name="close">Called before the chosen action.</param>
	/// <param name="note">A second, smaller line below the title.</param>
	public static UIState Build(LocalizedText title, IReadOnlyList<(string Text, Action Do)> choices, Action close, string note = null)
	{
		int first = note == null ? 1 : 2; // The row of the first button.
		var panel = new UIPanel { HAlign = 0.5f, VAlign = 0.35f };
		panel.Width.Set(note == null ? Width : WidthWithNote, 0);
		panel.Height.Set(RowHeight * (choices.Count + first) + 24, 0);
		panel.OnUpdate += element =>
		{
			if (element.IsMouseHovering)
				Main.LocalPlayer.mouseInterface = true;
		};
		panel.Append(new UIText(title, 1.1f) { HAlign = 0.5f, Top = { Pixels = 8 } });
		if (note != null)
			panel.Append(new UIText(note, 0.85f) { HAlign = 0.5f, Top = { Pixels = RowHeight }, TextColor = new Color(255, 200, 120) });

		for (int i = 0; i < choices.Count; i++)
		{
			(string text, Action action) = choices[i];
			var button = new UITextPanel<string>(text) { HAlign = 0.5f, Width = { Percent = 1 }, Top = { Pixels = RowHeight * (i + first) } };
			Color normal = button.BackgroundColor;
			button.OnMouseOver += (_, _) =>
			{
				button.BackgroundColor = new Color(73, 94, 171);
				SoundEngine.PlaySound(SoundID.MenuTick);
			};
			button.OnMouseOut += (_, _) => button.BackgroundColor = normal;
			button.OnLeftClick += (_, _) =>
			{
				close();
				action();
			};
			panel.Append(button);
		}

		var state = new UIState();
		state.Append(panel);
		return state;
	}
}
