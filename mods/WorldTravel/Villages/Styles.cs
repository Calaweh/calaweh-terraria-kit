using System.Linq;
using Terraria.ID;
using WorldTravel.Lands;

namespace WorldTravel.Villages;

/// <summary>What the houses of one village are made of. Everything comes from the game itself, so it looks like the game, can be mined and can be used. Frame, roof and beam are blocks, the others are items.</summary>
public sealed record Style
{
	public int Frame { get; init; } // Posts, floors and ceilings.
	public int Wall { get; init; }
	public int Roof { get; init; }

	/// <summary>The wall of the storehouse, when it should stand out from the houses.</summary>
	public int StoreWall { get => storeWall > 0 ? storeWall : Wall; init => storeWall = value; }

	private readonly int storeWall;
	public int Window { get; init; } = ItemID.GlassWall;
	public int Beam { get; init; } = ItemID.WoodenBeam;
	public int Platform { get; init; }
	public int Door { get; init; }
	public int Bed { get; init; }
	public int Table { get; init; }
	public int Chair { get; init; }
	public int Bookcase { get; init; }
	public int Dresser { get; init; }
	public int Lantern { get; init; }
	public RoofShape[] Shapes { get; init; }

	/// <summary>How many tiles the floor lies above the ground.</summary>
	public int Stilts { get; init; }

	/// <summary>A layer of snow on the roof.</summary>
	public bool Snow { get; init; }

	/// <summary>The style of a village by its tag, or null.</summary>
	public static Style Of(PlaceKit.Places.Place place)
		=> place.Is("fishing") ? Fishing : place.Is("farming") ? Farming : place.Is("market") ? Market : place.Is("forest") ? Forest : place.Is("mountain") ? Mountain : place.Is("deep") ? Town
			: LandVillage.All.FirstOrDefault(land => place.Is(land.Tag))?.Style;

	/// <summary>The town over the mine: walls of stone below, timber above.</summary>
	public static readonly Style Town = new()
	{
		Frame = TileID.WoodBlock, Wall = ItemID.WhiteDynastyWall, Roof = TileID.RedDynastyShingles, Platform = ItemID.WoodPlatform, Door = ItemID.WoodenDoor, Bed = ItemID.Bed,
		Table = ItemID.WoodenTable, Chair = ItemID.WoodenChair, Bookcase = ItemID.Bookcase, Dresser = ItemID.Dresser, Lantern = ItemID.ChainLantern,
		Shapes = new[] { RoofShape.Gable, RoofShape.Hip, RoofShape.Gambrel },
	};

