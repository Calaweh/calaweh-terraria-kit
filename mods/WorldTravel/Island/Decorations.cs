using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace WorldTravel.Island;

/// <summary>All plants, corals and ruins of the island. A new one needs a line here and a picture in Island/Art.</summary>
public sealed class Decorations : ILoadable
{
	private static readonly Vector3 Coral = new(0.85f, 0.55f, 0.75f), Moss = new(0.36f, 0.86f, 0.8f), Blue = new(0.4f, 0.95f, 1.2f), Violet = new(0.75f, 0.5f, 1.1f);

	public static readonly Decoration
		FanCoral = new("FanCoral", 5, 4, 4) { Light = Coral * 0.5f },
		TubeCoral = new("TubeCoral", 4, 4, 4) { Light = Coral },
		BrainCoral = new("BrainCoral", 3, 2, 4) { Light = Coral * 0.4f },
		Anemone = new("Anemone", 3, 3, 4) { Light = Coral * 0.7f },
		Kelp = new("Kelp", 2, 4, 4) { Soft = true },
		TallKelp = new("TallKelp", 2, 7, 4) { Soft = true },
		SmallMushroom = new("SmallMushroom", 2, 1, 4) { Light = Moss * 0.6f, Soft = true },
		Mushroom = new("Mushroom", 3, 3, 4) { Light = Moss },
		GiantMushroom = new("GiantMushroom", 5, 6, 4) { Light = Moss * 1.3f },
		MossTuft = new("MossTuft", 1, 1, 6) { Soft = true },
		BeachGrass = new("BeachGrass", 1, 1, 4) { Soft = true },
		Shells = new("Shells", 2, 1, 4) { Soft = true },
		Starfish = new("Starfish", 1, 1, 2) { Soft = true },
		Crystals = new("Crystals", 4, 4, 3) { Light = Blue },
		StoneArch = new("StoneArch", 10, 10, 1),
		Column = new("Column", 3, 18, 2) { Light = Blue * 0.3f },
		BrokenColumn = new("BrokenColumn", 3, 11, 2) { Light = Blue * 0.3f },
		TempleGate = new("TempleGate", 10, 12, 2) { Light = Blue * 0.6f },
		GiantClam = new("GiantClam", 12, 8, 1) { Light = new Vector3(0.9f, 1.2f, 1.3f) },
		Stalactite = new("Stalactite", 2, 3, 6) { Hangs = true },
		HangingCrystals = new("HangingCrystals", 3, 3, 3) { Hangs = true, Light = Violet },
		Vine = new("Vine", 2, 3, 3) { Hangs = true, Soft = true },
		LongVine = new("LongVine", 2, 6, 3) { Hangs = true, Soft = true },
		Lantern = new("Lantern", 3, 6, 1) { Hangs = true, Light = Blue, LightFrom = 3 },
		LongLantern = new("LongLantern", 3, 9, 1) { Hangs = true, Light = Blue, LightFrom = 6 };

	public static readonly Decoration[] All =
	{
		FanCoral, TubeCoral, BrainCoral, Anemone, Kelp, TallKelp, SmallMushroom, Mushroom, GiantMushroom, MossTuft, BeachGrass, Shells, Starfish,
		Crystals, StoneArch, Column, BrokenColumn, TempleGate, GiantClam, Stalactite, HangingCrystals, Vine, LongVine, Lantern, LongLantern,
	};

	public void Load(Mod mod)
	{
		foreach (Decoration decoration in All)
			mod.AddContent(decoration);
	}

	public void Unload()
	{
	}
}

[Autoload(false)]
public class Decoration : ModTile
{
	private const int Pause = 6; // Updates for each picture.

	private readonly string name;

	public readonly int Width, Height, Styles;

	public Decoration(string name, int width, int height, int styles)
	{
		this.name = name;
		Width = width;
		Height = height;
		Styles = styles;
	}

	/// <summary>The part of the mod that it belongs to.</summary>
	public string Folder { get; init; } = "Island";

	/// <summary>Hangs from the ceiling instead of standing on the ground.</summary>
	public bool Hangs { get; init; }

	/// <summary>Is fixed to a wall instead of standing or hanging.</summary>
	public bool OnWall { get; init; }

	/// <summary>A row on which people stand, like the planter boxes of the game. It carries itself.</summary>
	public bool Carries { get; init; }

