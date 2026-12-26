using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WorldTravel.Machines;

namespace WorldTravel.Island;

/// <summary>
/// The hall at the bottom of the island: a high nave with a giant clam, an aisle on the left, a machine hall on the right,
/// and two treasure rooms. An elevator, driven by the gears in the machine hall, goes up to a vault above the nave.
/// </summary>
public sealed class SunkenTemple
{
	private const int Shell = 5, RoomWidth = 16, WallWidth = 4, AisleWidth = 30, NaveWidth = 60;
	private const int AisleHeight = 18, NaveHeight = 28, RoomHeight = 10, DoorHeight = 4, PoolDepth = 4;
	private const int VaultWidth = 26, VaultHeight = 14;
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

	/// <summary>The elevator goes along the right wall of the nave. The vault is on the roof of the nave.</summary>
	private int LiftLeft => aisleRight - Elevator.Width;
	private int VaultLeft => LiftLeft - VaultWidth;

	public (int X, int Y)[] ChestPlaces => new[] { (left + Shell + 3, RoomFloor - 1), (roomRight + RoomWidth - 5, RoomFloor - 1), (VaultLeft + 3, Top - 1) };

	public void Build()
	{
		int temple = Rocks.Temple.Type;
		int naveOutside = naveLeft - Shell, naveWidth = NaveWidth + 2 * Shell, vaultOutside = VaultLeft - Shell;
		AddMasonry(left, floor - AisleHeight - Shell, Width, AisleHeight + 2 * Shell);
		AddMasonry(naveOutside, Top, naveWidth, NaveHeight + 2 * Shell);
		AddMasonry(vaultOutside, Top - VaultHeight - Shell, aisleRight + Shell - vaultOutside, VaultHeight + 2 * Shell);

		Clear(aisleLeft, floor - AisleHeight, AisleWidth, AisleHeight);
		Clear(naveLeft, floor - NaveHeight, NaveWidth, NaveHeight);
		Clear(aisleRight, floor - AisleHeight, AisleWidth, AisleHeight);
		foreach (int room in new[] { left + Shell, roomRight })
			Clear(room, RoomFloor - RoomHeight, RoomWidth, RoomHeight);
		foreach (int door in new[] { aisleLeft - WallWidth, aisleRight + AisleWidth })
			Clear(door, RoomFloor - DoorHeight, WallWidth, DoorHeight);
		Clear(ShaftX - 2, Top, 5, Shell);
		Clear(VaultLeft, Top - VaultHeight, VaultWidth + Elevator.Width, VaultHeight);
		Clear(LiftLeft, Top, Elevator.Width, Shell);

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
				if (x >= aisleRight)
					IslandShape.SetSolid(x, y, temple); // The machine hall is dry.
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
		int broken = WorldGen.genRand.Next(3);
		int[] columns = { aisleLeft + 2, aisleLeft + 13, aisleLeft + 24 };
		for (int i = 0; i < columns.Length; i++)
			(i == broken ? Decorations.BrokenColumn : Decorations.Column).TryPlace(columns[i], bottom, i % 2);
		foreach (int x in new[] { middle - 12, middle + 9 })
			Decorations.LongLantern.TryPlace(x, floor - NaveHeight, 0);
		foreach (int x in new[] { aisleLeft + 7, aisleLeft + 19, aisleRight + 23 })
			Decorations.Lantern.TryPlace(x, floor - AisleHeight, 0);
		foreach (int x in new[] { left + Shell + 7, roomRight + 6 })
			Decorations.Lantern.TryPlace(x, RoomFloor - RoomHeight, 0);

		Decorations.TempleGate.TryPlace(VaultLeft + 8, Top - 1, 0);
		Decorations.Crystals.TryPlace(VaultLeft + 20, Top - 1, 1);
		foreach (int x in new[] { VaultLeft + 3, VaultLeft + 20 })
			Decorations.Lantern.TryPlace(x, Top - VaultHeight, 0);
		AddMachine();
	}

	/// <summary>A row of gears from the source to the winch. The three axles need a medium, a large and a small gear.</summary>
	private void AddMachine()
	{
		Point winch = new(aisleRight + 3, RoomFloor - 7);
		Gears.Source.Place(new Point(winch.X + 14, winch.Y + 1), 3);
		Gears.Axle.Place(new Point(winch.X + 10, winch.Y + 4), 1);
		Gears.Axle.Place(new Point(winch.X + 7, winch.Y), 2);
		Gears.Axle.Place(new Point(winch.X + 3, winch.Y), 0);
		Gears.Winch.Place(winch, 2);
		Elevators.Add(new ElevatorShaft(LiftLeft, RoomFloor, Top, Top - VaultHeight, winch));
	}

	private static void AddMasonry(int left, int top, int width, int height)
	{
		for (int x = left; x < left + width; x++)
		{
			for (int y = top; y < top + height; y++)
			{
				IslandShape.SetSolid(x, y, Rocks.Temple.Type);
				Tile tile = Main.tile[x, y];
				if (x > left && x < left + width - 1 && y > top && y < top + height - 1)
					tile.WallType = Rocks.Temple.Wall.Type;
			}
		}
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
