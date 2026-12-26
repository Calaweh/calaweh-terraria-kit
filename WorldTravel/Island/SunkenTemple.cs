using Terraria;
using Terraria.ID;

namespace WorldTravel.Island;

/// <summary>The hall at the bottom of the island: a high nave with a giant clam, an aisle on both sides, and two treasure rooms.</summary>
public sealed class SunkenTemple
{
	private const int Shell = 5, RoomWidth = 16, WallWidth = 4, AisleWidth = 30, NaveWidth = 60;
	private const int AisleHeight = 18, NaveHeight = 28, RoomHeight = 10, DoorHeight = 4, PoolDepth = 4;
	public const int Width = 2 * (Shell + RoomWidth + WallWidth + AisleWidth) + NaveWidth;

	private readonly int left, floor; // `floor` is the first solid row below the pool.
	private readonly int aisleLeft, naveLeft, aisleRight, roomRight;

	public SunkenTemple(int left, int floor)
	{
		this.left = left;
		this.floor = floor;
		aisleLeft = left + Shell + RoomWidth + WallWidth;
		naveLeft = aisleLeft + AisleWidth;
		aisleRight = naveLeft + NaveWidth;
		roomRight = aisleRight + AisleWidth + WallWidth;
	}

	public int Top => floor - NaveHeight - Shell;

	/// <summary>Where the way down from the caves enters the nave.</summary>
	public int ShaftX => naveLeft + 2;

	private int RoomFloor => floor - PoolDepth;

	/// <summary>The flooded door at the left end. Bubbles hold the water back, but players can walk through.</summary>
	public (int X, int Y) SeaDoor => (left - 1, RoomFloor - 2);

	public (int X, int Y)[] ChestPlaces => new[] { (left + Shell + 3, RoomFloor - 1), (roomRight + RoomWidth - 5, RoomFloor - 1) };

	public void Build()
	{
		int temple = Rocks.Temple.Type;
		for (int x = left; x < left + Width; x++)
		{
			int roof = x >= naveLeft - Shell && x < aisleRight + Shell ? Top : floor - AisleHeight - Shell;
			for (int y = roof; y < floor + Shell; y++)
			{
				IslandShape.SetSolid(x, y, temple);
				Tile tile = Main.tile[x, y];
				if (x > left && x < left + Width - 1 && y > roof && y < floor + Shell - 1)
					tile.WallType = Rocks.Temple.Wall.Type;
			}
		}

		Clear(aisleLeft, floor - AisleHeight, AisleWidth, AisleHeight);
		Clear(naveLeft, floor - NaveHeight, NaveWidth, NaveHeight);
		Clear(aisleRight, floor - AisleHeight, AisleWidth, AisleHeight);
		foreach (int room in new[] { left + Shell, roomRight })
			Clear(room, RoomFloor - RoomHeight, RoomWidth, RoomHeight);
		foreach (int door in new[] { aisleLeft - WallWidth, aisleRight + AisleWidth })
			Clear(door, RoomFloor - DoorHeight, WallWidth, DoorHeight);
		Clear(ShaftX - 2, Top, 5, Shell);

		int middle = naveLeft + NaveWidth / 2;
		for (int step = 0; step < PoolDepth; step++)
		{
			for (int x = middle - 9 - step * 2; x < middle + 9 + step * 2; x++)
				IslandShape.SetSolid(x, RoomFloor + step, temple);
		}
		for (int x = aisleLeft; x < aisleRight + AisleWidth; x++)
		{
			for (int y = RoomFloor; y < floor; y++)
			{
				Tile tile = Main.tile[x, y];
				if (tile.HasTile)
					continue;
				tile.LiquidType = LiquidID.Water;
				tile.LiquidAmount = byte.MaxValue;
			}
		}
		for (int x = left; x < left + Shell; x++)
		{
			for (int y = RoomFloor - DoorHeight; y < RoomFloor; y++)
				IslandShape.SetSolid(x, y, TileID.Bubble);
		}
	}

	public void Furnish()
	{
		int middle = naveLeft + NaveWidth / 2, bottom = floor - 1;
		Decorations.GiantClam.TryPlace(middle - 6, RoomFloor - 1, 0);
		Decorations.TempleGate.TryPlace(naveLeft + 5, bottom, 0);
		Decorations.TempleGate.TryPlace(aisleRight - 15, bottom, 1);
		int broken = WorldGen.genRand.Next(6);
		int[] columns = { aisleLeft + 2, aisleLeft + 13, aisleLeft + 24, aisleRight + 3, aisleRight + 14, aisleRight + 25 };
		for (int i = 0; i < columns.Length; i++)
			(i == broken ? Decorations.BrokenColumn : Decorations.Column).TryPlace(columns[i], bottom, i % 2);
		foreach (int x in new[] { middle - 12, middle + 9 })
			Decorations.LongLantern.TryPlace(x, floor - NaveHeight, 0);
		foreach (int x in new[] { aisleLeft + 7, aisleLeft + 19, aisleRight + 8, aisleRight + 20 })
			Decorations.Lantern.TryPlace(x, floor - AisleHeight, 0);
		foreach (int x in new[] { left + Shell + 7, roomRight + 6 })
			Decorations.Lantern.TryPlace(x, RoomFloor - RoomHeight, 0);
	}

	private static void Clear(int left, int top, int width, int height)
	{
		for (int x = left; x < left + width; x++)
		{
			for (int y = top; y < top + height; y++)
			{
				Tile tile = Main.tile[x, y];
				tile.HasTile = false;
				tile.LiquidAmount = 0;
			}
		}
	}
}
