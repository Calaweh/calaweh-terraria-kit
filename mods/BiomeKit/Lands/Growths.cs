using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ActionKit.Game;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace BiomeKit.Lands;

/// <summary>The land that one biome has taken with its <see cref="Spread"/>, and what was there before.</summary>
public sealed class Growth
{
	private const int Tries = 12; // For one tile.
	private const int AtOnce = 20; // Tiles in one update.

	private readonly Dictionary<int, (int Place, ushort Before)> tiles = new();
	private readonly List<int> order = new(); // The same tiles, to choose one by chance.
	private float due;

	internal Growth(Biome biome) => Biome = biome;

	public Biome Biome { get; }

	/// <summary>Tiles that it has now.</summary>
	public int Count => tiles.Count;

	/// <summary>Whether it is going back at the moment.</summary>
	public bool IsFading { get; private set; }

	private static int NumberOf(int x, int y) => y * Main.maxTilesX + x;
	private static (int X, int Y) At(int number) => (number % Main.maxTilesX, number / Main.maxTilesX);

	/// <summary>Turns one tile, if the rules and the limit allow it.</summary>
	internal bool Take(int x, int y)
	{
		Spread spread = Biome.Spread;
		if (tiles.Count >= spread.Most || !WorldGen.InWorld(x, y, 10) || Main.tile[x, y] is not { HasTile: true } tile || !spread.Turns.TryGetValue(tile.TileType, out int next) || tiles.ContainsKey(NumberOf(x, y)))
			return false;
		if (!spread.TouchesBuildings && (Built.IsFromPlayer(x, y) || Main.wallHouse[tile.WallType]) || !spread.EntersPlaces && Grounds.IsKept(x, y) || spread.Where?.Invoke(x, y) == false)
			return false;
		Note(NumberOf(x, y), tile.TileType);
		Turn(x, y, next);
		return true;
	}

	private static void Turn(int x, int y, int type)
	{
		Main.tile[x, y].TileType = (ushort)type;
		if (WorldGen.gen)
			return;
		WorldGen.SquareTileFrame(x, y);
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendTileSquare(-1, x, y);
	}

	private void Note(int number, ushort before)
	{
		tiles[number] = (order.Count, before);
		order.Add(number);
	}

	/// <summary>The tile is not ours any more.</summary>
	internal void Forget(int x, int y)
	{
		if (!tiles.Remove(NumberOf(x, y), out (int Place, ushort) gone))
			return;
		int last = order[^1];
		order[gone.Place] = last;
		order.RemoveAt(order.Count - 1);
		if (gone.Place < order.Count)
			tiles[last] = (gone.Place, tiles[last].Before);
	}

	/// <summary>The first tiles, as near to the middle as possible.</summary>
	internal void Begin(Rectangle area)
	{
		Point middle = area.Center;
		int wanted = Math.Min(20, Biome.Spread.Most), got = 0;
		for (int far = 0; far <= Math.Max(area.Width, area.Height) / 2 && got < wanted; far++)
		{
			for (int x = middle.X - far; x <= middle.X + far; x++)
			{
				for (int y = middle.Y - far; y <= middle.Y + far && got < wanted; y++)
				{
					if (Math.Max(Math.Abs(x - middle.X), Math.Abs(y - middle.Y)) == far && area.Contains(x, y) && Take(x, y))
						got++;
				}
			}
		}
	}

	/// <summary>Lets time pass.</summary>
	internal void Pass(float minutes)
	{
		Spread spread = Biome.Spread;
		bool mayGrow = spread.While?.Invoke() != false && (Biome.Origin?.When is not Arrival.Meanwhile during || during.Condition());
		IsFading = !mayGrow && spread.FadesPerMinute > 0;
		if (tiles.Count == 0 || !mayGrow && !IsFading || mayGrow && tiles.Count >= spread.Most)
		{
			due = 0;
			return;
		}
		due = Math.Min(due + minutes * (mayGrow ? spread.PerMinute : spread.FadesPerMinute), AtOnce);
		for (; due >= 1 && tiles.Count > 0; due--)
		{
			if (mayGrow)
				Grow(spread);
			else
				Fade();
		}
	}

