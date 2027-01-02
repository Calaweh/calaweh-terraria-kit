using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace WindowKit.Words;

/// <summary>
/// How one kind of important word looks in a text of the game, such as the text of a conversation. Everything around it stays as it is.
/// Write a class for each kind. In a language file it is <c>[accent/Danger:the word]</c>; in code, <see cref="Mark"/> writes that.
/// </summary>
public abstract class Accent : ModType
{
	private static readonly Dictionary<string, Accent> all = new(StringComparer.OrdinalIgnoreCase);

	public abstract Color Color { get; }

	/// <summary>Lies under a black bar until the player knows it.</summary>
	public virtual bool Hides => false;

	/// <summary>How far a letter is from its place, in pixels. Called in every frame.</summary>
	/// <param name="letter">0 for the first one.</param>
	/// <param name="time">Seconds.</param>
	public virtual Vector2 Offset(int letter, float time) => Vector2.Zero;

	/// <summary>By its name, or by "Mod/Name" when two mods have the same one. Null when there is none.</summary>
	public static Accent Find(string name) => all.GetValueOrDefault(name ?? "");

	/// <summary>The word as it stands in a text, with this look.</summary>
	public string Mark(string word) => Tag(FullName, word);

	/// <summary>A word that only some know. For the others the text does not contain the word at all, so nobody finds it by other means.</summary>
	public string Mark(string word, bool isKnown) => isKnown ? Tag(FullName + AccentTag.Known, word) : Tag(FullName, new string(word.Select(c => c >= '\u2E80' ? '\u4E00' : 'n').ToArray()));

	private static string Tag(string options, string word) => $"[{AccentTag.Name}/{options}:{word.Replace("[", "").Replace("]", "")}]";

	protected sealed override void Register()
	{
		ModTypeLookup<Accent>.Register(this);
		all.TryAdd(Name, this);
		all[FullName] = this;
	}

	public sealed override void SetupContent() => SetStaticDefaults();

	internal static void Clear() => all.Clear();
}

/// <summary>Something to be afraid of: it trembles.</summary>
public class Danger : Accent
{
	private const float PerSecond = 18;

	public override Color Color => new(255, 120, 105);

	// Whole pixels, and a new place for each letter each time.
	public override Vector2 Offset(int letter, float time)
	{
		uint mixed = unchecked(((uint)(time * PerSecond) * 31 + (uint)letter) * 2654435761u);
		return new Vector2((mixed >> 28) % 3 - 1f, (mixed >> 24 & 15) % 3 - 1f);
	}
}

/// <summary>Something to look forward to: it goes up and down like a wave.</summary>
public class Joy : Accent
{
	public override Color Color => new(255, 221, 110);
	public override Vector2 Offset(int letter, float time) => new(0, MathF.Sin(time * 5 - letter * 0.7f) * 3);
}

/// <summary>Something that not everybody may know.</summary>
public class Secret : Accent
{
	public override Color Color => new(240, 153, 123);
	public override bool Hides => true;
}

/// <summary>A place, a person or a thing. It only has a color.</summary>
public class Subject : Accent
{
	public override Color Color => new(140, 210, 255);
}
