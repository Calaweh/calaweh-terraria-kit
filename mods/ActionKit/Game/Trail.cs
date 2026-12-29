using System;
using ActionKit.Core;
using Microsoft.Xna.Framework;

namespace ActionKit.Game;

/// <summary>
/// A ribbon behind something that moves, drawn on the <see cref="Canvas"/>. Keep one for each thing, and call <see cref="Follow"/> in every update:
/// <code>trail ??= new Trail(along => 8 * (1 - along), along => Color.Lerp(Color.White, Color.Transparent, along)); trail.Follow(Projectile.Center);</code>
/// When the thing is gone, <see cref="Leave"/> lets the rest fade by itself. Nothing is sent, and the server does nothing.
/// </summary>
/// <param name="width">Half of the width in pixels, from 0 at the head to 1 at the end.</param>
/// <param name="color">The colour, in the same way.</param>
/// <param name="length">So many updates long, at most <see cref="Longest"/>.</param>
public sealed class Trail(Func<float, float> width, Func<float, Color> color, int length = 20)
{
	public const int Longest = 40;

	private readonly Vector2[] way = new Vector2[Math.Clamp(length, 2, Longest)];

	/// <summary>How many places it remembers now.</summary>
	public int Count { get; private set; }

	internal bool IsLeft { get; private set; }

	internal Vector2 Head => way[0];

	/// <summary>Adds the place where the thing is now, and shows the trail until the next update.</summary>
	/// <returns>False when it is not shown: out of sight, too many at once, or switched off.</returns>
	public bool Follow(Vector2 at)
	{
		if (IsLeft)
			return false;
		for (int i = Math.Min(Count, way.Length - 1); i > 0; i--)
			way[i] = way[i - 1];
		way[0] = at;
		Count = Math.Min(Count + 1, way.Length);
		return Canvas.Show(this);
	}

	/// <summary>After something has jumped to another place, so that no line is drawn between the two.</summary>
	public void Break() => Count = 0;

	/// <summary>The thing is gone. The trail gets shorter in every update until nothing is left.</summary>
	public void Leave()
	{
		if (!IsLeft && Count > 1)
			IsLeft = Canvas.Keep(this);
	}

	/// <returns>False when nothing is left.</returns>
	internal bool Shorten() => (Count = Math.Max(0, Count - 1)) > 1;

	internal int Build(Span<Ribbon.Cut> cuts) => Ribbon.Build(way.AsSpan(0, Count), width, cuts);

	internal Color ColorAt(float along) => color(along);
}
