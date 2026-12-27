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
	public static void AddDiggers(Func<int, int, bool> mayDig) => rules = rules.Append(mayDig).ToArray();

	private static Func<int, int, bool>[] rules = Array.Empty<Func<int, int, bool>>();

	/// <summary>Null before the first world.</summary>
	public static Planner Planner { get; private set; }

	public override void PostSetupContent() => Planner.WarmUp();

	public override void ClearWorld() => Planner = null; // The next world may have another size.

	public override void Unload() => (Planner, rules) = (null, Array.Empty<Func<int, int, bool>>());

	public static bool IsSoft(int x, int y)
	{
		foreach (Func<int, int, bool> rule in rules)
		{
			if (rule(x, y))
				return true;
		}
		return false;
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

	private static Terrain ground;

	public override void PreUpdateNPCs() => Planner?.Update(Budget);

	internal static Planner GetPlanner() => Planner ??= new Planner(ground = new Terrain(Main.maxTilesX, Main.maxTilesY, Read));

	private static Cell Read(int x, int y)
	{
		Tile tile = Main.tile[x, y];
		if (!tile.HasUnactuatedTile)
			return Cell.Air;
		Cell cell = Main.tileRope[tile.TileType] ? Cell.Rope : Cell.Air;
		if (!Main.tileSolid[tile.TileType])
			return cell;
		if (Main.tileSolidTop[tile.TileType])
			return cell | Cell.Platform;
		return cell | Cell.Wall | (TileLoader.OpenDoorID(tile) >= 0 ? Cell.Door : IsSoft(x, y) ? Cell.Soft : Cell.Air);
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
