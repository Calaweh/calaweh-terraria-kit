using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.UI;

namespace WindowKit;

/// <summary>A small window with a question and one button for each answer. An answer closes it.</summary>
public abstract class ChoiceWindow : Window
{
	private const float Narrow = 320, Wide = 420, RowHeight = 44;

	protected abstract string Question { get; }

	/// <summary>A second, smaller line, such as a warning. Null for none.</summary>
	protected virtual string Note => null;

	/// <summary>From top to bottom. Asked when it opens.</summary>
	protected abstract IReadOnlyList<(string Text, Action Do)> Choices();

	protected sealed override UIState Build()
	{
		IReadOnlyList<(string Text, Action Do)> choices = Choices();
		int first = Note == null ? 1 : 2; // The row of the first button.
		var panel = new UIPanel { HAlign = 0.5f, VAlign = 0.35f };
		panel.Width.Set(Note == null ? Narrow : Wide, 0);
		panel.Height.Set(RowHeight * (choices.Count + first) + 24, 0);
		panel.Append(new UIText(Question, 1.1f) { HAlign = 0.5f, Top = { Pixels = 8 } });
		if (Note != null)
			panel.Append(new UIText(Note, 0.85f) { HAlign = 0.5f, Top = { Pixels = RowHeight }, TextColor = new Color(255, 200, 120) });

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
				Close();
				action();
			};
			button.SetSnapPoint("Choice", i);
			panel.Append(button);
		}

		var state = new UIState();
		state.Append(panel);
		return state;
	}
}
