using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace GenProbe;

public class GenProbe : Mod
{
}

/// <summary>Writes "milliseconds, fingerprint of all tiles, name" of each step to $PROBE.gen. Only the desert and the last step have a fingerprint.</summary>
public class Times : ModSystem
{
	private static readonly string File = Environment.GetEnvironmentVariable("PROBE") + ".gen";

	public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
	{
		for (int i = 0; i < tasks.Count; i++)
		{
			GenPass pass = tasks[i];
			if (!pass.Enabled)
				continue;
			bool last = i == tasks.Count - 1;
			tasks[i] = new PassLegacy(pass.Name, (progress, configuration) =>
			{
				long start = Stopwatch.GetTimestamp();
				pass.Apply(progress, configuration);
				double time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
				string fingerprint = last || pass.Name == "Full Desert" ? Fingerprint() : "-";
				System.IO.File.AppendAllText(File, string.Create(CultureInfo.InvariantCulture, $"{time:F0}\t{fingerprint}\t{pass.Name}\n"));
			}, pass.Weight);
		}
	}

	private static string Fingerprint()
	{
		ulong hash = 14695981039346656037;
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			for (int y = 0; y < Main.maxTilesY; y++)
			{
				Tile tile = Main.tile[x, y];
				ulong all = (ulong)tile.WallType << 32 | (ulong)tile.LiquidAmount << 24 | (ulong)tile.Slope << 20 | (tile.HasTile ? tile.TileType + 1ul : 0);
				hash = (hash ^ all) * 1099511628211;
			}
		}
		return hash.ToString("x");
	}
}
