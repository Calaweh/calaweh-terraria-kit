using System.Collections.Generic;
using System.Linq;
using SubworldLibrary;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using WorldTravel.Worlds;

namespace WorldTravel.Lands;

/// <summary>Several natural worlds in a row with seas between them, and villages and towns in all kinds of land.</summary>
public class WideLands : CustomWorld
{
	public const int PartWidth = 4200;

	/// <summary>More than the game has room for needs BigWorld.</summary>
	public static int Parts => ModLoader.HasMod("BigWorld") ? WorldTravelConfig.Rules.PartsOfWideLands : 2;

	/// <summary>0 for the first map. Those behind it are <see cref="FarLands"/>.</summary>
	public virtual int Number => 0;

	/// <summary>The map on this side: -1 for the left, 1 for the right. Whoever sails on and on comes back to the first one.</summary>
	public WideLands Beyond(int side)
	{
		WideLands[] all = ModContent.GetContent<WideLands>().OrderBy(map => map.Number).ToArray();
		return all[(Number + side + all.Length) % all.Length];
	}

	public override int Width => PartWidth * Parts;
	public override int Height => 1200;
	public override bool ShouldSave => true;
	public override bool HasSpace => true;
	public override bool HasUnderworld => true;
	public override List<GenPass> Tasks => LandBuilder.Tasks();
}

/// <summary>More maps like the first one, behind its seas. Each of them is made when somebody sails there for the first time.</summary>
[Autoload(false)]
public class FarLands(int number) : WideLands
{
	/// <summary>With the first one. Together they are a ring of about 100,000 tiles.</summary>
	public const int Maps = 8;

	public override int Number => number;
	public override string Name => $"WideLands{number + 1}";
	public override LocalizedText DisplayName => ModContent.GetInstance<WideLands>().Mod.GetLocalization("Subworlds.FarLands.DisplayName").WithFormatArgs(number + 1);
}
