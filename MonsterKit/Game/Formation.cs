using System;
using Microsoft.Xna.Framework;

namespace MonsterKit.Game;

/// <summary>Turns a place number into a position relative to the leader or player.</summary>
public static class Formation
{
	private const float Spacing = 56;

	/// <summary>Two lines spreading out behind the leader, like geese.</summary>
	/// <param name="heading">1 when the leader faces right, -1 when it faces left.</param>
	public static Vector2 BehindLeader(int place, int heading)
	{
		int row = (place + 1) / 2;
		int side = place % 2 == 0 ? 1 : -1;
		return new Vector2(-heading * row * Spacing, side * row * Spacing * 0.6f);
	}

	/// <summary>Spread evenly around the player, whatever the number of monsters.</summary>
	public static Vector2 AroundPlayer(int place)
	{
		const float goldenAngle = 2.39996f;
		return (place * goldenAngle).ToRotationVector() * (260 + place % 3 * 60);
	}

	private static Vector2 ToRotationVector(this float angle) => new(MathF.Cos(angle), MathF.Sin(angle));
}
