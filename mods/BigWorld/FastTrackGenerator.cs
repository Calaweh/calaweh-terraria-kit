using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace BigWorld;

/// <summary>
/// Exact, faster replacement for TrackGenerator.CalculateStateForLocation.
/// It performs the same tile checks, but reads each tile once and answers the
/// radius-30 minecart-track query with a lazy 64x64 block summary instead of
/// scanning 61x61 tiles on every call. Results are cached during a single
/// TrackGenerator.Place call (tiles do not change until PlacePath, which never
/// calls CalculateStateForLocation).
/// </summary>
public class FastTrackGenerator : ModSystem
{
	private const int BlockSize = 64;
	private const int CacheBits = 18;
	private const int CacheSize = 1 << CacheBits;
	private const int CacheMask = CacheSize - 1;

	private delegate int CalcState(int x, int y);
	private delegate int CalcStateHook(CalcState orig, int x, int y);
	private delegate bool PlaceOrig(TrackGenerator self, Point start, int min, int max);
	private delegate bool PlaceHook(PlaceOrig orig, TrackGenerator self, Point start, int min, int max);

	private static ushort[] invalidWalls;
	private static ushort[] invalidTiles;
	private static bool notTheBees;
	private static int shimmerHalf;

	private static readonly int[] cacheKeys = new int[CacheSize];
	private static readonly byte[] cacheVals = new byte[CacheSize];
	private static int cacheCount;
	private static List<int>[] blockCache;
	private static int blockCols;
	private static int blockRows;

	public override void Load()
	{
		const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		Type tracks = typeof(TrackGenerator);
		invalidWalls = tracks.GetField("InvalidWalls", any)?.GetValue(null) as ushort[];
		invalidTiles = tracks.GetField("InvalidTiles", any)?.GetValue(null) as ushort[];
		MethodInfo calculate = tracks.GetMethod("CalculateStateForLocation", any, new[] { typeof(int), typeof(int) });
		MethodInfo place = tracks.GetMethod("Place", any, new[] { typeof(Point), typeof(int), typeof(int) });
		if (invalidWalls == null || invalidTiles == null || calculate == null || place == null)
		{
			Mod.Logger.Warn("The game has changed: minecart tracks are made at the usual speed.");
			return;
		}
		MonoModHooks.Add(calculate, (CalcStateHook)HookCalc);
		MonoModHooks.Add(place, (PlaceHook)HookPlace);
	}

	public override void Unload() => blockCache = null;

	private static void ResetCaches()
	{
		Array.Clear(cacheKeys, 0, cacheKeys.Length);
		cacheCount = 0;
		int cols = (Main.maxTilesX + BlockSize - 1) / BlockSize;
		int rows = (Main.maxTilesY + BlockSize - 1) / BlockSize;
		if (blockCache == null || blockCols != cols || blockRows != rows)
		{
			blockCols = cols;
			blockRows = rows;
			blockCache = new List<int>[cols * rows];
		}
		else
		{
			Array.Clear(blockCache, 0, blockCache.Length);
		}
		notTheBees = WorldGen.notTheBees;
		shimmerHalf = WorldGen.shimmerSafetyDistance / 2;
	}

	private static bool HookPlace(PlaceOrig orig, TrackGenerator self, Point start, int min, int max)
	{
		ResetCaches();
		return orig(self, start, min, max);
	}

	private static int HookCalc(CalcState orig, int x, int y)
	{
		int key = x * Main.maxTilesY + y + 1;
		uint slot = (uint)(key * 2654435761u) >> (32 - CacheBits);
		for (int probe = 0; probe < CacheSize; probe++)
		{
			int k = cacheKeys[slot];
			if (k == 0)
				break;
			if (k == key)
				return cacheVals[slot];
			slot = (slot + 1) & CacheMask;
		}
		int result = ComputeState(x, y);
		if (cacheCount < CacheSize * 3 / 4)
		{
			slot = (uint)(key * 2654435761u) >> (32 - CacheBits);
			while (cacheKeys[slot] != 0)
				slot = (slot + 1) & CacheMask;
			cacheKeys[slot] = key;
			cacheVals[slot] = (byte)result;
			cacheCount++;
		}
		return result;
	}