	public static readonly Style
		Fishing = new()
		{
			Frame = TileID.PalmWood, Wall = ItemID.PalmWoodWall, Roof = TileID.BlueDynastyShingles, Stilts = 2, Platform = ItemID.PalmWoodPlatform, Door = ItemID.PalmWoodDoor, Bed = ItemID.PalmWoodBed,
			Table = ItemID.PalmWoodTable, Chair = ItemID.PalmWoodChair, Bookcase = ItemID.PalmWoodBookcase, Dresser = ItemID.PalmWoodDresser, Lantern = ItemID.PalmWoodLantern,
			Shapes = new[] { RoofShape.Gable, RoofShape.Shed, RoofShape.Gambrel },
		},
		Farming = new()
		{
			Frame = TileID.WoodBlock, Wall = ItemID.WhiteDynastyWall, Roof = TileID.HayBlock, Platform = ItemID.WoodPlatform, Door = ItemID.WoodenDoor, Bed = ItemID.Bed,
			Table = ItemID.WoodenTable, Chair = ItemID.WoodenChair, Bookcase = ItemID.Bookcase, Dresser = ItemID.Dresser, Lantern = ItemID.ChainLantern,
			Shapes = new[] { RoofShape.Hip, RoofShape.Gable, RoofShape.Swept },
		},
		Market = new()
		{
			Frame = TileID.RedBrick, Wall = ItemID.RedStuccoWall, StoreWall = ItemID.WhiteDynastyWall, Roof = TileID.RedDynastyShingles, Beam = TileID.RichMahoganyBeam, Platform = ItemID.RichMahoganyPlatform, Door = ItemID.RichMahoganyDoor, Bed = ItemID.RichMahoganyBed,
			Table = ItemID.RichMahoganyTable, Chair = ItemID.RichMahoganyChair, Bookcase = ItemID.RichMahoganyBookcase, Dresser = ItemID.RichMahoganyDresser, Lantern = ItemID.RichMahoganyLantern,
			Shapes = new[] { RoofShape.Gable, RoofShape.Gambrel, RoofShape.Hip },
		},
		Forest = new()
		{
			Frame = TileID.WoodBlock, Wall = ItemID.WoodWall, Roof = TileID.LeafBlock, Platform = ItemID.LivingWoodPlatform, Door = ItemID.LivingWoodDoor, Bed = ItemID.LivingWoodBed,
			Table = ItemID.LivingWoodTable, Chair = ItemID.LivingWoodChair, Bookcase = ItemID.LivingWoodBookcase, Dresser = ItemID.LivingWoodDresser, Lantern = ItemID.LivingWoodLantern,
			Shapes = new[] { RoofShape.Swept, RoofShape.Gable },
		},
		Mountain = new()
		{
			Frame = TileID.GrayBrick, Wall = ItemID.GrayBrickWall, StoreWall = ItemID.BorealWoodWall, Roof = TileID.BorealWood, Snow = true, Beam = TileID.BorealBeam, Platform = ItemID.BorealWoodPlatform, Door = ItemID.BorealWoodDoor, Bed = ItemID.BorealWoodBed,
			Table = ItemID.BorealWoodTable, Chair = ItemID.BorealWoodChair, Bookcase = ItemID.BorealWoodBookcase, Dresser = ItemID.BorealWoodDresser, Lantern = ItemID.BorealWoodLantern,
			Shapes = new[] { RoofShape.Steep, RoofShape.Swept, RoofShape.Gable },
		},
		Snowy = new()
		{
			Frame = TileID.BorealWood, Wall = ItemID.BorealWoodWall, Roof = TileID.BorealWood, Snow = true, Beam = TileID.BorealBeam, Platform = ItemID.BorealWoodPlatform, Door = ItemID.BorealWoodDoor, Bed = ItemID.BorealWoodBed,
			Table = ItemID.BorealWoodTable, Chair = ItemID.BorealWoodChair, Bookcase = ItemID.BorealWoodBookcase, Dresser = ItemID.BorealWoodDresser, Lantern = ItemID.BorealWoodLantern,
			Shapes = new[] { RoofShape.Steep, RoofShape.Swept, RoofShape.Gable },
		},
		Jungle = new()
		{
			Frame = TileID.RichMahogany, Wall = ItemID.RichMahoganyWall, Roof = TileID.LeafBlock, Stilts = 2, Beam = TileID.RichMahoganyBeam, Platform = ItemID.RichMahoganyPlatform, Door = ItemID.RichMahoganyDoor, Bed = ItemID.RichMahoganyBed,
			Table = ItemID.RichMahoganyTable, Chair = ItemID.RichMahoganyChair, Bookcase = ItemID.RichMahoganyBookcase, Dresser = ItemID.RichMahoganyDresser, Lantern = ItemID.RichMahoganyLantern,
			Shapes = new[] { RoofShape.Swept, RoofShape.Gable, RoofShape.Shed },
		},
		Desert = new()
		{
			Frame = TileID.SandstoneBrick, Wall = ItemID.SandstoneBrickWall, Roof = TileID.SmoothSandstone, Beam = TileID.WoodenBeam, Platform = ItemID.PalmWoodPlatform, Door = ItemID.PalmWoodDoor, Bed = ItemID.PalmWoodBed,
			Table = ItemID.PalmWoodTable, Chair = ItemID.PalmWoodChair, Bookcase = ItemID.PalmWoodBookcase, Dresser = ItemID.PalmWoodDresser, Lantern = ItemID.PalmWoodLantern,
			Shapes = new[] { RoofShape.Hip, RoofShape.Shed, RoofShape.Gambrel },
		},
		Cave = new()
		{
			Frame = TileID.GrayBrick, Wall = ItemID.StoneSlabWall, Roof = TileID.StoneSlab, Platform = ItemID.WoodPlatform, Door = ItemID.WoodenDoor, Bed = ItemID.Bed,
			Table = ItemID.WoodenTable, Chair = ItemID.WoodenChair, Bookcase = ItemID.Bookcase, Dresser = ItemID.Dresser, Lantern = ItemID.ChainLantern,
			Shapes = new[] { RoofShape.Shed, RoofShape.Hip },
		};
}
