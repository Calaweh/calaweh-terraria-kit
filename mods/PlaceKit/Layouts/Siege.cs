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

/// <summary>The flag itself stays, and what it stands on.</summary>
[ExtendsFromMod("ActionKit")]
public sealed class FlagIsSafe : BreakRule
{
	public override Verdict Judge(BreakQuestion question)
	{
		int flag = ModContent.TileType<LayoutFlagTile>();
		return question.Tile.TileType == flag || Main.tile[question.X, question.Y - 1] is { HasTile: true } above && above.TileType == flag ? Verdict.No : Verdict.None;
	}
}
