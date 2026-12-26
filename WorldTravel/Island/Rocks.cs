using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Island;

/// <summary>All rock materials of the island. Each one is a block, its item and a background wall.</summary>
public sealed class Rocks : ILoadable
{
	public static readonly RockBlock
		Jade = new("Jade", new Color(60, 125, 115), new Vector3(0.09f, 0.36f, 0.3f), DustID.GreenMoss, 0, 4),
		Reef = new("Reef", new Color(165, 90, 140), new Vector3(0.48f, 0.24f, 0.36f), DustID.PinkTorch, 0, 5),
		Abyss = new("Abyss", new Color(45, 60, 125), new Vector3(0.07f, 0.24f, 0.38f), DustID.BlueMoss, 0, 7),
		Temple = new("Temple", new Color(75, 125, 145), Vector3.Zero, DustID.Stone, 65, -1);

	public static readonly RockBlock[] All = { Jade, Reef, Abyss, Temple };

	// The game's own blocks that touch the island's rock without a border.
	private static readonly int[] Neighbours = { TileID.Dirt, TileID.Grass, TileID.Sand, TileID.HardenedSand, TileID.Gold, TileID.Silver, TileID.Iron };

	public void Load(Mod mod)
	{
		foreach (RockBlock rock in All)
		{
			mod.AddContent(rock);
			mod.AddContent(new RockItem(rock));
			mod.AddContent(rock.Wall);
		}
	}

	public void Unload()
	{
	}

	internal static void MergeAll(int type)
	{
		foreach (RockBlock other in All)
			Merge(type, other.Type);
		foreach (int other in Neighbours)
			Merge(type, other);
	}

	private static void Merge(int a, int b)
	{
		if (a != b)
			Main.tileMerge[a][b] = Main.tileMerge[b][a] = true;
	}
}

/// <summary>A block whose texture continues over many blocks instead of repeating in each one.</summary>
[Autoload(false)]
public class RockBlock : ModTile
{
	private const int Phases = 12, SheetWidth = 13 * 18, SheetHeight = 5 * 18;
	private const int Fossils = 4, FindSize = 32, FindChance = 34;

	private static Asset<Texture2D> buried;

	private readonly string name;
	private readonly Color mapColor;
	private readonly Vector3 edgeGlow;
	private readonly int dust, pick, gem;

	public readonly RockWall Wall;

	/// <param name="edgeGlow">Light of the plants that grow on top of this rock.</param>
	/// <param name="gem">Place of its gem in the picture of buried things, or -1 when nothing is buried in it.</param>
	public RockBlock(string name, Color mapColor, Vector3 edgeGlow, int dust, int pick, int gem)
	{
		this.name = name;
		this.mapColor = mapColor;
		this.edgeGlow = edgeGlow;
		this.dust = dust;
		this.pick = pick;
		this.gem = gem;
		Wall = new RockWall(name, mapColor, dust);
	}

	public override string Name => name + "Block";
	public override string Texture => "WorldTravel/Island/Art/" + Name;

	public override void SetStaticDefaults()
	{
		Main.tileSolid[Type] = true;
		Main.tileBlockLight[Type] = true;
		Main.tileLighted[Type] = edgeGlow != Vector3.Zero || gem >= 0;
		Rocks.MergeAll(Type);
		DustType = dust;
		HitSound = SoundID.Tink;
		MinPick = pick;
		AddMapEntry(mapColor);
		RegisterItemDrop(Mod.Find<ModItem>(name + "Item").Type);
		if (!Main.dedServ)
			buried = ModContent.Request<Texture2D>("WorldTravel/Island/Art/Buried");
	}

	public override void AnimateIndividualTile(int type, int i, int j, ref int frameXOffset, ref int frameYOffset)
	{
		frameXOffset = i % Phases * SheetWidth;
		frameYOffset = j % Phases * SheetHeight;
	}

	public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
	{
		Tile above = Main.tile[i, j - 1];
		Vector3 light = Vector3.Zero;
		if (!above.HasTile || !Main.tileSolid[above.TileType])
			light = above.WallType > WallID.None || above.LiquidAmount > 0 ? edgeGlow : Vector3.Zero;
		else if (Find(i, j) >= Fossils)
			light = edgeGlow * 1.6f;
		(r, g, b) = (light.X, light.Y, light.Z);
	}

	public override void PostDraw(int i, int j, SpriteBatch spriteBatch)
	{
		int find = Find(i, j);
		if (find < 0 || !IsInside(i & ~1, j & ~1))
			return;

		Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
		var source = new Rectangle(find * FindSize + (i & 1) * 16, (j & 1) * 16, 16, 16);
		Color light = Lighting.GetColor(i, j);
		if (find >= Fossils)
			light = Color.Lerp(light, Color.White, 0.35f);
		spriteBatch.Draw(buried.Value, new Vector2(i * 16, j * 16) - Main.screenPosition.Floor() + offset, source, light);
	}

	/// <summary>What is buried here, always the same for a place. Nothing is saved or sent for it. -1 is nothing.</summary>
	private int Find(int i, int j)
	{
		if (gem < 0)
			return -1;
		uint hash = (uint)(i >> 1) * 374761393u + (uint)(j >> 1) * 668265263u;
		hash = (hash ^ (hash >> 13)) * 1274126177u;
		hash ^= hash >> 16;
		if (hash % FindChance != 0)
			return -1;
		uint kind = hash / FindChance % 8;
		if (kind < Fossils - 1)
			return (int)kind;
		return this == Rocks.Reef && kind % 2 == 0 ? gem + 1 : gem;
	}

	private bool IsInside(int left, int top)
	{
		for (int i = left - 1; i <= left + 2; i++)
		{
			for (int j = top - 1; j <= top + 2; j++)
			{
				Tile tile = Main.tile[i, j];
				if (!tile.HasTile || tile.TileType != Type)
					return false;
			}
		}
		return true;
	}
}

[Autoload(false)]
public class RockWall : ModWall
{
	private const int PatternSize = 192;

	private readonly string name;
	private readonly Color mapColor;
	private readonly int dust;

	public RockWall(string name, Color mapColor, int dust)
	{
		this.name = name;
		this.mapColor = mapColor;
		this.dust = dust;
	}

	public override string Name => name + "Wall";
	public override string Texture => "WorldTravel/Island/Art/" + Name;

	public override void SetStaticDefaults()
	{
		DustType = dust;
		AddMapEntry(Color.Lerp(mapColor, Color.Black, 0.6f));
	}

	public override bool PreDraw(int i, int j, SpriteBatch spriteBatch)
	{
		Lighting.GetCornerColors(i, j, out VertexColors colors);
		Vector2 offset = Main.drawToScreen ? Vector2.Zero : new Vector2(Main.offScreenRange);
		var source = new Rectangle(i * 16 % PatternSize, j * 16 % PatternSize, 16, 16);
		Main.tileBatch.Draw(Terraria.GameContent.TextureAssets.Wall[Type].Value, new Vector2(i * 16, j * 16) - Main.screenPosition.Floor() + offset, source, colors, Vector2.Zero, 1f, SpriteEffects.None);
		return false;
	}
}

[Autoload(false)]
public class RockItem : ModItem
{
	private readonly RockBlock rock;

	public RockItem(RockBlock rock) => this.rock = rock;

	protected override bool CloneNewInstances => true;
	public override string Name => rock.Name.Replace("Block", "Item");
	public override string Texture => "WorldTravel/Island/Art/" + Name;

	public override void SetStaticDefaults() => Item.ResearchUnlockCount = 100;

	public override void SetDefaults() => Item.DefaultToPlaceableTile(rock.Type);
}
