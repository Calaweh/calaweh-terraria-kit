using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Settling;
using Terraria;
using Terraria.ID;
using WorldTravel.Villages;

namespace WorldTravel.Lands;

/// <summary>Joined houses and open yards beside each other on uneven ground. The kinds differ in how many buildings there are and in what order everything comes.</summary>
public abstract class OnGround : Arrangement
{
	/// <summary>So many rooms make one building.</summary>
	protected abstract int RoomsEach(Settlement town);

	protected virtual Shape Shape(Settlement town) => town.Is("coast") ? new Shape(4, 0) : new Shape(4, 3);

	/// <summary>From left to right. Each part is a building (a list of rooms) or a yard (a list of one piece). The gates come around it later.</summary>
	protected abstract IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards);

	protected virtual Earth GroundFor(Settlement town, int left, int width) => new(left, width);

	public override void Build(Settlement town, Rectangle site, List<Piece> pieces)
	{
		var random = town.Random;
		var rooms = pieces.Where(piece => piece.Kind.IsRoom).OrderBy(_ => random.Next()).ToList();
		var gates = pieces.Where(piece => IsAt(piece, "gate")).Select(gate => new List<Piece> { gate }).ToList();
		var yards = pieces.Where(piece => !piece.Kind.IsRoom && !IsAt(piece, "gate")).OrderBy(_ => random.Next()).Select(yard => new List<Piece> { yard }).ToList();
		int count = Math.Max(1, (int)Math.Round(rooms.Count / (float)RoomsEach(town)));
		var buildings = Enumerable.Range(0, count).Select(i => rooms.Where((_, at) => at % count == i).ToList()).ToList();
		var order = gates.Take(1).Concat(InOrder(town, buildings, yards)).Concat(gates.Skip(1)).ToList();

		int width = order.Sum(part => part[0].Kind.IsRoom ? part.Count * 6 + 50 : part[0].Width + 8) + 40;
		Earth earth = GroundFor(town, site.Center.X - width / 2, width);
		int x = earth.Left + 2, done = x - 1, under = x;
		var works = new List<Action>();
		for (int i = 0; i < order.Count; i++)
		{
			List<Piece> part = order[i];
			x += random.Next(2, 7);
			if (part[0].Kind.IsRoom)
			{
				x = Math.Max(x, under + 3);
				bool mayReach = Enumerable.Range(i + 1, 2).All(next => next < order.Count && !order[next][0].Kind.IsRoom && !IsAt(order[next][0], "mine", "landmark"));
				var building = new Cluster(town, part, Shape(town), x, earth, under, mayReach);
				if (building.Right > earth.Right)
				{
					town.Missed += part.Count;
					continue;
				}
				building.Lay(earth, done);
				works.Add(() => building.Build(earth));
				x = building.Right + 1;
				done = x - 1;
				under = building.Reach;
				continue;
			}
			Piece yard = part[0];
			if (x + yard.Width > earth.Right)
			{
				town.Missed++;
				continue;
			}
			foreach ((int left, int columns) in yard.Level)
			{
				earth.Level(x + left, columns, earth.MiddleOf(x + left, columns), done);
				done = x + left + columns - 1;
			}
			int at = x;
			works.Add(() => town.Build(yard, new Lot(town, at, yard.Width, earth[at + yard.Width / 2]) { Ground = column => earth[column] }));
			x += yard.Width;
		}
		earth.Shape();
		works.ForEach(work => work());
		earth.Smooth();
	}

	protected static bool IsAt(Piece piece, params string[] purposes) => purposes.Contains(piece.Kind.Purpose);

	/// <summary>Takes from both lists by turns.</summary>
	protected static IEnumerable<List<Piece>> Mixed(List<List<Piece>> buildings, List<List<Piece>> yards)
	{
		int each = Math.Max(1, (int)Math.Ceiling(yards.Count / (buildings.Count + 1f))), at = 0;
		foreach (List<Piece> building in buildings)
		{
			foreach (List<Piece> yard in yards.Skip(at).Take(each))
				yield return yard;
			at += each;
			yield return building;
		}
		foreach (List<Piece> yard in yards.Skip(at))
			yield return yard;
	}
}

