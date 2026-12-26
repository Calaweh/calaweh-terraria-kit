using System;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace PerfKit;

/// <summary>
/// Splits an area into vertical strips and handles them on all cores.
/// The strips are the same on every computer, so a result seeded per strip is repeatable.
/// </summary>
/// <remarks>
/// Only for work where no tile depends on another strip. Not thread-safe, so never use inside:
/// <c>WorldGen.genRand</c>, <c>Main.rand</c>, and vanilla methods that place, kill or frame tiles.
/// </remarks>
public static class ParallelStrips
{
	public const int DefaultWidth = 32;

	public static void Run(Rectangle area, Action<Rectangle> action, int stripWidth = DefaultWidth)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(stripWidth);

		int strips = (area.Width + stripWidth - 1) / stripWidth;
		Parallel.For(0, strips, i =>
		{
			int offset = i * stripWidth;
			action(new Rectangle(area.X + offset, area.Y, Math.Min(stripWidth, area.Width - offset), area.Height));
		});
	}
}
