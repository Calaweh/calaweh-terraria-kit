using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WorldTravel.Island;

/// <summary>Carves rooms and tunnels in the rock and keeps track of which ones are under water.</summary>
public sealed class IslandShape
{
	private const int RoofThickness = 8, TerraceWidth = 6;

	private readonly bool[,] wet = new bool[Main.maxTilesX, Main.maxTilesY];
	private readonly int[] ground;
	private readonly int seed = WorldGen.genRand.Next();

	public IslandShape(int[] ground) => this.ground = ground;

	/// <summary>Smooth random value from -0.5 to 0.5. <paramref name="size"/> is the width of its hills in tiles.</summary>
	public double Noise(double x, double y, double size)
	{
		x /= size;
		y /= size;
		int left = (int)Math.Floor(x), top = (int)Math.Floor(y);
		double u = Smooth(x - left), v = Smooth(y - top);
		double upper = MathHelper.Lerp(Corner(left, top, size), Corner(left + 1, top, size), (float)u);
		double lower = MathHelper.Lerp(Corner(left, top + 1, size), Corner(left + 1, top + 1, size), (float)u);
		return upper + (lower - upper) * v - 0.5;
	}

	private float Corner(int x, int y, double size)
	{
		uint hash = (uint)(x * 374761393 + y * 668265263 + seed + (int)(size * 7919));
		hash = (hash ^ (hash >> 13)) * 1274126177u;
		return ((hash ^ (hash >> 16)) & 0xFFFF) / 65535f;
	}

	public static double Smooth(double t)
	{
		t = Math.Clamp(t, 0, 1);
		return t * t * (3 - 2 * t);
	}

	/// <summary>Digs an uneven oval. Rooms leave a roof below the surface; only <paramref name="open"/> ones may break through.</summary>
	public void Dig(double centerX, double centerY, double radiusX, double radiusY, bool water, bool open = false, double roughness = 1)
	{
		for (int x = (int)(centerX - radiusX * 1.5); x <= centerX + radiusX * 1.5; x++)
		{
			for (int y = (int)(centerY - radiusY * 1.5); y <= centerY + radiusY * 1.5; y++)
			{
				if (!WorldGen.InWorld(x, y, 30) || !open && y < ground[x] + RoofThickness || y < ground[x] && water)
					continue;
				if (!IsInOval(x, y, centerX, centerY, radiusX, radiusY, roughness))
					continue;
				Tile tile = Main.tile[x, y];
				tile.HasTile = false;
				wet[x, y] = water;
			}
		}
	}

	public void Tunnel(double fromX, double fromY, double toX, double toY, double radius, bool water, bool open = false)
	{
		int steps = (int)Math.Max(Math.Abs(toX - fromX), Math.Abs(toY - fromY)) + 1;
		for (int i = 0; i <= steps; i++)
		{
			double t = i / (double)steps, bend = Math.Sin(t * Math.PI * 2) * radius * 0.5;
			Dig(fromX + (toX - fromX) * t, fromY + (toY - fromY) * t + bend, radius, radius, water, open, 1.1);
		}
	}

	/// <summary>Puts rock back, as a ledge or a pillar.</summary>
	public void Fill(double centerX, double centerY, double radiusX, double radiusY, int type)
	{
		for (int x = (int)(centerX - radiusX * 1.5); x <= centerX + radiusX * 1.5; x++)
		{
			for (int y = (int)(centerY - radiusY * 1.5); y <= centerY + radiusY * 1.5; y++)
			{
				if (!Main.tile[x, y].HasTile && IsInOval(x, y, centerX, centerY, radiusX, radiusY, 0.8))
					SetSolid(x, y, type);
			}
		}
	}

