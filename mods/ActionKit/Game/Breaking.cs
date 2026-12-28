using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using PathKit.Core;
using PathKit.Game;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace ActionKit.Game;

/// <summary>What a monster can break. One object for all monsters of a kind.</summary>
/// <param name="Power">Like that of a pickaxe: 35 for dirt and stone, 65 for the hardest things before hard mode, 200 for almost everything.</param>
/// <param name="Only">Only these tiles, for example only ice. Null for all that the rules allow.</param>
/// <param name="Drops">Whether the blocks fall down as items. A lot of them would fill the world.</param>
public sealed record Breaker(int Power, Func<int, bool> Only = null, bool Drops = false)
{
	/// <summary>Updates between two blows of somebody who digs their way.</summary>
	public int Pace { get; init; } = 12;
}

/// <summary>Somebody wants to break this tile.</summary>
public readonly record struct BreakQuestion(NPC Who, Breaker Breaker, int X, int Y)
{
	public Tile Tile => Main.tile[X, Y];
}

/// <summary>Says which tiles may be broken. Write another class for another rule, for example to protect a place. A single No is enough.</summary>
public abstract class BreakRule : ModType
{
	internal static readonly List<BreakRule> All = new();

	protected sealed override void Register()
	{
		ModTypeLookup<BreakRule>.Register(this);
		All.Add(this);
	}

	public override void Unload() => All.Remove(this);

	public abstract Verdict Judge(BreakQuestion question);
}

/// <summary>The land itself.</summary>
public sealed class NaturalGround : BreakRule
{
	public override Verdict Judge(BreakQuestion question) => Nature.Is(question.Tile.TileType) ? Verdict.Yes : Verdict.None;
}

/// <summary>What players have built is only broken when the host wants it.</summary>
public sealed class Buildings : BreakRule
{
	private static Func<int, int, bool> isOpen;

	/// <summary>Another mod allows it at certain tiles, for example in a village under siege. What breaks there always falls down as items.</summary>
	public static void Open(Func<int, int, bool> where)
	{
		Func<int, int, bool> before = isOpen;
		isOpen = before == null ? where : (x, y) => before(x, y) || where(x, y);
	}

	internal static bool IsOpen(int x, int y) => isOpen?.Invoke(x, y) == true;

	public override void Unload()
	{
		isOpen = null;
		base.Unload();
	}

	public override Verdict Judge(BreakQuestion question)
	{
		if (ActionConfig.Rules.AlsoBuildings)
			return Verdict.Yes;
		if (IsOpen(question.X, question.Y))
			return Verdict.Yes;
		return Built.IsFromPlayer(question.X, question.Y) || IsHome(question.X, question.Y) ? Verdict.No : Verdict.None;
	}

	/// <summary>Next to a wall that somebody has built. This also protects houses from before the mod was there.</summary>
	private static bool IsHome(int x, int y)
	{
		for (int i = x - 1; i <= x + 1; i++)
		{
			for (int j = y - 1; j <= y + 1; j++)
			{
				if (Main.wallHouse[Main.tile[i, j].WallType])
					return true;
			}
		}
		return false;
	}
}

/// <summary>What nobody could replace.</summary>
public sealed class Treasures : BreakRule
{
	public override Verdict Judge(BreakQuestion question)
	{
		(int x, int y, int type) = (question.X, question.Y, question.Tile.TileType);
		bool isSafe = Holds(type) || Main.tile[x, y - 1] is { HasTile: true } above && Holds(above.TileType); // Nor the ground under it.
		return isSafe || Main.tileDungeon[type] || !WorldGen.CanKillTile(x, y) ? Verdict.No : Verdict.None;
	}

	private static bool Holds(int type) => Main.tileContainer[type] || TileID.Sets.BasicChest[type] || TileID.Sets.BasicDresser[type]
		|| type is TileID.DemonAltar or TileID.ShadowOrbs or TileID.Heart or TileID.LifeFruit or TileID.LihzahrdBrick or TileID.LihzahrdAltar or TileID.ElderCrystalStand or TileID.PlanteraBulb;
}

/// <summary>
/// Lets monsters break tiles, by the same rules for all of them. It uses the way in which the game itself digs, so tiles of other mods work too.
/// Only where the world is calculated.
/// </summary>
public sealed class Breaking : ModSystem
{
	/// <summary>Blows in one update for the whole world. The rest waits.</summary>
	public const int MostAtOnce = 10;
	private const int MostWaiting = 4000, DiggingFor = 600, DigPrice = 12;

	private static readonly Backlog<Point, (NPC Who, int Type, Breaker Breaker)> waiting = new(MostWaiting);
	private static readonly HitTile hits = new();
	private static Player model; // The game asks a player how hard a tool hits. This one never enters the world.
	private static bool isQuiet;
	private static readonly Dictionary<Breaker, (NPC Who, uint Time)> diggers = new(); // Those of the last seconds. Rarely more than one or two kinds.

	/// <summary>Blows that wait for their turn.</summary>
	public static int Waiting => waiting.Count;

	/// <summary>A monster has broken a tile: who, where, and which type it was.</summary>
	public static event Action<NPC, Point, int> Broken;

