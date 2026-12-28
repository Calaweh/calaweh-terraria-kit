using Terraria.ModLoader.IO;

namespace WorldKit.Segments;

/// <summary>One part of a long map: a whole world as the game itself makes it, with a beach at both ends. In tiles.</summary>
/// <param name="Surface">Where the sky ends. Below <paramref name="Rock"/> are the caves.</param>
public readonly record struct Segment(int Seed, int Left, int Width, int Surface, int Rock, int Dungeon, int Spawn)
{
	public int Right => Left + Width;
	public int Middle => Left + Width / 2;

	public TagCompound Save() => new() { ["seed"] = Seed, ["left"] = Left, ["width"] = Width, ["surface"] = Surface, ["rock"] = Rock, ["dungeon"] = Dungeon, ["spawn"] = Spawn };

	public static Segment Load(TagCompound tag) => new(tag.GetInt("seed"), tag.GetInt("left"), tag.GetInt("width"), tag.GetInt("surface"), tag.GetInt("rock"), tag.GetInt("dungeon"), tag.GetInt("spawn"));
}
