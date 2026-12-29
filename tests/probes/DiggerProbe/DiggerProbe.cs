using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ActionKit.Game;
using Microsoft.Xna.Framework;
using MonsterKit.Examples.Goblins;
using PathKit.Game;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace DiggerProbe;

public class DiggerProbe : Mod { }

/// <summary>Three players sit in closed rooms inside the rock: beside, below and above a goblin that digs. For digger_test.py.</summary>
public class Rooms : ModSystem
{
	private const int Wide = 90, High = 60, Limit = 60 * 55;
	private static readonly string Output = Environment.GetEnvironmentVariable("DIGGER_RESULT");
	private static readonly (string Name, int X, int Y)[] rooms = { ("beside", 16, 0), ("below", 12, 10), ("above", 14, -10) };

	private readonly NPC[] goblins = new NPC[rooms.Length];
	private readonly int[] arrived = new int[rooms.Length], solid = new int[rooms.Length];
	private readonly bool[] hasStruck = new bool[rooms.Length], hasDug = new bool[rooms.Length];
	private int time, left, top;

	private Rectangle AreaOf(int i) => new(left + i * (Wide + 30), top, Wide, High);
	private Point StartOf(int i) => new(AreaOf(i).X + 30, top + High / 2);
	private Point PlaceOf(int i) => StartOf(i) + new Point(rooms[i].X, rooms[i].Y);
	private int CountIn(Rectangle area, int type) => Enumerable.Range(area.X, area.Width).Sum(x => Enumerable.Range(area.Y, area.Height).Count(y => Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type));

	/// <summary>A room five wide and four high, on this floor.</summary>
	private static void Carve(Point floor)
	{
		for (int x = floor.X - 2; x <= floor.X + 2; x++)
		{
			for (int y = floor.Y - 4; y < floor.Y; y++)
				Main.tile[x, y].ClearEverything();
		}
	}

	public override void PostUpdateEverything()
	{
		Player[] players = Main.player.Where(player => player.active).ToArray();
		if (Output == null || !Main.dedServ || time < 0 || players.Length < rooms.Length)
			return;
		if (++time == 1)
		{
			(left, top) = (Main.spawnTileX - 180, Main.spawnTileY - 150);
			for (int i = 0; i < rooms.Length; i++)
			{
				Rectangle area = AreaOf(i);
				for (int x = area.Left; x < area.Right; x++)
				{
					for (int y = area.Top; y < area.Bottom; y++)
					{
						Tile tile = Main.tile[x, y];
						tile.ClearEverything();
						(tile.HasTile, tile.TileType) = (true, x % 7 == 0 ? TileID.GrayBrick : TileID.Stone); // Bricks belong to somebody.
						if (x % 7 == 0 && y % 12 > 5)
							tile.TileType = TileID.Dirt;
					}
				}
				Carve(StartOf(i));
				Carve(PlaceOf(i));
				solid[i] = CountIn(area, TileID.GrayBrick);
			}
		}
		for (int i = 0; i < rooms.Length; i++)
		{
			(players[i].position, players[i].velocity) = (PlaceOf(i).ToWorldCoordinates(0, 0) - new Vector2(0, players[i].height), Vector2.Zero);
			players[i].statLife = players[i].statLifeMax2;
		}
		if (time == 30)
		{
			for (int i = 0; i < rooms.Length; i++)
				goblins[i] = NPC.NewNPCDirect(null, StartOf(i).X * 16 + 8, StartOf(i).Y * 16, ModContent.NPCType<GoblinDigger>());
		}
		if (time <= 30)
			return;
		for (int i = 0; i < rooms.Length; i++)
		{
			hasDug[i] |= Walker.Of(goblins[i]).InTheWay(goblins[i]) != null;
			if (arrived[i] == 0 && Vector2.Distance(goblins[i].Center, players[i].Center) < 56)
				arrived[i] = time - 30;
			hasStruck[i] |= Actor.Of(goblins[i]).Current?.Move is GoblinDigger.PickSwing;
		}
		if (time < Limit && !hasStruck.All(it => it))
			return;
		time = -1;
		var lines = new List<string>();
		for (int i = 0; i < rooms.Length; i++)
		{
			NPC goblin = goblins[i];
			lines.Add($"{rooms[i].Name}|{(arrived[i] > 0 ? 1 : 0)}|{arrived[i] / 60f:0.0}|{(hasDug[i] ? 1 : 0)}|{(hasStruck[i] ? 1 : 0)}|{solid[i] - CountIn(AreaOf(i), TileID.GrayBrick)}|{(goblin.active ? 1 : 0)}|{goblin.Center / 16 - PlaceOf(i).ToVector2()} {Walker.Of(goblin)}");
		}
		int LifeIn(int mode)
		{
			Main.GameMode = mode;
			var goblin = new NPC();
			goblin.SetDefaults(ModContent.NPCType<GoblinDigger>());
			return goblin.lifeMax;
		}
		int before = Main.GameMode;
		lines.Add($"modes|{LifeIn(GameModeID.Normal)}|{LifeIn(GameModeID.Expert)}|{LifeIn(GameModeID.Master)}");
		Main.GameMode = before;
		var free = new NPC();
		Func<NPC, bool> isAllowed = Only.If<NPC>(new Condition(Terraria.Localization.LocalizedText.Empty, () => time < 0), new Condition(Terraria.Localization.LocalizedText.Empty, () => before < 0));
		Func<NPC, bool> isFine = Only.If<NPC>(new Condition(Terraria.Localization.LocalizedText.Empty, () => time < 0));
		lines.Add($"only|{(isFine(free) && !isAllowed(free) ? 1 : 0)}");
		lines.Add($"items|{Main.item.Count(item => item.active && Enumerable.Range(0, rooms.Length).Any(i => AreaOf(i).Contains(item.Center.ToTileCoordinates())))}");
		File.WriteAllLines(Output + ".part", lines);
		File.Move(Output + ".part", Output, true);
	}
}