	/// <summary>Whether this monster may break this tile.</summary>
	public static bool May(NPC who, Breaker breaker, int x, int y)
	{
		if (!ActionConfig.Rules.MonstersBreakBlocks || !WorldGen.InWorld(x, y, 10) || Main.tile[x, y] is not { HasTile: true } tile || breaker.Only?.Invoke(tile.TileType) == false || PowerAgainst(model ??= NewModel(), x, y, breaker.Power, 0, tile) <= 0)
			return false;
		return Verdicts.Decide(BreakRule.All, new BreakQuestion(who, breaker, x, y), static (rule, question) => rule.Judge(question));
	}

	/// <summary>The rules of the game for tools and tiles, also those of other mods. 0 when it is too hard.</summary>
	[UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetPickaxeDamage")]
	private static extern int PowerAgainst(Player player, int x, int y, int power, int number, Tile tile);

	private static Player NewModel() => new() { whoAmI = Main.maxPlayers };

	/// <summary>One blow on every tile that is touched. Large areas take several updates.</summary>
	/// <param name="isRound">Only within the largest circle in it.</param>
	/// <returns>How many tiles will be hit.</returns>
	public static int Hit(NPC who, Breaker breaker, Rectangle area, bool isRound = false)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return 0;
		int count = 0;
		Vector2 middle = area.Center.ToVector2(), half = area.Size() / 2;
		for (int y = area.Top / 16; y <= (area.Bottom - 1) / 16; y++) // From above, so that sand does not fall into the hole.
		{
			for (int x = area.Left / 16; x <= (area.Right - 1) / 16; x++)
			{
				if (isRound && ((new Vector2(x * 16 + 8, y * 16 + 8) - middle) / half).LengthSquared() > 1)
					continue;
				if (May(who, breaker, x, y) && waiting.Add(new Point(x, y), (who, who.type, breaker)))
					count++;
			}
		}
		return count;
	}

	/// <summary>
	/// For somebody who walks with <see cref="Walker.Follow"/>: from now on they also find ways through the ground, and break what is in the way, blow by blow.
	/// Call it in every update, on all computers.
	/// </summary>
	/// <returns>True while something is in the way.</returns>
	public static bool Dig(NPC who, Breaker breaker)
	{
		var walker = Walker.Of(who);
		walker.Body ??= Walker.BodyOf(who) with { Digs = DigPrice, DigsIn = Cell.Weak, DigsWide = true };
		diggers[breaker] = (who, Main.GameUpdateCount);
		if (walker.InTheWay(who) is not Point tile)
			return false;
		if (Main.netMode != NetmodeID.MultiplayerClient && (Main.GameUpdateCount + (uint)who.whoAmI) % (uint)breaker.Pace == 0 && May(who, breaker, tile.X, tile.Y))
			waiting.Add(tile, (who, who.type, breaker));
		return true;
	}

	/// <summary>Where diggers may plan a way. Nobody pays for these questions while nobody digs.</summary>
	/// <remarks>Several kinds that dig at the same time share one map, so only what all of them can break is in it. Nobody gets stuck then.</remarks>
	private static bool IsWeak(int x, int y)
	{
		if (diggers.Count == 0)
			return false;
		foreach ((Breaker breaker, (NPC who, _)) in diggers)
		{
			if (!May(who, breaker, x, y))
				return false;
		}
		return true;
	}

	public override void SetStaticDefaults() => Paths.AddDiggers(IsWeak, Cell.Weak);

	public override void PostUpdateNPCs()
	{
		waiting.Do(MostAtOnce, Strike);
		foreach ((Breaker breaker, (_, uint time)) in diggers)
		{
			if (Main.GameUpdateCount - time > DiggingFor)
				diggers.Remove(breaker);
		}
	}

	private static bool Strike(Point at, (NPC Who, int Type, Breaker Breaker) work)
	{
		(NPC who, int whoType, Breaker breaker) = work;
		if (who.type != whoType || !May(who, breaker, at.X, at.Y)) // The world may have changed in the meantime.
			return false;
		int type = Main.tile[at.X, at.Y].TileType;
		model ??= NewModel();
		(model.hitTile, model.Center) = (hits, at.ToWorldCoordinates());
		int before = Damage(at);
		bool drops = breaker.Drops || Buildings.IsOpen(at.X, at.Y);
		isQuiet = !drops;
		try
		{
			model.PickTile(at.X, at.Y, breaker.Power);
		}
		finally
		{
			isQuiet = false;
		}
		bool isGone = !Main.tile[at.X, at.Y].HasTile;
		if (!isGone && Damage(at) <= before)
			return false; // Too hard.
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, isGone && !drops ? 4 : 0, at.X, at.Y, isGone ? 0 : 1);
		if (isGone)
			Broken?.Invoke(who, at, type);
		return true;
	}

	private static int Damage(Point at) => hits.data[hits.HitObject(at.X, at.Y, 1)].damage;

	public override void ClearWorld()
	{
		waiting.Clear();
		diggers.Clear();
	}

	public override void Unload()
	{
		ClearWorld();
		(model, Broken) = (null, null);
	}

	private sealed class NoLitter : GlobalItem
	{
		public override void OnSpawn(Item item, IEntitySource source)
		{
			if (isQuiet)
				item.TurnToAir();
		}
	}
}