	private bool IsInOval(int x, int y, double centerX, double centerY, double radiusX, double radiusY, double roughness)
	{
		if (y > centerY)
			x = x / TerraceWidth * TerraceWidth + TerraceWidth / 2; // Floors are terraces: flat pieces have room for corals and mushrooms.
		double a = (x - centerX) / radiusX, b = (y - centerY) / radiusY;
		return a * a + b * b < 1 + (Noise(x, y, 13) * 1.1 + Noise(x, y, 5) * 0.6) * roughness;
	}

	public static void SetSolid(int x, int y, int type)
	{
		Tile tile = Main.tile[x, y];
		tile.HasTile = true;
		tile.TileType = (ushort)type;
		tile.LiquidAmount = 0;
	}

	/// <summary>Removes single bumps and pits, so floors have room for plants, and closes gaps between dry and flooded caves.</summary>
	public void Finish(Func<int, int, int> rockAt)
	{
		for (int round = 0; round < 3; round++)
		{
			for (int x = 40; x < Main.maxTilesX - 40; x++)
			{
				for (int y = ground[x] + 3; y < Main.maxTilesY - 40; y++)
				{
					bool left = Main.tile[x - 1, y].HasTile, right = Main.tile[x + 1, y].HasTile, up = Main.tile[x, y - 1].HasTile, down = Main.tile[x, y + 1].HasTile;
					if (Main.tile[x, y].HasTile ? !left && !right : left && right && (up || down))
					{
						if (Main.tile[x, y].HasTile)
						{
							Tile tile = Main.tile[x, y];
							tile.HasTile = false;
							wet[x, y] = wet[x - 1, y] || wet[x + 1, y];
						}
						else
							SetSolid(x, y, rockAt(x, y));
					}
				}
			}
		}

		for (int x = 40; x < Main.maxTilesX - 40; x++)
		{
			for (int y = ground[x]; y < Main.maxTilesY - 40; y++)
			{
				if (IsDry(x, y) && (IsWet(x - 1, y) || IsWet(x + 1, y) || IsWet(x, y - 1) || IsWet(x, y + 1)))
					SetSolid(x, y, rockAt(x, y));
			}
		}

		for (int x = 40; x < Main.maxTilesX - 40; x++)
		{
			for (int y = ground[x]; y < Main.maxTilesY - 40; y++)
			{
				Tile tile = Main.tile[x, y];
				if (IsWet(x, y))
				{
					tile.LiquidType = LiquidID.Water;
					tile.LiquidAmount = byte.MaxValue;
				}
				else if (tile.HasTile && tile.TileType == TileID.Sand && !Main.tile[x, y + 1].HasTile)
					tile.TileType = (ushort)rockAt(x, y); // Sand would fall into the cave.
			}
		}
	}

	/// <summary>All places a player can get to without digging, by walking, climbing or swimming. A place is the left foot; a player is two tiles wide and three high.</summary>
	public static bool[,] ReachableFrom(int startX, int startY)
	{
		var reached = new bool[Main.maxTilesX, Main.maxTilesY];
		var open = new Queue<Point>();
		Visit(startX, startY);
		while (open.TryDequeue(out Point place))
		{
			Visit(place.X - 1, place.Y);
			Visit(place.X + 1, place.Y);
			Visit(place.X, place.Y - 1);
			Visit(place.X, place.Y + 1);
		}
		return reached;

		void Visit(int x, int y)
		{
			if (!WorldGen.InWorld(x, y, 30) || reached[x, y])
				return;
			for (int i = x; i < x + 2; i++)
			{
				for (int j = y - 2; j <= y; j++)
				{
					if (Main.tile[i, j].HasTile && Main.tileSolid[Main.tile[i, j].TileType] && Main.tile[i, j].TileType != TileID.Bubble)
						return;
				}
			}
			reached[x, y] = true;
			open.Enqueue(new Point(x, y));
		}
	}

	private bool IsWet(int x, int y) => wet[x, y] && !Main.tile[x, y].HasTile;

	private bool IsDry(int x, int y) => !wet[x, y] && !Main.tile[x, y].HasTile;
}
