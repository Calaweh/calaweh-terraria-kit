using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WorldKit.Segments;
using WorldTravel.Boats;
using WorldTravel.Lands;

namespace VillageProbe;

/// <summary>Whether a map of the wide lands is the same when somebody comes back, and whether its piers lead to the next one. Only with VOYAGE set.</summary>
public class Voyages : ModSystem
{
	private static readonly string Folder = Environment.GetEnvironmentVariable("VOYAGE");

	private readonly List<string> lines = new();
	private int time;
	private string[] loaded;
	private byte[] tiles;

	private static string Saved => $"{Folder}/saved-{((WideLands)SubworldSystem.Current).Number}.txt";
	private static bool IsHere => Folder != null && SubworldSystem.Current is WideLands;

	private void Say(string number, string what, double value, double limit = 0) => lines.Add(FormattableString.Invariant($"check\t{number}\t{what}\t{value}\t{limit}\t"));

	/// <summary>What must be there again, one line for each thing.</summary>
	private static string[] Everything()
	{
		var all = new List<string>();
		for (int x = 0; x < Main.maxTilesX; x++)
		{
			ulong mark = 14695981039346656037;
			for (int y = 0; y < Main.maxTilesY; y++)
			{
				Tile tile = Main.tile[x, y];
				mark = (mark ^ (uint)(tile.HasTile ? tile.TileType + 1 : 0) ^ (ulong)tile.WallType << 16) * 1099511628211;
			}
			all.Add($"column {x} {mark}");
		}
		all.AddRange(Main.chest.Where(chest => chest != null).Select(chest => $"chest {chest.x} {chest.y} {string.Join(",", chest.item.Where(item => item != null && !item.IsAir).Select(item => $"{item.type}x{item.stack}"))}"));
		all.AddRange(Main.sign.Where(sign => sign != null).Select(sign => $"sign {sign.x} {sign.y} {sign.text}".ReplaceLineEndings(" ")));
		all.AddRange(LongMap.Segments.Select(part => $"part {part}"));
		all.AddRange(Atlas.All.Select(place => $"place {place.Key} {place.Area} {string.Join(",", place.Get<Population>().All.Select(who => $"{who.Name}/{who.Job.Name}/{who.Bed}"))}"));
		all.Add($"piers {Voyage.PierOn(-1)} {Voyage.PierOn(1)}");
		return all.ToArray();
	}

	public override void LoadWorldData(TagCompound tag) { } // The game wants both.

	public override void SaveWorldData(TagCompound tag)
	{
		if (!IsHere)
			return;
		File.WriteAllBytes(Saved + ".tiles", Tiles());
		File.WriteAllLines(Saved + ".new", Everything());
		File.Move(Saved + ".new", Saved, true);
	}

	public override void PostUpdateEverything()
	{
		if (!IsHere)
			return;
		if (loaded == null)
			(loaded, tiles) = (Everything(), Tiles()); // Before anything can change.
		if (!Main.player.Any(player => player.active) || ++time != 60)
			return;
		var here = (WideLands)SubworldSystem.Current;
		int visit = Directory.GetFiles(Folder, $"visit-{here.Number}-*.txt").Length + 1;
		if (visit > 1)
			Compare(File.ReadAllLines(Saved));
		LookAtPiers(here);
		string answer = $"{Folder}/visit-{here.Number}-{visit}.txt";
		File.WriteAllLines(answer + ".new", lines);
		File.Move(answer + ".new", answer);
	}

	private static byte[] Tiles()
	{
		var all = new byte[Main.maxTilesX * Main.maxTilesY * 2 * sizeof(ushort)];
		var numbers = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(all.AsSpan());
		for (int x = 0, i = 0; x < Main.maxTilesX; x++)
		{
			for (int y = 0; y < Main.maxTilesY; y++, i += 2)
				(numbers[i], numbers[i + 1]) = ((ushort)(Main.tile[x, y].HasTile ? Main.tile[x, y].TileType + 1 : 0), Main.tile[x, y].WallType);
		}
		return all;
	}

