using System;

namespace ClassKit.Core;

public static class Levels
{
	/// <summary>The level that somebody with this experience has. Everybody starts at level 1.</summary>
	/// <param name="needed">The experience to get from the given level to the next.</param>
	public static int At(int experience, int highest, Func<int, int> needed)
	{
		int level = 1;
		while (level < highest && experience >= needed(level))
			experience -= needed(level++);
		return level;
	}
}
