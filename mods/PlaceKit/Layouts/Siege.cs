using ActionKit.Core;
using ActionKit.Game;
using Terraria;
using Terraria.ModLoader;

namespace PlaceKit.Layouts;

/// <summary>Together with ActionKit: while a place with a flag is in danger, monsters that break blocks also break its buildings. Without that mod, nothing here exists.</summary>
[ExtendsFromMod("ActionKit")]
public sealed class Siege : ModSystem
{
	public override void SetStaticDefaults()
	{
		Buildings.Open(Layout.IsOpenAt);
		Layout.PlayersPartRestored += Built.Note;
	}
}

/// <summary>The flag itself stays, an altar too, and what they stand on.</summary>
[ExtendsFromMod("ActionKit")]
public sealed class FlagIsSafe : BreakRule
{
	public override Verdict Judge(BreakQuestion question)
	{
		static bool IsSafe(Tile tile) => tile.HasTile && TileLoader.GetTile(tile.TileType) is LayoutFlagTile or Hearts.AltarTile;
		return IsSafe(question.Tile) || IsSafe(Main.tile[question.X, question.Y - 1]) ? Verdict.No : Verdict.None;
	}
}
