using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace WorldTravel.Boats;

/// <summary>Builds a wooden pier with a boat at the sea. New worlds get one on each side.</summary>
public class Harbor : ModSystem
{
	private const int EdgeDistance = 60, LongestSearch = 900, DryColumns = 6;
	private const int PierOnLand = 4, PierOverWater = 9, Headroom = 7;

	public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
	{
		if (SubworldSystem.Current != null)
			return;

		tasks.Add(new PassLegacy("WorldTravel: Boats", (progress, _) =>
		{
			progress.Message = Mod.GetLocalization("Harbor.Building").Value;
			foreach (int side in new[] { -1, 1 })
				Mod.Logger.Info($"Boat on the {(side < 0 ? "left" : "right")} side: {(TryBuild(side, out Point pier) ? $"built at {pier}" : "no place found")}");
		}));
	}

	/// <summary><paramref name="side"/> is -1 for the left sea and 1 for the right one. <paramref name="pier"/> is a floor tile to stand on.</summary>
	public static bool TryBuild(int side, out Point pier)
	{
		pier = default;
		int edge = side < 0 ? EdgeDistance : Main.maxTilesX - 1 - EdgeDistance;
		if (!TryFindSurface(edge, out int water, out bool wet) || !wet || !TryFindShore(edge, -side, out int shore))
			return false;

		int deck = water - 1;
		int first = shore - side * PierOnLand, last = shore + side * PierOverWater;
		int boatNear = last + side * 2, boatFar = boatNear + side * (BoatTile.Width - 1);
		int left = System.Math.Min(boatNear, boatFar), support = water + 2;

		Clear(System.Math.Min(first, boatFar), System.Math.Max(first, boatFar), deck - Headroom, deck - 1, water);
		Clear(left, left + BoatTile.Width - 1, deck, support - 1, water);
		for (int x = first; x != last + side; x += side)
			SetPlank(x, deck);
		for (int x = left; x < left + BoatTile.Width; x++)
			SetPlank(x, support);
		for (int x = shore + side * 2; System.Math.Abs(x - shore) <= PierOverWater; x += side * 4)
			AddPost(x, deck + 1);
		AddPost(left, support + 1);
		AddPost(left + BoatTile.Width - 1, support + 1);

		int type = ModContent.TileType<BoatTile>();
		WorldGen.PlaceObject(left + BoatTile.Origin.X, support - 1, type, mute: true);
		WorldGen.RangeFrame(System.Math.Min(first, boatFar) - 2, deck - Headroom - 1, System.Math.Max(first, boatFar) + 2, support + 2);
		pier = new Point(shore + side * (PierOverWater - 3), deck);
		return Main.tile[left, support - 1].TileType == type && Main.tile[left, support - 1].HasTile;
	}

	/// <summary>The highest ground or water in a column. Trees and plants do not count.</summary>
	private static bool TryFindSurface(int x, out int y, out bool wet)
	{
		wet = false;
		for (y = 40; y < Main.maxTilesY - 200; y++)
		{
			Tile tile = Main.tile[x, y];
			if (tile.HasTile && Main.tileSolid[tile.TileType])
				return true;
			if (tile.LiquidAmount > 0)
				return wet = tile.LiquidType == LiquidID.Water;
		}
		return false;
	}

	private static bool TryFindShore(int edge, int inland, out int shore)
	{
		int dry = 0;
		for (int i = 0; i < LongestSearch; i++)
		{
			int x = edge + inland * i;
			if (!WorldGen.InWorld(x, 50, 50))
				break;

			dry = TryFindSurface(x, out _, out bool wet) && !wet ? dry + 1 : 0;
			if (dry == DryColumns)
			{
				shore = x - inland * (DryColumns - 1);
				return true;
			}
		}
		shore = 0;
		return false;
	}

	private static void Clear(int left, int right, int top, int bottom, int water)
	{
		for (int x = left; x <= right; x++)
		{
			for (int y = top; y <= bottom; y++)
			{
				if (Main.tile[x, y].HasTile)
					WorldGen.KillTile(x, y, noItem: true);
				Tile tile = Main.tile[x, y];
				if (y >= water && !tile.HasTile)
				{
					tile.LiquidType = LiquidID.Water;
					tile.LiquidAmount = byte.MaxValue;
				}
			}
		}
	}

	private static void SetPlank(int x, int y)
	{
		if (Main.tile[x, y].HasTile)
			WorldGen.KillTile(x, y, noItem: true);
		Tile tile = Main.tile[x, y];
		tile.HasTile = true;
		tile.TileType = TileID.PalmWood;
		tile.Slope = SlopeType.Solid;
		tile.IsHalfBlock = false;
		tile.LiquidAmount = 0;
	}

	private static void AddPost(int x, int y)
	{
		for (; y < Main.maxTilesY - 50 && !(Main.tile[x, y].HasTile && Main.tileSolid[Main.tile[x, y].TileType]); y++)
		{
			Tile tile = Main.tile[x, y];
			tile.HasTile = true;
			tile.TileType = TileID.WoodenBeam;
		}
	}
}
