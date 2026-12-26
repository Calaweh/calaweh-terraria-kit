using System;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.IO;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace BigWorld;

/// <summary>
/// Sets the size of new worlds, and grows every size-dependent buffer before a world is generated, loaded or joined.
/// </summary>
public class BigWorldSystem : ModSystem
{
	private const int VanillaWidth = 8400;
	private const int VanillaHeight = 2400;

	// Main.checkMap makes the last column / row of map textures only this large.
	private const int LastMapColumnWidth = 400;
	private const int LastMapRowHeight = 600;

	private const int TempleRoomCapacity = 1000;

	public override void Load()
	{
		On_WorldGen.CreateNewWorld += ResizeNewWorld;
		On_WorldFile.LoadWorld += ResizeAutoCreatedWorld;
		On_WorldGen.clearWorld += GrowBuffersFirst;
		IL_WorldGen.makeTemple += EnlargeTempleRooms;
	}

	private static Task ResizeNewWorld(On_WorldGen.orig_CreateNewWorld orig, GenerationProgress progress)
	{
		UseConfiguredSize();
		return orig(progress);
	}

	// A server started with "autocreate" generates its missing world inside LoadWorld, without CreateNewWorld.
	private static void ResizeAutoCreatedWorld(On_WorldFile.orig_LoadWorld orig, bool loadFromCloud)
	{
		if (Main.autoGen && !FileUtilities.Exists(Main.worldPathName, loadFromCloud))
			UseConfiguredSize();

		orig(loadFromCloud);
	}

	private static void UseConfiguredSize()
	{
		var config = ModContent.GetInstance<BigWorldConfig>();
		if (config.ReplaceLargeWorld && Main.maxTilesX == VanillaWidth)
		{
			// The config file can be edited by hand, so enforce the limits here too.
			Main.maxTilesX = Math.Clamp(config.WorldWidth, 8400, 16800) / 200 * 200;
			Main.maxTilesY = Math.Clamp(config.WorldHeight, 2400, 3450) / 150 * 150;
			WorldGen.setWorldSize();
			Main.ActiveWorldFileData.SetWorldSize(Main.maxTilesX, Main.maxTilesY);
		}
	}

	private static void GrowBuffersFirst(On_WorldGen.orig_clearWorld orig)
	{
		// Loading a file or joining a server sets maxTiles but not the world bounds derived from it.
		WorldGen.setWorldSize();
		GrowTiles();
		if (!Main.dedServ)
			GrowMap();
		else
			GrowClientSections();
		GrowGenVars();

		orig();
	}

	private static void GrowTiles()
	{
		int width = Math.Max(Main.tile.Width, Main.maxTilesX + 1);
		int height = Math.Max(Main.tile.Height, Main.maxTilesY + 1);
		if (width == Main.tile.Width && height == Main.tile.Height)
			return;

		// The constructor is internal. It also reallocates the tile data of every mod.
		Main.tile = (Tilemap)Activator.CreateInstance(
			typeof(Tilemap), BindingFlags.Instance | BindingFlags.NonPublic, null,
			new object[] { (ushort)width, (ushort)height }, null);
	}

	private static void GrowMap()
	{
		if (Main.Map.MaxWidth < Main.maxTilesX || Main.Map.MaxHeight < Main.maxTilesY)
		{
			Main.Map = new WorldMap(
				Math.Max(Main.Map.MaxWidth, Main.maxTilesX + 1),
				Math.Max(Main.Map.MaxHeight, Main.maxTilesY + 1));
		}

		int columns = Math.Max(Main.mapTargetX, TextureCount(Main.maxTilesX, Main.textureMaxWidth, LastMapColumnWidth));
		int rows = Math.Max(Main.mapTargetY, TextureCount(Main.maxTilesY, Main.textureMaxHeight, LastMapRowHeight));
		if (columns == Main.mapTargetX && rows == Main.mapTargetY)
			return;

		// Main.checkMap creates the textures on the main thread when they are first needed.
		RenderTarget2D[,] old = Main.instance.mapTarget;
		Main.instance.mapTarget = new RenderTarget2D[columns, rows];
		Main.initMap = new bool[columns, rows];
		Main.mapWasContentLost = new bool[columns, rows];
		Main.mapTargetX = columns;
		Main.mapTargetY = rows;

		Main.QueueMainThreadAction(() =>
		{
			foreach (RenderTarget2D target in old)
				target?.Dispose();
		});
	}

	private static int TextureCount(int tiles, int textureSize, int lastTextureSize)
		=> (tiles - lastTextureSize + textureSize - 1) / textureSize + 1;

	private static void GrowClientSections()
	{
		int width = Main.maxTilesX / 200 + 1;
		int height = Main.maxTilesY / 150 + 1;
		foreach (RemoteClient client in Netplay.Clients)
		{
			if (client == null || (client.TileSections.GetLength(0) >= width && client.TileSections.GetLength(1) >= height))
				continue;

			client.TileSections = new bool[width, height];
		}
	}

	private static void GrowGenVars()
	{
		// Vanilla lengths are sized for a Large world; scale them with the area.
		double area = (double)Main.maxTilesX * Main.maxTilesY / (VanillaWidth * VanillaHeight);
		if (area <= 1)
			return;

		int factor = (int)Math.Ceiling(area) + 1;

		Grow(ref GenVars.floatingIslandHouseX, 30 * factor);
		Grow(ref GenVars.floatingIslandHouseY, 30 * factor);
		Grow(ref GenVars.floatingIslandStyle, 30 * factor);
		Grow(ref GenVars.skyLake, 30 * factor);
		Grow(ref GenVars.mCaveX, 30 * factor);
		Grow(ref GenVars.mCaveY, 30 * factor);
		Grow(ref GenVars.larvaX, 100 * factor);
		Grow(ref GenVars.larvaY, 100 * factor);
		Grow(ref GenVars.JChestX, 100 * factor);
		Grow(ref GenVars.JChestY, 100 * factor);
		Grow(ref GenVars.dRoomX, 100 * factor);
		Grow(ref GenVars.dRoomY, 100 * factor);
		Grow(ref GenVars.dRoomSize, 100 * factor);
		Grow(ref GenVars.dRoomTreasure, 100 * factor);
		Grow(ref GenVars.dRoomL, 100 * factor);
		Grow(ref GenVars.dRoomR, 100 * factor);
		Grow(ref GenVars.dRoomT, 100 * factor);
		Grow(ref GenVars.dRoomB, 100 * factor);
		Grow(ref GenVars.DDoorX, 500 * factor);
		Grow(ref GenVars.DDoorY, 500 * factor);
		Grow(ref GenVars.DDoorPos, 500 * factor);
		Grow(ref GenVars.dungeonPlatformX, 500 * factor);
		Grow(ref GenVars.dungeonPlatformY, 500 * factor);
	}

	private static void Grow<T>(ref T[] array, int length)
	{
		if (array.Length < length)
			Array.Resize(ref array, length);
	}

	// makeTemple starts with "new Rectangle[100]", but the room count scales with world width.
	private static void EnlargeTempleRooms(ILContext il)
	{
		var c = new ILCursor(il);
		if (!c.TryGotoNext(MoveType.After, i => i.MatchLdcI4(100), i => i.MatchNewarr<Microsoft.Xna.Framework.Rectangle>()))
		{
			ModContent.GetInstance<BigWorld>().Logger.Warn("makeTemple room array not found; very wide worlds may fail to generate.");
			return;
		}

		c.Index--;
		c.Emit(OpCodes.Pop);
		c.Emit(OpCodes.Ldc_I4, TempleRoomCapacity);
	}
}
