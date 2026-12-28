using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using PathKit.Game;
using PlaceKit.Layouts;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Orders;

/// <summary>
/// Takes down what somebody has built in an area: furniture, then blocks and the walls behind from the top. The material goes into the storehouse.
/// Natural ground, chests and flags stay. Nobody repairs it afterwards.
/// </summary>
public class TearDown : Order
{
	private const int Look = 6, FullBag = 15; // Updates between two looks; kinds of items to carry.

	private readonly Dictionary<int, (Point Tile, bool Wall)> jobs = new(); // By person.
	private readonly HashSet<(Point, bool)> skipped = new();
	private readonly HashSet<int> stowing = new();
	private int all;

	/// <summary>In tiles.</summary>
	public Rectangle Area { get; set; }

	/// <summary>Only the walls behind, and nothing in front of them.</summary>
	public bool OnlyWalls { get; set; }

	/// <summary>Also what players have built. For orders that a player gives.</summary>
	public bool AlsoPlayers { get; set; } = true;

	public override int MostWorkers => 3;
	public override float Suits(Persona who) => who.Job.Builds ? 2 : Age > 90 ? 0.9f : 0;
	public override float DonePart => all == 0 ? 0 : 1 - (float)Count() / all;

	public override void OnPosted() => Place.Get<Buildings>().Change(Area, (_, part) =>
	{
		if (!OnlyWalls && (part.Tile < 0 || !Nature.Is(part.Tile)))
			part.Tile = Part.Any;
		part.Wall = Part.Any;
		return part;
	});

	private bool IsLeft(Point at, bool wall)
	{
		Tile tile = Main.tile[at.X, at.Y];
		if (wall)
			return !Ground.IsNaturalWall(tile.WallType);
		return !OnlyWalls && tile.HasTile && !Nature.Is(tile.TileType) && !Main.tileContainer[tile.TileType] && !Worker.IsScaffold(at) && TileLoader.GetTile(tile.TileType) is not (LayoutFlagTile or Hearts.AltarTile)
			&& (AlsoPlayers || !Place.Get<Ground>().IsFromPlayer(at.X, at.Y));
	}

	private int Count()
	{
		int count = 0;
		for (int i = 0; i < Area.Width * Area.Height; i++)
		{
			var at = new Point(Area.X + i % Area.Width, Area.Y + i / Area.Width);
			count += (IsLeft(at, false) ? 1 : 0) + (IsLeft(at, true) ? 1 : 0);
		}
		return count;
	}

	/// <summary>What comes next: furniture, then everything from the top, ropes and platforms a little later.</summary>
	private (Point Tile, bool Wall)? Next(Vector2 here)
	{
		(Point, bool)? best = null;
		float least = float.MaxValue;
		for (int i = 0; i < Area.Width * Area.Height * 2; i++)
		{
			(Point at, bool wall) = (new Point(Area.X + i / 2 % Area.Width, Area.Y + i / 2 / Area.Width), i % 2 == 1);
			if (!IsLeft(at, wall) || skipped.Contains((at, wall)) || jobs.ContainsValue((at, wall)))
				continue;
			int type = Main.tile[at.X, at.Y].TileType;
			bool isWay = Main.tileSolidTop[type] || Main.tileRope[type]; // They still have to get up there.
			float stage = wall || Main.tileSolid[type] || isWay ? 200 : 0;
			float price = stage + (at.Y - Area.Y + (isWay ? 6 : 0)) * 6 + Math.Abs(at.X - here.X) + Math.Abs(at.Y - here.Y);
			if (price < least)
				(best, least) = ((at, wall), price);
		}
		return best;
	}

	public override Progress Work(Worker worker)
	{
		int id = worker.Persona.Id;
		if (all == 0)
			all = Math.Max(1, Count());
		if (stowing.Contains(id))
		{
			Progress there = worker.Stow();
			if (there != Progress.GoesOn)
				stowing.Remove(id);
			return there == Progress.Waits ? there : Progress.GoesOn;
		}
		if (!jobs.TryGetValue(id, out var job))
		{
			if ((Main.GameUpdateCount + (uint)id) % Look != 0)
				return Progress.GoesOn;
			if (Next(worker.NPC.Center / 16) is not { } next)
				return worker.Stow() == Progress.GoesOn || jobs.Count > 0 ? Progress.GoesOn : skipped.Count > 0 ? Progress.Impossible : Progress.Done;
			jobs[id] = job = next;
		}
		if (!IsLeft(job.Tile, job.Wall))
		{
			jobs.Remove(id);
			if (worker.Bag.Items.Count >= FullBag)
				stowing.Add(id);
			return Progress.GoesOn;
		}
		if (!worker.Reach(job.Tile))
			return Progress.GoesOn;
		if ((job.Wall ? worker.BreakWall(job.Tile) : worker.Dig(job.Tile)) == Progress.Impossible)
		{
			skipped.Add(job);
			jobs.Remove(id);
		}
		return Progress.GoesOn;
	}

	/// <summary>Without bodies: the next part, with the material straight into the storehouse.</summary>
	public override Progress WorkUnseen(Persona who)
	{
		if (Next(Area.Center.ToVector2()) is not var (tile, isWall))
			return Progress.Done;
		var got = new Bag();
		Hands.Catch(got, null, () =>
		{
			if (isWall)
				WorldGen.KillWall(tile.X, tile.Y);
			else
				WorldGen.KillTile(tile.X, tile.Y);
		});
		foreach (Item item in got.Items)
			Place.Get<Storehouse>().Put(item);
		if (IsLeft(tile, isWall))
			skipped.Add((tile, isWall));
		Worker.Tell(tile);
		return Progress.GoesOn;
	}

	public override void Save(TagCompound tag) => (tag["area"], tag["walls"], tag["players"], tag["all"]) = (Area, OnlyWalls, AlsoPlayers, all);
	public override void Load(TagCompound tag) => (Area, OnlyWalls, AlsoPlayers, all) = (tag.Get<Rectangle>("area"), tag.GetBool("walls"), tag.GetBool("players"), tag.GetInt("all"));
}