	/// <summary>Can be cut with any weapon, like grass.</summary>
	public bool Soft { get; init; }

	/// <summary>Pictures of a movement, below each other.</summary>
	public int Frames { get; init; } = 1;

	/// <summary>Tiles of the game at which the same things can be made.</summary>
	public int[] WorksAs { get; init; } = System.Array.Empty<int>();

	public Vector3 Light { get; init; }

	/// <summary>The first row that gives light.</summary>
	public int LightFrom { get; init; }

	public override string Name => name;
	public override string Texture => $"WorldTravel/{Folder}/Art/{name}";

	public override void SetStaticDefaults()
	{
		Main.tileFrameImportant[Type] = true;
		Main.tileNoAttach[Type] = true;
		Main.tileLavaDeath[Type] = true;
		Main.tileCut[Type] = Soft;
		Main.tileSolid[Type] = Main.tileSolidTop[Type] = Carries;
		Main.tileLighted[Type] = Light != Vector3.Zero;
		TileID.Sets.DisableSmartCursor[Type] = true;

		TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
		TileObjectData.newTile.Width = Width;
		TileObjectData.newTile.Height = Height;
		TileObjectData.newTile.CoordinateHeights = new int[Height];
		System.Array.Fill(TileObjectData.newTile.CoordinateHeights, 16);
		TileObjectData.newTile.StyleHorizontal = true;
		TileObjectData.newTile.WaterDeath = false;
		TileObjectData.newTile.WaterPlacement = LiquidPlacement.Allowed;
		TileObjectData.newTile.Origin = new Point16(0, Hangs ? 0 : Height - 1);
		TileObjectData.newTile.AnchorBottom = Hangs || OnWall || Carries ? AnchorData.Empty : new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop, Width, 0);
		TileObjectData.newTile.AnchorTop = Hangs ? new AnchorData(AnchorType.SolidTile, Width, 0) : AnchorData.Empty;
		TileObjectData.newTile.AnchorWall = OnWall;
		TileObjectData.newTile.DrawYOffset = Hangs ? -2 : OnWall || Carries ? 0 : 2; // Reaches a little into the rock, so it looks rooted.
		TileObjectData.addTile(Type);

		if (Frames > 1)
			AnimationFrameHeight = Height * 18;
		AdjTiles = WorksAs;
		DustType = DustID.Stone;
		HitSound = Soft ? SoundID.Grass : SoundID.Dig;
		AddMapEntry(Light == Vector3.Zero ? new Color(110, 130, 110) : new Color(Light + new Vector3(0.2f)));
	}

	public override void AnimateTile(ref int frame, ref int frameCounter)
	{
		if (Frames > 1 && ++frameCounter >= Pause)
			(frame, frameCounter) = ((frame + 1) % Frames, 0);
	}

	public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
	{
		if (Main.tile[i, j].TileFrameY / 18 >= LightFrom)
			(r, g, b) = (Light.X, Light.Y, Light.Z);
	}

	/// <summary>Places it with its left bottom (or left top, when it hangs) at the given empty tile. Needs free space and full support.</summary>
	public bool TryPlace(int x, int y, int style)
	{
		int top = Hangs ? y : y - Height + 1, support = Hangs ? y - 1 : y + 1;
		if (!WorldGen.InWorld(x, top, 20) || !WorldGen.InWorld(x + Width, top + Height, 20))
			return false;
		for (int i = x; i < x + Width; i++)
		{
			if (!OnWall && !Carries && !WorldGen.SolidTile(i, support) && (Hangs || !IsFloor(Main.tile[i, support])))
				return false;
			for (int j = top; j < top + Height; j++)
			{
				if (Main.tile[i, j].HasTile || OnWall && Main.tile[i, j].WallType == WallID.None)
					return false;
			}
		}
		for (int i = 0; i < Width; i++)
		{
			for (int j = 0; j < Height; j++)
			{
				Tile tile = Main.tile[x + i, top + j];
				tile.HasTile = true;
				tile.TileType = Type;
				tile.TileFrameX = (short)((style * Width + i) * 18);
				tile.TileFrameY = (short)(j * 18);
			}
		}
		return true;
	}

	/// <summary>Boards that can be stood on and jumped through.</summary>
	private static bool IsFloor(Tile tile) => tile.HasTile && Main.tileSolidTop[tile.TileType];
}
