using System;
using System.Collections.Generic;
using PlaceKit.Places;

namespace PlaceKit.Settling;

/// <summary>Where a piece stands. In tiles.</summary>
/// <param name="Floor">The first row under the feet, at its middle.</param>
public readonly record struct Lot(Settlement Town, int Left, int Width, int Floor)
{
	/// <summary>In a room: a column with a rope that must stay free, or -1.</summary>
	public int Rope { get; init; } = -1;

	/// <summary>Outside the ground goes up and down: the first row under the feet in each column.</summary>
	public Func<int, int> Ground { get; init; }

	public int Right => Left + Width - 1;
	public int Middle => Left + Width / 2;
	public int FloorAt(int x) => Ground?.Invoke(x) ?? Floor;
}

/// <summary>A drawn plan of one <see cref="Template"/>: its size is known, but nothing stands yet.</summary>
/// <param name="Look">Whatever makes it different from others of the same kind, such as its width.</param>
/// <param name="Build">Puts it into the world and tells the settlement its spots.</param>
public sealed record Piece(Template Kind, int Width, string Look, Action<Lot> Build)
{
	/// <summary>The columns that need level ground, from the left end of the piece. Everywhere else the ground stays uneven.</summary>
	public IReadOnlyList<(int Left, int Width)> Level { get; init; } = new[] { (0, Width) };
}

/// <summary>
/// One room or yard of a settlement, such as a bedroom, a forge or a field. Write a class for each; nothing has to be registered.
/// </summary>
public abstract class Template : PlaceContent
{
	/// <summary>What a settlement asks for, such as "home" or "store". Several templates can serve the same purpose.</summary>
	public abstract string Purpose { get; }

	/// <summary>
	/// A room only furnishes the space between its walls: the <see cref="Arrangement"/> joins many of them to one building, with walls, floors, doors and ropes.
	/// Anything else stands outside.
	/// </summary>
	public virtual bool IsRoom => false;

	/// <summary>How well it fits here. The chance to be chosen grows with it, and 0 is never.</summary>
	public virtual float Suits(Settlement town) => 1;

	/// <summary>Draws a new one. Use only <see cref="Settlement.Random"/>, so that the same seed gives the same town.</summary>
	public abstract Piece Plan(Settlement town);
}
