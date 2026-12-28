using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace WorldKit.Segments;

/// <summary>
/// Makes a long map out of several worlds. The game makes each of them completely at the left end of the map, because its steps look at the whole world and count from 0;
/// then it is moved to its own place. Every world ends in an ocean on both sides, so the seams are seas.
/// </summary>
public static class SegmentBuilder
{
	private const int Blend = 120; // Columns on each side of a seam in which the sea floors come together.
	private const int Edge = 45; // The game leaves strange things in the last columns, which nobody can normally reach.

	/// <summary>Call it while a world is generated that is wide and high enough. It replaces everything.</summary>
	/// <param name="width">Of each part. The game knows 4200, 6400 and 8400.</param>
	public static void Build(IReadOnlyList<int> seeds, int width, GenerationProgress progress)
	{
		int whole = Main.maxTilesX;
		if (width * seeds.Count > whole)
			throw new ArgumentException($"{seeds.Count} parts of {width} do not fit into {whole}");
		var made = new List<Segment>();
		var chests = new List<Chest>();
		var signs = new List<Sign>();
		var entities = new List<TileEntity>();
		// The first part comes last, because it stays where it is made. So the dungeon, the spawn and the guide of the world are its own.
		for (int i = seeds.Count - 1; i >= 0; i--)
		{
			int left = i * width;
			Segment one = MakeOne(seeds[i], width, progress) with { Left = left };
			if (i > 0)
				Ruins.Make(0, width, seeds[i]);
			made.Add(one with { Dungeon = one.Dungeon + left, Spawn = one.Spawn + left });
			// What stands in the tiles comes along.
			chests.AddRange(Main.chest.Where(chest => chest != null).Select(chest => Moved(chest, left)));
			signs.AddRange(Main.sign.Where(sign => sign != null).Select(sign => new Sign { x = sign.x + left, y = sign.y, text = sign.text }));
			foreach (TileEntity entity in TileEntity.ByID.Values)
			{
				entity.Position = new Point16(entity.Position.X + left, entity.Position.Y);
				entities.Add(entity);
			}
			Array.Clear(Main.chest);
			Array.Clear(Main.sign);
			TileEntity.Clear();
			if (i == 0)
				break;
			foreach (NPC npc in Main.npc)
				npc.active = false; // Only one guide.
			Move(width, left);
		}
		Main.maxTilesX = whole;
		WorldGen.setWorldSize();
		if (chests.Count > Main.maxChests)
			ModContent.GetInstance<WorldKit>().Logger.Warn($"{chests.Count - Main.maxChests} chests do not fit into this world");
		for (int i = 0; i < Math.Min(chests.Count, Main.maxChests); i++)
			Main.chest[i] = chests[i];
		for (int i = 0; i < Math.Min(signs.Count, Main.sign.Length); i++)
			Main.sign[i] = signs[i];
		foreach (TileEntity entity in entities)
		{
			entity.ID = TileEntity.AssignNewID();
			TileEntity.ByID[entity.ID] = TileEntity.ByPosition[entity.Position] = entity;
		}
		// The game knows only one height for the whole map.
		(Main.worldSurface, Main.rockLayer) = (made.Max(one => one.Surface), made.Max(one => one.Rock));
		LongMap.Set(made);
		for (int i = 1; i < seeds.Count; i++)
			JoinSeas(i * width, seeds[i - 1] ^ seeds[i] * 31);
	}

	private static Segment MakeOne(int seed, int width, GenerationProgress progress)
	{
		Main.maxTilesX = width;
		WorldGen.setWorldSize();
		GenerationProgress outer = WorldGenerator.CurrentGenerationProgress; // The game forgets it at the end, but whoever called this still needs it.
		WorldGen.GenerateWorld(seed, progress);
		(WorldGenerator.CurrentGenerationProgress, WorldGen.generatingWorld) = (outer, true);
		return new Segment(seed, 0, width, (int)Main.worldSurface, (int)Main.rockLayer, Main.dungeonX, Main.spawnTileX);
	}

	private static Chest Moved(Chest chest, int left)
	{
		chest.x += left;
		return chest;
	}

	/// <summary>From the left end to its own place, and leaves nothing behind.</summary>
	private static void Move(int width, int left) => Parallel.For(0, width, x =>
	{
		for (int y = 0; y < Main.maxTilesY; y++)
		{
			Main.tile[x + left, y].CopyFrom(Main.tile[x, y]);
			Main.tile[x, y].ClearEverything();
		}
	});

