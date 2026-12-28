using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorldKit.Segments;

/// <summary>The parts of this map and the seas between them. Empty in ordinary worlds.</summary>
public class LongMap : ModSystem
{
	/// <summary>From the seam to where the game would end its beach: the same width as at the ends of a world.</summary>
	public const int SeaReach = 380;

	private static readonly List<Segment> all = new();

	public static IReadOnlyList<Segment> Segments => all;

	/// <summary>The part of the map in which this column lies, or null.</summary>
	public static Segment? At(int x)
	{
		foreach (Segment one in all)
		{
			if (x >= one.Left && x < one.Right)
				return one;
		}
		return null;
	}

	/// <summary>How far it is to the middle of the nearest sea between two parts, in tiles.</summary>
	public static int DistanceToSeam(int x)
	{
		int least = int.MaxValue;
		for (int i = 1; i < all.Count; i++)
			least = Math.Min(least, Math.Abs(x - all[i].Left));
		return least;
	}

	internal static void Set(IEnumerable<Segment> segments)
	{
		all.Clear();
		all.AddRange(segments.OrderBy(one => one.Left));
	}

	public override void ClearWorld() => all.Clear();

	public override void SaveWorldData(TagCompound tag)
	{
		if (all.Count > 0)
			tag["segments"] = all.Select(one => one.Save()).ToList();
	}

	public override void LoadWorldData(TagCompound tag) => Set(tag.GetList<TagCompound>("segments").Select(Segment.Load));

	public override void NetSend(BinaryWriter writer)
	{
		writer.Write((byte)all.Count);
		foreach (Segment one in all)
		{
			foreach (int number in new[] { one.Seed, one.Left, one.Width, one.Surface, one.Rock, one.Dungeon, one.Spawn })
				writer.Write(number);
		}
	}

	public override void NetReceive(BinaryReader reader)
	{
		var segments = new List<Segment>();
		for (int left = reader.ReadByte(); left > 0; left--)
			segments.Add(new Segment(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()));
		Set(segments);
	}
}