	private void Grow(Spread spread)
	{
		int far = spread.Reach + 1;
		for (int i = 0; i < Tries; i++)
		{
			(int x, int y) = At(order[Main.rand.Next(order.Count)]);
			if (Take(x + Main.rand.Next(-far, far + 1), y + Main.rand.Next(-far, far + 1)))
				return;
		}
	}

	private void Fade()
	{
		int number = order[Main.rand.Next(order.Count)];
		(int x, int y) = At(number);
		(_, ushort before) = tiles[number];
		Forget(x, y);
		if (Main.tile[x, y] is { HasTile: true } tile && Biome.Spread.Turns.Values.Contains(tile.TileType))
			Turn(x, y, before);
	}

	// Numbers of tiles from mods change when the list of mods changes, so their names are saved.

	internal TagCompound Save()
	{
		var names = new List<string>();
		int[] sorted = order.ToArray();
		Array.Sort(sorted);
		using var bytes = new MemoryStream();
		using var writer = new BinaryWriter(bytes);
		int last = 0;
		foreach (int number in sorted)
		{
			ushort before = tiles[number].Before;
			string name = before < TileID.Count ? before.ToString() : TileLoader.GetTile(before).FullName;
			int place = names.IndexOf(name);
			if (place < 0)
			{
				place = names.Count;
				names.Add(name);
			}
			writer.Write7BitEncodedInt(number - last);
			writer.Write7BitEncodedInt(place);
			last = number;
		}
		writer.Flush();
		return new TagCompound { ["biome"] = Biome.Key, ["width"] = Main.maxTilesX, ["names"] = names, ["tiles"] = bytes.ToArray() };
	}

	internal void Load(TagCompound tag)
	{
		if (tag.GetInt("width") != Main.maxTilesX)
			return;
		int[] types = tag.GetList<string>("names").Select(name => ushort.TryParse(name, out ushort type) ? type : ModContent.TryFind(name, out ModTile tile) ? tile.Type : (int)TileID.Dirt).ToArray();
		using var reader = new BinaryReader(new MemoryStream(tag.GetByteArray("tiles")));
		for (int number = 0; reader.BaseStream.Position < reader.BaseStream.Length;)
		{
			number += reader.Read7BitEncodedInt();
			int place = reader.Read7BitEncodedInt();
			if (number >= 0 && number < Main.maxTilesX * Main.maxTilesY && place >= 0 && place < types.Length)
				Note(number, (ushort)types[place]);
		}
	}
}

/// <summary>Lets all biomes with a <see cref="Spread"/> grow and fade. Costs nothing when there is none. Only where the world is calculated.</summary>
public sealed class Growths : ModSystem
{
	private const int Pace = 6;

	private static readonly Dictionary<Biome, Growth> all = new();
	private static readonly List<TagCompound> strangers = new(); // Of mods that are missing now.

	/// <summary>Null for a biome that does not spread.</summary>
	public static Growth Of(Biome biome)
	{
		if (biome?.Spread == null)
			return null;
		if (!all.TryGetValue(biome, out Growth growth))
			all[biome] = growth = new Growth(biome);
		return growth;
	}

	public override void PostUpdateWorld()
	{
		if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % Pace != 0)
			return;
		foreach (Growth growth in all.Values)
			growth.Pass(Pace / 3600f);
	}

	public override void ClearWorld()
	{
		all.Clear();
		strangers.Clear();
	}

	public override void SaveWorldData(TagCompound tag)
	{
		List<TagCompound> saved = all.Values.Where(growth => growth.Count > 0).Select(growth => growth.Save()).Concat(strangers).ToList();
		if (saved.Count > 0)
			tag["spread"] = saved;
	}

	public override void LoadWorldData(TagCompound tag)
	{
		foreach (TagCompound one in tag.GetList<TagCompound>("spread"))
		{
			if (Of(BiomeContent.Find<Biome>(one.GetString("biome"))) is Growth growth)
				growth.Load(one);
			else
				strangers.Add(one);
		}
	}

	public override void Unload() => ClearWorld();

	private sealed class Watch : GlobalTile
	{
		public override void KillTile(int i, int j, int type, ref bool fail, ref bool effectOnly, ref bool noItem)
		{
			if (fail || effectOnly || WorldGen.gen)
				return;
			foreach (Growth growth in all.Values)
				growth.Forget(i, j);
		}
	}
}
