using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ActionKit.Game;

/// <summary>Remembers which tiles players have put into the world, so that monsters leave them alone. Saved with the world.</summary>
public sealed class Built : ModSystem
{
	private static readonly HashSet<int> tiles = new();

	public static int Count => tiles.Count;

	private static int NumberOf(int x, int y) => y * Main.maxTilesX + x;

	public static bool IsFromPlayer(int x, int y) => tiles.Contains(NumberOf(x, y));

	/// <summary>For whoever builds by code, and wants it to be safe. Only where the world is calculated.</summary>
	public static void Note(int x, int y) => tiles.Add(NumberOf(x, y));
	public static void Forget(int x, int y) => tiles.Remove(NumberOf(x, y));

	public override void ClearWorld() => tiles.Clear();

	public override void SaveWorldData(TagCompound tag)
	{
		if (tiles.Count == 0)
			return;
		var sorted = new List<int>(tiles);
		sorted.Sort();
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
		int last = 0;
		foreach (int number in sorted) // Neighbours take one byte each.
		{
			writer.Write7BitEncodedInt(number - last);
			last = number;
		}
		writer.Flush();
		(tag["width"], tag["built"]) = (Main.maxTilesX, bytes.ToArray());
	}

	public override void LoadWorldData(TagCompound tag)
	{
		tiles.Clear();
		if (tag.GetInt("width") != Main.maxTilesX)
			return;
		using var reader = new BinaryReader(new MemoryStream(tag.GetByteArray("built")));
		for (int number = 0; reader.BaseStream.Position < reader.BaseStream.Length;)
			tiles.Add(number += reader.Read7BitEncodedInt());
	}

	private sealed class Watch : GlobalTile
	{
		public override void PlaceInWorld(int i, int j, int type, Item item) // The game tells only the computer of that player.
		{
			if (Main.netMode == NetmodeID.MultiplayerClient)
				Packets.SendBuilt(i, j);
			else
				Note(i, j);
		}

		public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
		{
			if (!fail && !effectOnly && tiles.Count > 0 && !WorldGen.gen)
				Forget(i, j);
		}
	}
}