	private static int ComputeState(int x, int y)
	{
		for (int i = 0; i < 6; i++)
			if (IsLocationInvalid(x, y - i))
				return 2;
		for (int i = 0; i < 6; i++)
		{
			Tile tile = Main.tile[x, y + i];
			if (tile.HasTile && tile.TileType == TileID.MinecartTrack)
				return 2;
		}
		for (int i = 0; i < 6; i++)
			if (IsSolid(x, y - i))
				return 1;
		if (IsTrackNearby(x, y))
			return 2;
		return 0;
	}

	private static bool IsLocationInvalid(int x, int y)
	{
		if (y > Main.UnderworldLayer || x < 5 || y < (int)Main.worldSurface || x > Main.maxTilesX - 5)
			return true;

		double shX = GenVars.shimmerPosition.X;
		double shY = GenVars.shimmerPosition.Y;
		if (shimmerHalf > 0 && Math.Abs(x - shX) < shimmerHalf && Math.Abs(y - shY) < shimmerHalf)
			return true;

		double oceanLevel = (Main.worldSurface + Main.rockLayer) / 2.0 + 40.0;
		if (y <= oceanLevel)
		{
			int beach = WorldGen.beachDistance;
			if (x < beach || x > Main.maxTilesX - beach)
				return true;
		}

		Tile tile = Main.tile[x, y];
		int wall = tile.WallType;
		if (notTheBees && wall == 108)
		{
			// allowed in Not the Bees
		}
		else
		{
			for (int i = 0; i < invalidWalls.Length; i++)
				if (wall == invalidWalls[i])
					return true;
		}

		int type = tile.TileType;
		for (int i = 0; i < invalidTiles.Length; i++)
			if (type == invalidTiles[i])
				return true;

		for (int j = -1; j <= 1; j++)
		{
			Tile neighbor = Main.tile[x + j, y];
			if (!neighbor.HasTile)
				continue;
			int nt = neighbor.TileType;
			if (nt == TileID.MinecartTrack || !TileID.Sets.GeneralPlacementTiles[nt])
			{
				if (!(notTheBees && nt == 225))
					return true;
			}
		}
		return false;
	}

	private static bool IsSolid(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		if (!tile.HasTile)
			return false;
		int type = tile.TileType;
		if (!Main.tileSolid[type] || Main.tileSolidTop[type])
			return false;
		if (tile.IsHalfBlock || tile.Slope != 0 || tile.IsActuated)
			return false;
		return true;
	}

	private static bool IsTrackNearby(int x, int y)
	{
		int minX = x - 30, maxX = x + 30, minY = y - 30, maxY = y + 30;
		if (minX < 0) minX = 0;
		if (maxX >= Main.maxTilesX) maxX = Main.maxTilesX - 1;
		if (minY < 0) minY = 0;
		if (maxY >= Main.maxTilesY) maxY = Main.maxTilesY - 1;
		if (minX > maxX || minY > maxY)
			return false;

		int bx0 = minX >> 6, bx1 = maxX >> 6;
		int by0 = minY >> 6, by1 = maxY >> 6;
		for (int bx = bx0; bx <= bx1; bx++)
		{
			for (int by = by0; by <= by1; by++)
			{
				List<int> list = GetBlock(bx, by);
				for (int i = 0; i < list.Count; i++)
				{
					int packed = list[i];
					int px = packed >> 16;
					int py = packed & 0xFFFF;
					if (px >= minX && px <= maxX && py >= minY && py <= maxY)
						return true;
				}
			}
		}
		return false;
	}

	private static List<int> GetBlock(int bx, int by)
	{
		int index = by * blockCols + bx;
		List<int> list = blockCache[index];
		if (list != null)
			return list;
		list = new List<int>();
		blockCache[index] = list;
		int x0 = bx << 6, y0 = by << 6;
		int x1 = Math.Min(x0 + BlockSize, Main.maxTilesX);
		int y1 = Math.Min(y0 + BlockSize, Main.maxTilesY);
		for (int ix = x0; ix < x1; ix++)
		{
			for (int iy = y0; iy < y1; iy++)
			{
				Tile tile = Main.tile[ix, iy];
				if (tile.HasTile && tile.TileType == TileID.MinecartTrack)
					list.Add((ix << 16) | iy);
			}
		}
		return list;
	}
}