	private void Compare(string[] before)
	{
		ushort[] was = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(File.ReadAllBytes(Saved + ".tiles")).ToArray();
		for (int i = 0, told = 0; i < was.Length && told < 12 && was.Length == tiles.Length / 2; i += 2)
		{
			ushort tile = BitConverter.ToUInt16(tiles, i * 2), wall = BitConverter.ToUInt16(tiles, i * 2 + 2);
			if (tile == was[i] && wall == was[i + 1])
				continue;
			lines.Add($"info\tchanged at {i / 2 / Main.maxTilesY}, {i / 2 % Main.maxTilesY}\ttile {was[i] - 1} to {tile - 1}, wall {was[i + 1]} to {wall}");
			told++;
		}
		foreach (var kind in before.Concat(loaded).GroupBy(line => line.Split(' ')[0]))
		{
			var old = before.Where(line => line.StartsWith(kind.Key + " ")).ToHashSet();
			var now = loaded.Where(line => line.StartsWith(kind.Key + " ")).ToHashSet();
			string[] lost = old.Except(now).ToArray();
			lines.Add($"info\t{kind.Key}\t{old.Count} before, {now.Count} now{string.Concat(lost.Take(3).Select(line => "; lost: " + line[..Math.Min(150, line.Length)]))}");
			if (kind.Key == "chest")
				lines.AddRange(now.Except(old).Select(line => "info\tnow\t" + line));
			// The game itself changes a little while it loads: lava burns cobwebs, water breaks pots, grass grows. Never in a village.
			bool isLand = kind.Key == "column";
			if (isLand)
				Say("LW7", "columns of villages: not the same after coming back", lost.Select(line => int.Parse(line.Split(' ')[1])).Count(x => Atlas.All.Any(place => x >= place.Area.Left && x < place.Area.Right && !HasSameTiles(was, x, place.Area))));
			Say("LW7", $"{kind.Key}: not the same after coming back", lost.Length + Math.Abs(now.Count - old.Count), isLand ? Main.maxTilesX / 100 : 0);
		}
	}

	private bool HasSameTiles(ushort[] was, int x, Microsoft.Xna.Framework.Rectangle area)
	{
		var now = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(tiles);
		int from = (x * Main.maxTilesY + area.Top) * 2, count = area.Height * 2;
		return was.AsSpan(from, count).SequenceEqual(now.Slice(from, count));
	}

	private void LookAtPiers(WideLands here)
	{
		int boat = ModContent.TileType<BoatTile>();
		foreach (int side in new[] { -1, 1 })
		{
			if (Voyage.PierOn(side) is not { } pier)
			{
				Say("LW6", $"no pier on side {side}", 1);
				continue;
			}
			bool stands = WorldGen.SolidTile(pier.X, pier.Y) && !WorldGen.SolidTile(pier.X, pier.Y - 1) && !WorldGen.SolidTile(pier.X, pier.Y - 3);
			var boats = Enumerable.Range(pier.X - 40, 80).SelectMany(x => Enumerable.Range(pier.Y - 10, 20).Select(y => new Microsoft.Xna.Framework.Point(x, y))).Where(at => Main.tile[at.X, at.Y].HasTile && Main.tile[at.X, at.Y].TileType == boat).ToArray();
			Say("LW6", $"nobody can stand on the pier on side {side}", stands ? 0 : 1);
			Say("LW6", $"no boat that sails on from side {side}", boats.Length > 0 && Voyage.SideOf(boats[0]) == side ? 0 : 1);
			Say("LW6", $"sailing on from side {side} and back leads somewhere else", here.Beyond(side) != here && here.Beyond(side).Beyond(-side) == here ? 0 : 1);
		}
		WideLands one = here;
		int maps = 0;
		do
			(one, maps) = (one.Beyond(1), maps + 1);
		while (one != here && maps < 100);
		Say("LW5", "maps that are missing on the way around", FarLands.Maps - maps);
		lines.Add($"info\tmap {here.Number}\t{here.DisplayName}, {Main.maxTilesX} x {Main.maxTilesY}, {Atlas.All.Count()} places, seeds {string.Join(" ", LongMap.Segments.Select(part => part.Seed))}, memory {Environment.WorkingSet >> 20} MB");
		lines.Add($"seeds\t{string.Join(" ", LongMap.Segments.Select(part => part.Seed))}");
	}
}
