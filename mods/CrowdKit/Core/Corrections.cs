using System;

namespace CrowdKit.Core;

/// <summary>How the server tells a player where those on the screen are: some of them again and again, never all at once.</summary>
public static class Corrections
{
	public const int Every = 6, AtOnce = 85; // Updates; walkers.
	public const int Bytes = 8; // For one: number, band, place and life.
	private const int Grid = 4; // Pixels. Enough for the largest world in 16 bits.

	public static (ushort X, ushort Y) Write(float x, float y) => ((ushort)Math.Clamp(x / Grid, 0, ushort.MaxValue), (ushort)Math.Clamp(y / Grid, 0, ushort.MaxValue));
	public static (float X, float Y) Read((ushort X, ushort Y) place) => (place.X * Grid, place.Y * Grid);
}
