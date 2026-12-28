using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;

namespace PlaceKit.People;

/// <summary>
/// Stands behind an opening for arrows and shoots at whatever comes near the place from outside, also in peace.
/// Only where the place has spots of the kind <see cref="Spot"/>, and only somebody whose job it is to fight, with a bow. They do not leave their post.
/// </summary>
public class Watch : Shoot
{
	public const string Spot = "loophole";

	private const int Far = 44; // Tiles.

	protected override float Around => Far;

	public override float Wish(Resident who)
	{
		if (who.Persona.IsHired || who.Persona.IsAway || who.Persona.Order != null || !who.Persona.Job.Fights || who.Weapon is not Item weapon || !Uses(weapon) || !who.Home.SpotsOf(Spot).Any())
			return 0;
		if (who.Home.State.IsDangerous)
			return IsInside(who) ? 0 : 115; // Whoever is already in is fought from near.
		bool isDay = Hour > who.Persona.Job.Begins && Hour < who.Persona.Job.Ends;
		return isDay ? 30 : IsNightGuard(who) ? 56 : 0;
	}

	/// <summary>Every third one.</summary>
	private static bool IsNightGuard(Resident who) => who.Home.Get<Population>().All.Where(other => other.Job.Fights).TakeWhile(other => other != who.Persona).Count() % 3 == 0;

	private static bool IsInside(Resident who)
	{
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (who.Home.Area.Contains(npc.Center.ToTileCoordinates()) && IsEnemy(who, npc) && Collision.CanHitLine(who.NPC.position, who.NPC.width, 20, npc.position, npc.width, npc.height))
				return true;
		}
		return false;
	}

	public override Point? Goal(Resident who) => OwnSpot(who, Spot);
	public override int Seconds => 0;
	public override bool Hurries => false;

	protected override bool CanSee(Resident who, Entity enemy) =>
		enemy.Distance(who.NPC.Center) < Far * 16 && (Loophole.IsOpen(who.NPC.Center, enemy.Center) || Loophole.IsOpen(who.NPC.Center, enemy.Top));

	protected override bool Takes(Resident who, Entity enemy) => CanSee(who, enemy);
}

/// <summary>
/// The game lets an arrow through a wall of one block when stairs of platforms lean on it from inside. Its own rule for sight only sees the block.
/// </summary>
public static class Loophole
{
	/// <summary>Whether an arrow can fly on this line. In pixels.</summary>
	public static bool IsOpen(Vector2 from, Vector2 to)
	{
		const float length = 6;
		int count = (int)(Vector2.Distance(from, to) / length), direction = Math.Sign(to.X - from.X);
		Vector2 step = (to - from) / Math.Max(1, count);
		Point last = from.ToTileCoordinates();
		for (int i = 0; i <= count; i++)
		{
			Point tile = (from + step * i).ToTileCoordinates();
			if (tile == last)
				continue;
			if (!WorldGen.InWorld(tile.X, tile.Y, 5) || IsWall(tile) && !IsThin(tile, last, direction))
				return false;
			last = tile;
		}
		return true;
	}

	private static bool IsWall(Point tile) => WorldGen.SolidTile(tile.X, tile.Y);

	/// <summary>A single block behind a stair that rises away from it.</summary>
	private static bool IsThin(Point tile, Point last, int direction)
	{
		Tile stair = Main.tile[tile.X - direction, tile.Y];
		return last.X == tile.X - direction && stair.HasTile && TileID.Sets.Platforms[stair.TileType]
			&& stair.Slope == (direction > 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft)
			&& !IsWall(new Point(tile.X + direction, tile.Y));
	}
}
