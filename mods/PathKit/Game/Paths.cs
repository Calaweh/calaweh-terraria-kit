using System;
using System.Linq;
using PathKit.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PathKit.Game;

/// <summary>The one planner for the world that is loaded. Every computer finds the ways by itself, so nothing is sent.</summary>
public sealed class Paths : ModSystem
{
	/// <summary>For finding ways, in milliseconds per update. More walkers wait longer, but the game stays smooth.</summary>
	public static double Budget { get; set; } = 0.5;

	/// <summary>Which walls diggers may remove. Mods with diggers add their rules; one yes is enough. It is asked very often.</summary>
	/// <param name="kind">Whose rule it is: <see cref="Cell.Soft"/> for people, <see cref="Cell.Weak"/> for monsters. They do not use the walls of the others.</param>
	public static void AddDiggers(Func<int, int, bool> mayDig, Cell kind = Cell.Soft) => rules = rules.Append((mayDig, kind)).ToArray();

	private static (Func<int, int, bool> MayDig, Cell Kind)[] rules = Array.Empty<(Func<int, int, bool>, Cell)>();

	/// <summary>Null before the first world.</summary>
	public static Planner Planner { get; private set; }

	public override void PostSetupContent() => Planner.WarmUp();

	public override void ClearWorld() => Planner = null; // The next world may have another size.

	public override void Unload() => (Planner, rules) = (null, Array.Empty<(Func<int, int, bool>, Cell)>());

	private static Cell WhoMayDig(int x, int y)
	{
		Cell kinds = Cell.Air;
		foreach ((Func<int, int, bool> mayDig, Cell kind) in rules)
		{
			if ((kinds & kind) == 0 && mayDig(x, y))
				kinds |= kind;
		}
		return kinds;
	}

	/// <summary>What the planner knows about the ground, for mods that find ways by themselves.</summary>
	public static Terrain Ground
	{
		get
		{
			GetPlanner();
			return ground;
		}
	}

	/// <summary>A look at the map as it is now, for those who change it at once afterwards, such as builders. <see cref="Ground"/> would still remember it.</summary>
	public static Terrain Look() => new Terrain(Main.maxTilesX, Main.maxTilesY, Read);

	private static Terrain ground;

	public override void PreUpdateNPCs() => Planner?.Update(Budget);

	internal static Planner GetPlanner() => Planner ??= new Planner(ground = new Terrain(Main.maxTilesX, Main.maxTilesY, Read));

	/// <summary>An open door is two wide. Its frame is the column in which it stands when it is closed.</summary>
	private static bool IsFrame(Tile tile) => tile.TileFrameX % 72 is 0 or 54;

	private static Cell Read(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		if (!tile.HasUnactuatedTile)
			return Cell.Air;
		Cell cell = Main.tileRope[tile.TileType] ? Cell.Rope : Cell.Air;
		if (!Main.tileSolid[tile.TileType])
			return TileID.Sets.RoomNeeds.CountsAsDoor.Contains(tile.TileType) && TileLoader.CloseDoorID(tile) >= 0 && IsFrame(tile) ? cell | Cell.Door : cell;
		if (Main.tileSolidTop[tile.TileType])
			return cell | Cell.Platform;
		return cell | Cell.Wall | (TileLoader.OpenDoorID(tile) >= 0 ? Cell.Door : WhoMayDig(x, y));
	}
}

/// <summary>Gives every NPC a <see cref="Walker"/> as soon as it asks for one.</summary>
internal sealed class Walkers : GlobalNPC
{
	private Walker walker;

	public override bool InstancePerEntity => true;

	public Walker Get() => walker ??= new Walker();

	public override bool? CanFallThroughPlatforms(NPC npc) => walker is { IsGoingDown: true } ? true : null;

	public override void OnKill(NPC npc) => walker?.Stop();
}
