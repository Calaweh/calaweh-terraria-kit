using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;
using WindowKit.Words;

namespace PlaceProbe;

/// <summary>Another mod adds a kind of key word with one class.</summary>
public class Murmur : Accent
{
	public override Color Color => Color.Gray;
	public override Vector2 Offset(int letter, float time) => new(2, 0);
}

/// <summary>Key words in the text of a conversation (GA13). What they look like can only be seen in the game.</summary>
public static class WordChecks
{
	public static void Run(Action<string, string, bool> say)
	{
		List<TextSnippet> Parse(string text) => ChatManager.ParseMessage(text, Color.White);
		var danger = ModContent.GetInstance<Danger>();
		var joy = ModContent.GetInstance<Joy>();
		var secret = ModContent.GetInstance<Secret>();

		List<TextSnippet> parts = Parse("Beware of the [accent/Danger:sealer], they say.");
		say("GA13", $"only the key word may change: {string.Join(" + ", parts.Select(part => part.GetType().Name + " " + part.Text))}", parts.Count == 3 && parts[1] is AccentWord { Text: "sealer", IsHidden: false } word && word.Accent == danger && parts[0].GetType() == typeof(TextSnippet) && parts[2].GetType() == typeof(TextSnippet) && parts[0].Color == Color.White);
		say("GA13", "the color of the game does not work beside it", Parse("[c/FF0000:red] [accent/Joy:feast]")[0].Color == new Color(255, 0, 0));
		say("GA13", "an unknown kind breaks the text", Parse("[accent/Nothing:word]") is [{ Text: "word" } plain] && plain is not AccentWord);
		say("GA13", "a word without a kind breaks the text", Parse("[accent:word]") is [{ Text: "word" }]);
		say("GA13", "a word that is split at the end of a line loses its look", parts[1].CopyMorph("sea") is AccentWord { Text: "sea" } half && half.Accent == danger);

		float[] times = Enumerable.Range(0, 600).Select(i => i / 60f).ToArray();
		Vector2[] Places(Accent accent) => times.SelectMany(time => Enumerable.Range(0, 8).Select(letter => accent.Offset(letter, time))).ToArray();
		say("GA13", "danger does not tremble, or too far", Places(danger).Distinct().Count() == 9 && Places(danger).All(place => Math.Abs(place.X) <= 1 && Math.Abs(place.Y) <= 1));
		say("GA13", "joy does not float, or too far", Places(joy).Min(place => place.Y) < -2.5f && Places(joy).Max(place => place.Y) > 2.5f && Places(joy).All(place => place.X == 0 && Math.Abs(place.Y) <= 3));
		say("GA13", "a name moves", Places(ModContent.GetInstance<Subject>()).All(place => place == Vector2.Zero));

		string closed = secret.Mark("mid[night]", false), open = secret.Mark("mid[night]", true);
		say("GA13", $"somebody can find out a secret: {closed}", !closed.Contains("night") && !closed.Contains("mid") && Parse(closed) is [AccentWord { IsHidden: true }]);
		say("GA13", $"a secret stays hidden from those who know it: {open}", Parse(open) is [AccentWord { IsHidden: false, Text: "midnight" }]);

		var settings = WordSettings.Choice;
		int before = settings.Motion;
		var whisper = (AccentWord)Parse(ModContent.GetInstance<Murmur>().Mark("hush"))[0];
		say("GA13", "another mod cannot add a kind", whisper.Accent is Murmur && whisper.OffsetOf(0, 0) == new Vector2(2, 0));
		settings.Motion = 50;
		bool isHalf = whisper.OffsetOf(0, 0) == new Vector2(1, 0);
		settings.Motion = 0;
		say("GA13", "the setting does not calm the words", isHalf && whisper.OffsetOf(0, 0) == Vector2.Zero);
		settings.Motion = before;

		for (int i = 1; i <= WordPreview.Lines; i++)
		{
			List<TextSnippet> line = Parse(WordPreview.Example(i, false)), known = Parse(WordPreview.Example(i, true));
			say("GA13", $"example {i} is wrong: {WordPreview.Example(i, false)}", line.Any(part => part is AccentWord) && line.Concat(known).All(part => !part.Text.Contains("accent") && !part.Text.Contains("Mods.") && !part.Text.Contains('{')) && !known.Any(part => part is AccentWord { IsHidden: true }));
		}
		say("GA13", "no example has a secret", Parse(WordPreview.Example(WordPreview.Lines, false)).Count(part => part is AccentWord { IsHidden: true }) == 2);
	}
}