	/// <summary>
	/// Both sides have a sea already, but its surface and its depth differ, and the outermost columns are not meant to be seen.
	/// The lower surface counts for both. The beach of the other side goes down as much, less and less with the distance.
	/// </summary>
	private static void JoinSeas(int seam, int seed)
	{
		int left = WaterAt(seam - Blend), right = WaterAt(seam + Blend), water = Math.Max(left, right);
		int[] before = new int[2 * LongMap.SeaReach], after = new int[before.Length];
		for (int i = 0; i < before.Length; i++)
		{
			int distance = Math.Abs(i - LongMap.SeaReach);
			before[i] = FloorAt(seam - LongMap.SeaReach + i, i < LongMap.SeaReach ? left : right);
			after[i] = before[i] + (int)MathF.Round((water - (i < LongMap.SeaReach ? left : right)) * Smooth(1 - (float)distance / LongMap.SeaReach));
		}
		int from = after[LongMap.SeaReach - Edge], to = after[LongMap.SeaReach + Edge];
		for (int i = LongMap.SeaReach - Edge; i < LongMap.SeaReach + Edge; i++)
			after[i] = (int)MathF.Round(from + (to - from) * Smooth((i - LongMap.SeaReach + Edge) / (2f * Edge)) + 2 * MathF.Sin(i * 0.31f) + MathF.Sin(i * 0.83f));
		for (int i = 0; i < before.Length; i++)
		{
			FillColumn(seam - LongMap.SeaReach + i, Math.Min(left, right), int.MaxValue, before[i]); // Dry.
			for (int y = 0; y < before[i] && Math.Abs(i - LongMap.SeaReach) <= Edge; y++)
				Main.tile[seam - LongMap.SeaReach + i, y].ClearEverything();
			if (after[i] != before[i])
				ShapeColumn(seam - LongMap.SeaReach + i, before[i], after[i]);
		}
		SeamMixer.Mix(seam, x => after[x - seam + LongMap.SeaReach] + SandAt(x) + FirmAt(x), seed);
		foreach (int side in new[] { -1, 1 }) // From the middle to the beach. Low land behind it stays dry.
		{
			for (int i = LongMap.SeaReach; i >= 0 && i < before.Length && after[i] > water; i += side)
				FillColumn(seam - LongMap.SeaReach + i, Math.Min(left, right), water, after[i]);
		}
		for (int i = 0; i < Main.maxChests; i++)
		{
			if (Main.chest[i] is Chest chest && Math.Abs(chest.x - seam) < LongMap.SeaReach && !(Main.tile[chest.x, chest.y].HasTile && TileID.Sets.IsAContainer[Main.tile[chest.x, chest.y].TileType]))
				Main.chest[i] = null; // It stood on the ground that is gone.
		}
	}

	private static float Smooth(float part) => part * part * (3 - 2 * part);

	// How thick the sand is, and the hard sand under it. Not the same everywhere, so that no straight line is left.
	private static int SandAt(int x) => 14 + (int)(3 * MathF.Sin(x * 0.07f) + 2 * MathF.Sin(x * 0.23f));
	private static int FirmAt(int x) => 12 + (int)(4 * MathF.Sin(x * 0.05f + 2) + 3 * MathF.Sin(x * 0.19f));

	private static void ShapeColumn(int x, int before, int after)
	{
		int sand = SandAt(x), firm = sand + FirmAt(x); // Below the floor.
		for (int y = Math.Min(before, after) - 60; y < after; y++)
			Main.tile[x, y].ClearEverything();
		for (int y = after; y < after + firm; y++)
		{
			Tile tile = Main.tile[x, y];
			bool isSolid = tile.HasTile && Main.tileSolid[tile.TileType];
			if (isSolid && y >= after + sand)
				continue;
			tile.ClearEverything();
			(tile.HasTile, tile.TileType) = (true, y < after + sand ? TileID.Sand : TileID.HardenedSand);
		}
	}

	private static void FillColumn(int x, int top, int water, int floor)
	{
		for (int y = top - 2; y < floor; y++)
		{
			Tile tile = Main.tile[x, y];
			if (y < water)
				tile.LiquidAmount = 0;
			else if (!tile.HasTile || !Main.tileSolid[tile.TileType])
				(tile.LiquidType, tile.LiquidAmount) = (LiquidID.Water, byte.MaxValue);
		}
	}

	/// <summary>The first solid tile.</summary>
	private static int FloorAt(int x, int water)
	{
		int y = water - 60; // Above the beach.
		while (y < Main.maxTilesY - 300 && !(WorldGen.SolidTile(x, y) && Main.tileBlockLight[Main.tile[x, y].TileType]))
			y++;
		return y;
	}

	private static int WaterAt(int x)
	{
		for (int y = 50; y < Main.worldSurface + 100; y++)
		{
			if (Main.tile[x, y].LiquidAmount > 0 && Main.tile[x, y].LiquidType == LiquidID.Water)
				return y;
		}
		return (int)Main.worldSurface;
	}
}
