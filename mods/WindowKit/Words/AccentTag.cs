using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace WindowKit.Words;

/// <summary>Teaches the game the tag of <see cref="Accent"/>. It works wherever the game understands its own tags, such as the one for colors.</summary>
public class AccentTag : ModSystem, ITagHandler
{
	internal const string Name = "accent", Known = ",known";

	public override void Load() => ChatManager.Register<AccentTag>(Name);

	public override void Unload()
	{
		// The game has no way to take a tag back. Left behind, it would keep this mod in memory.
		if (typeof(ChatManager).GetField("_handlers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) is System.Collections.IDictionary handlers)
			handlers.Remove(Name);
		Accent.Clear();
	}

	TextSnippet ITagHandler.Parse(string text, Color baseColor, string options)
	{
		bool isKnown = options?.EndsWith(Known, StringComparison.OrdinalIgnoreCase) == true;
		return Accent.Find(isKnown ? options[..^Known.Length] : options) is Accent accent ? new AccentWord(text, accent, isKnown) : new TextSnippet(text, baseColor);
	}
}

/// <summary>A word with an <see cref="Accent"/>, as the game draws it: once for each side of its shadow and once in color.</summary>
public class AccentWord : TextSnippet
{
	private const float Height = 28;
	private static readonly Color Bar = new(10, 10, 14), Edge = new(96, 98, 128);

	// For the text that they were made of. The game copies a word with a part of its text when a line is full.
	private string measured;
	private string[] letters;
	private float[] places;
	private float width;

	public Accent Accent { get; }
	public bool IsHidden { get; }

	public AccentWord(string text, Accent accent, bool isKnown) : base(text, accent.Color)
	{
		Accent = accent;
		IsHidden = accent.Hides && !isKnown;
	}

	/// <summary>Where a letter is drawn, as far as the player wants words to move.</summary>
	public Vector2 OffsetOf(int letter, float time) => IsHidden || WordSettings.Choice.Motion == 0 ? Vector2.Zero : Accent.Offset(letter, time) * (WordSettings.Choice.Motion / 100f);

	private void Measure(DynamicSpriteFont font)
	{
		if (ReferenceEquals(measured, Text))
			return;
		measured = Text;
		letters = Text.Select(c => c.ToString()).ToArray();
		places = letters.Select((_, i) => font.MeasureString(Text[..i]).X).ToArray();
		width = font.MeasureString(Text).X;
	}

	public override bool UniqueDraw(bool justCheckingString, out Vector2 size, SpriteBatch spriteBatch, Vector2 position = default, Color color = default, float scale = 1)
	{
		DynamicSpriteFont font = FontAssets.MouseText.Value;
		Measure(font);
		size = new Vector2(width, Height) * scale;
		if (justCheckingString || spriteBatch == null)
			return true;
		if (IsHidden)
		{
			if (color == Color.Black) // The shadow.
				return true;
			var bar = new Rectangle((int)position.X, (int)position.Y, (int)size.X, (int)(size.Y - 4 * scale));
			spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, Edge);
			bar.Inflate(-1, -1);
			spriteBatch.Draw(TextureAssets.MagicPixel.Value, bar, Bar);
			return true;
		}
		for (int i = 0; i < letters.Length; i++)
			spriteBatch.DrawString(font, letters[i], position + (new Vector2(places[i], 0) + OffsetOf(i, Main.GlobalTimeWrappedHourly)) * scale, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
		return true;
	}
}