/// <summary>Small buildings with yards between them.</summary>
public class Street : OnGround
{
	public override float Suits(Settlement town, Rectangle site) => town.Is("cave") ? 0 : 1;
	protected override int RoomsEach(Settlement town) => 5;
	protected override IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards) => Mixed(buildings, yards);
}

/// <summary>The square in the middle, buildings at both sides of it, and the fields outside.</summary>
public class AroundSquare : OnGround
{
	public override float Suits(Settlement town, Rectangle site) => town.Is("cave") ? 0 : town.Is("plain") || town.Is("desert") ? 2 : 0.7f;
	protected override int RoomsEach(Settlement town) => town.Is("town") ? 7 : 6;

	protected override IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards)
	{
		var middle = yards.Where(yard => IsAt(yard[0], "square", "landmark", "market")).OrderBy(yard => IsAt(yard[0], "square") ? 1 : 0).ToList();
		var others = yards.Except(middle).ToList();
		int left = others.Count / 2, half = (buildings.Count + 1) / 2;
		return others.Take(left).Concat(buildings.Take(half)).Concat(middle).Concat(buildings.Skip(half)).Concat(others.Skip(left));
	}
}

/// <summary>One large building that climbs the slope, and everything else below and above it.</summary>
public class Hillside : OnGround
{
	public override float Suits(Settlement town, Rectangle site) => town.Is("mountain") ? 4 : town.Is("snow") ? 1.5f : 0;
	protected override int RoomsEach(Settlement town) => 14;
	protected override Shape Shape(Settlement town) => new(4, 3);
	protected override IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards) => Mixed(buildings, yards);
}

/// <summary>The buildings stand high above the ground on trunks, with ropes down. The ground below stays as it is.</summary>
public class Canopy : OnGround
{
	public override float Suits(Settlement town, Rectangle site) => town.Is("jungle") ? 5 : 0;
	protected override int RoomsEach(Settlement town) => 6;
	protected override Shape Shape(Settlement town) => new(3, 0, Lift: town.Random.Next(8, 13));
	protected override IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards) => Mixed(buildings, yards);
}

/// <summary>A hall in the rock with an uneven floor. The building reaches into its floor and its roof.</summary>
public class Hollow : OnGround
{
	private const int High = 24, Low = 7;

	public override float Suits(Settlement town, Rectangle site) => town.Is("cave") ? 1 : 0;
	protected override int RoomsEach(Settlement town) => 7;
	protected override Shape Shape(Settlement town) => new(1, 3);
	protected override IEnumerable<List<Piece>> InOrder(Settlement town, List<List<Piece>> buildings, List<List<Piece>> yards) => Mixed(buildings, yards);

	protected override Earth GroundFor(Settlement town, int left, int width)
	{
		int middle = middleRow;
		double a = town.Random.NextDouble() * 6, b = town.Random.NextDouble() * 6;
		int Floor(int x) => middle + (int)Math.Round(Math.Sin(x / 21.0 + a) * 4 + Math.Sin(x / 8.0 + b) * 1.6);
		int right = left + width - 1;
		int Roof(int x)
		{
			double along = Math.Clamp((x - left) / (double)(right - left), 0, 1);
			return Floor(x) - Low - (int)Math.Round((High - Low) * Math.Pow(Math.Sin(along * Math.PI), 0.5) + Math.Sin(x / 11.0 + b) * 2.5 + Math.Sin(x / 3.7 + a) * 0.9);
		}
		for (int x = left - 3; x <= right + 3; x++)
		{
			bool isInside = x >= left && x <= right;
			(int top, int bottom) = (Roof(x), Floor(x));
			for (int y = top - 4; y <= bottom + 4; y++)
			{
				Tile tile = Main.tile[x, y];
				if (isInside && y >= top && y < bottom)
				{
					tile.ClearEverything();
					tile.WallType = WallID.Stone;
				}
				else if (tile.LiquidAmount > 0 || tile.HasTile && TileID.Sets.Falling[tile.TileType]) // Nothing runs or falls in. Other ways into the hall stay open.
					Carpenter.Block(x, y, TileID.Stone);
			}
		}
		return new Earth(left, width, Floor);
	}

	private int middleRow;

	public override void Build(Settlement town, Rectangle site, List<Piece> pieces)
	{
		middleRow = site.Center.Y + 10;
		base.Build(town, site, pieces);
	}
}
