using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Reflection;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;
using Terraria.ObjectData;

namespace HotReload;

/// <summary>
/// Gives new monsters, items, projectiles, tiles, walls, buffs and dusts a temporary number while the game runs: that of a <see cref="Spares">spare</see>.
/// Worlds and players are safe, because tModLoader saves the names of a mod's content and not the numbers: after the next start the same things
/// have ordinary numbers. Only the table from numbers to names that belongs to an open world has to be corrected here.
/// </summary>
internal static class Slots
{
	private sealed record Kind(Type Base, string Loader, string List, int First, IdDictionary Search, Type[] Sets, string Prefix, string[] Others);

	private static readonly Kind[] Kinds =
	[
		new(typeof(ModNPC), "NPCLoader", "npcs", NPCID.Count, NPCID.Search, [typeof(NPCID.Sets)], "npc", ["townNPCCanSpawn", "slimeRainNPC"]),
		new(typeof(ModItem), "ItemLoader", "items", ItemID.Count, ItemID.Search, [typeof(ItemID.Sets), typeof(AmmoID.Sets)], "itemAnimations", []),
		new(typeof(ModProjectile), "ProjectileLoader", "projectiles", ProjectileID.Count, ProjectileID.Search, [typeof(ProjectileID.Sets)], "proj", []),
		new(typeof(ModTile), "TileLoader", "tiles", TileID.Count, TileID.Search, [typeof(TileID.Sets)], "tile", []),
		new(typeof(ModWall), "WallLoader", "walls", WallID.Count, WallID.Search, [typeof(WallID.Sets)], "wall", []),
		new(typeof(ModBuff), "BuffLoader", "buffs", BuffID.Count, BuffID.Search, [typeof(BuffID.Sets)], "buff", ["pvpBuff", "persistentBuff", "vanityPet", "lightPet", "meleeBuff", "debuff"]),
		new(typeof(ModDust), "DustLoader", "dusts", DustID.Count, DustID.Search, [], "dust", []),
	];

	private static Kind KindOf(object content) => Kinds.FirstOrDefault(k => k.Base.IsInstanceOfType(content));
	private static IList ListOf(Kind kind) => Hidden.Get<IList>(LoaderOf(kind), kind.List);
	private static Type LoaderOf(Kind kind) => Hidden.Type("Terraria.ModLoader." + kind.Loader);
	private static int NumberOf(ModType content) => content switch
	{
		ModNPC npc => npc.Type, ModItem item => item.Type, ModProjectile projectile => projectile.Type, ModBlockType block => block.Type, ModBuff buff => buff.Type, ModDust dust => dust.Type, _ => -1,
	};

	/// <summary>Brings new classes into the game. Classes that an earlier update added take the place of their former version.</summary>
	/// <returns>True when recipes have to be made again.</returns>
	public static bool Fill(Mod mod, IEnumerable<Type> types)
	{
		List<(ModType Content, ModType Former)> all = [];
		List<Type> wanted = types.ToList();
		if (wanted.Count == 0)
			return false;
		Rerun.WithKeysAndHeads(() => TakePlaces(mod, wanted, all), heads: wanted.Any(t => t.IsAssignableTo(typeof(ModNPC))));
		if (all.Count == 0)
			return false;

		foreach ((ModType content, ModType former) in all.Where(p => KindOf(p.Content) == null))
			Others.Add(content, former);
		SetUp(all.ConvertAll(p => p.Content));
		foreach ((ModType content, ModType former) in all.Where(p => p.Former != null))
			Living.Renew(content);
		return all.Any(p => p.Content is ModItem);
	}

	private static void TakePlaces(Mod mod, List<Type> types, List<(ModType Content, ModType Former)> all)
	{
		Hidden.Set(typeof(Mod), "loading", true, mod);
		try
		{
			// First all numbers, so that new things can mention each other.
			foreach (Type type in types.Where(t => !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null && AutoloadAttribute.GetValue(t).NeedsAutoloading).OrderBy(t => t.FullName, StringComparer.Ordinal))
			{
				ModType content = (ModType)Activator.CreateInstance(type);
				if (!content.IsLoadingEnabled(mod))
					continue;
				Hidden.Call(type, "ValidateType", content);
				Hidden.Set(typeof(ModType), "Mod", mod, content);
				Hidden.Call(type, "InitTemplateInstance", content);
				ModType former = mod.GetContent().OfType<ModType>().FirstOrDefault(c => c.GetType().FullName == type.FullName);
				if (former != null)
					Rerun.Unload(former);
				Rerun.Record(content, content.Load);
				if (KindOf(content) is { } kind)
					TakePlace(kind, content, former);
				Remember(mod, content, former);
				all.Add((content, former));
				if (content is ModNPC npc && type.GetCustomAttribute<AutoloadHead>() != null)
					mod.AddNPCHeadTexture(npc.Type, npc.HeadTexture);
				if (content is ModNPC boss && type.GetCustomAttribute<AutoloadBossHead>() != null)
					mod.AddBossHeadTexture(boss.BossHeadTexture, boss.Type);
			}
		}
		finally
		{
			Hidden.Set(typeof(Mod), "loading", false, mod);
		}
	}

	private static void TakePlace(Kind kind, ModType content, ModType former)
	{
		IList list = ListOf(kind);
		int number = former != null ? NumberOf(former) : FreeNumber(kind, list, content.FullName);
		list[number - kind.First] = content;
		switch (content)
		{
			case ModNPC npc:
				npc.NPC.type = number;
				break;
			case ModItem item:
				Hidden.Call(typeof(Item), "ResetStats", item.Item, number);
				Hidden.Set(typeof(Item), "ModItem", item, item.Item);
				item.OnCreated(new InitializationItemCreationContext());
				break;
			case ModProjectile projectile:
				projectile.Projectile.type = number;
				break;
			case ModBlockType block:
				Hidden.Set(typeof(ModBlockType), "Type", (ushort)number, block);
				break;
			case ModBuff buff:
				Hidden.Set(typeof(ModBuff), "Type", number, buff);
				break;
			case ModDust dust:
				Hidden.Set(typeof(ModDust), "Type", number, dust);
				Hidden.Set(typeof(ModDust), "Texture2D", string.IsNullOrEmpty(dust.Texture) ? TextureAssets.Dust : ModContent.Request<Texture2D>(dust.Texture), dust);
				break;
		}

		EnterName(kind.Base, content);
		if (kind.Search.ContainsId(number))
			kind.Search.Remove(number);
		if (content is ModDust)
			kind.Search.Add(content.FullName, number); // The others do this in SetupContent.
		Clean(kind, number);
	}

	/// <summary>ModContent.Find and similar functions look here.</summary>
	public static void EnterName(Type kind, ModType content)
	{
		Type lookup = typeof(ModTypeLookup<>).MakeGenericType(kind);
		Hidden.Get<IDictionary>(lookup, "dict")[content.FullName] = content;
		IDictionary byMod = Hidden.Get<IDictionary>(lookup, "tieredDict");
		if (!byMod.Contains(content.Mod.Name))
			byMod[content.Mod.Name] = Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), kind));
		((IDictionary)byMod[content.Mod.Name])[content.Name] = content;
	}

	/// <summary>Follows from the name, so that a server and its players choose the same number without a message.</summary>
	private static int FreeNumber(Kind kind, IList list, string name)
	{
		uint start = 2166136261;
		foreach (char letter in name)
			start = (start ^ letter) * 16777619;
		int first = kind.First + FirstSpare(list), places = Spares.Count - 1; // The last one is never used, see Clean.
		for (int i = 0; i < places; i++)
		{
			int number = first + (int)((start + i) % places);
			if (list[number - kind.First] is ModType { Mod: HotReload })
				return number;
		}
		throw new InvalidOperationException($"all {places} free places for {kind.Base.Name} are used");
	}

	private static int FirstSpare(IList list)
	{
		// All spares are neighbours, and the last one always stays.
		int last = list.Count - 1;
		while (list[last] is not ModType { Mod: HotReload })
			last--;
		return last - Spares.Count + 1;
	}

	/// <summary>Forgets what an earlier version has set for its number: everything becomes as it is for the spare that is never used.</summary>
	private static void Clean(Kind kind, int number)
	{
		IList list = ListOf(kind);
		int pattern = kind.First + FirstSpare(list) + Spares.Count - 1, count = kind.First + list.Count;
		const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		IEnumerable<FieldInfo> fields = kind.Sets.SelectMany(set => set.GetNestedTypes().Prepend(set)).SelectMany(set => set.GetFields(Static))
			.Concat(typeof(Main).GetFields(Static).Where(f => f.Name.StartsWith(kind.Prefix) || kind.Others.Contains(f.Name)));
		if (kind.Base == typeof(ModItem))
			fields = fields.Concat([typeof(Item).GetField("staff", Static), typeof(Item).GetField("claw", Static)]);
		foreach (object value in fields.Where(f => !f.IsLiteral && !typeof(Delegate).IsAssignableFrom(f.FieldType)).Select(f => f.GetValue(null)))
		{
			if (value is Array { Rank: 1 } array && array.Length == count)
			{
				object usual = array.GetValue(pattern);
				if (usual == null || usual is ValueType or string)
					array.SetValue(usual is IConvertible and not bool && Convert.ToInt64(usual) == pattern ? Convert.ChangeType(number, usual.GetType()) : usual, number);
			}
			else if (value is IDictionary table && table.GetType().GetGenericArguments() is [{ } key, _] && (key == typeof(int) || key == typeof(ushort)))
				table.Remove(Convert.ChangeType(number, key));
		}
		if (kind.Base != typeof(ModTile))
			return;
		Array.Clear(Main.tileMerge[number]);
		foreach (bool[] others in Main.tileMerge)
			others[number] = false;
		Hidden.Get<IList>(typeof(TileObjectData), "_data")[number] = null;
		Dictionary<(int, int), int> drops = Drops;
		foreach ((int, int) place in drops.Keys.Where(p => p.Item1 == number).ToList())
			drops.Remove(place);
	}

	private static Dictionary<(int, int), int> Drops => Hidden.Get<Dictionary<(int, int), int>>(typeof(TileLoader), "tileTypeAndTileStyleToItemType");

	private static void Remember(Mod mod, ModType content, ModType former)
	{
		Type cache = Hidden.Type("Terraria.ModLoader.ContentCache");
		object own = Hidden.Get<object>(typeof(Mod), "Content", mod);
		List<ILoadable> list = Hidden.Get<List<ILoadable>>(cache, "_content", own);
		if (former != null)
			list[list.IndexOf(former)] = content;
		else
			list.Add(content);
		Hidden.Get<IDictionary>(cache, "_cachedContent", own).Clear();
		Hidden.Get<IDictionary>(cache, "_cachedContentForAllMods").Clear();
		ContentInstance.Register(content);
	}

	/// <summary>The same steps in the same order as when tModLoader starts.</summary>
	private static void SetUp(List<ModType> all)
	{
		bool npcs = all.Any(c => c is ModNPC), items = all.Any(c => c is ModItem), projectiles = all.Any(c => c is ModProjectile), tiles = all.Any(c => c is ModTile);
		Type map = Hidden.Type("Terraria.ModLoader.MapLoader");
		// Until these tables are made again, the game asks everyone who changes monsters, items or projectiles whether this one concerns them.
		if (npcs)
			Hidden.Set(typeof(GlobalTypeLookups<GlobalNPC>), "Initialized", false);
		if (items)
			Hidden.Set(typeof(GlobalTypeLookups<GlobalItem>), "Initialized", false);
		if (projectiles)
			Hidden.Set(typeof(GlobalTypeLookups<GlobalProjectile>), "Initialized", false);
		Hidden.Set(map, "initialized", false);
		try
		{
			foreach (ModBlockType block in all.OfType<ModBlockType>())
				MapEntries(block).Remove(block.Type);
			WithOpenTileData(() => all.ForEach(c => c.SetupContent()));
		}
		finally
		{
			Hidden.Set(map, "initialized", true);
		}

		if (tiles)
			Hidden.Call(typeof(TileLoader), "PostSetupContent");
		if (items)
			Hidden.Call(typeof(ItemLoader), "FinishSetup");
		if (npcs)
			Hidden.Call(typeof(NPCLoader), "FinishSetup");
		if (projectiles)
			Hidden.Call(typeof(ProjectileLoader), "FinishSetup");
		if (all.Any(c => c is ModBuff))
			Hidden.Call(typeof(BuffLoader), "FinishSetup");
		foreach (ModType content in all)
			AddSamples(content);
		if (items || tiles)
			Hidden.Call(typeof(TileLoader), "FinishSetup");
	}

	/// <summary>The game locks the shapes of tiles after loading.</summary>
	public static void WithOpenTileData(Action action)
	{
		Hidden.Set(typeof(TileObjectData), "readOnlyData", false);
		try
		{
			action();
		}
		finally
		{
			Hidden.Set(typeof(TileObjectData), "readOnlyData", true);
		}
	}

	private static void AddSamples(ModType content)
	{
		switch (content)
		{
			case ModNPC { Type: int type }:
				NPC npc = new();
				npc.SetDefaults(type);
				ContentSamples.NpcsByNetId[type] = npc;
				Rename(ContentSamples.NpcPersistentIdsByNetIds, ContentSamples.NpcNetIdsByPersistentIds, type, content.FullName);
				ContentSamples.NpcBestiaryCreditIdsByNpcNetIds[type] = content.FullName;
				Hidden.Get<IDictionary>(typeof(ItemDropDatabase), "_entriesByNpcNetId", Main.ItemDropsDB).Remove(type);
				NPCLoader.ModifyNPCLoot(npc, New<NPCLoot>(type, Main.ItemDropsDB));
				break;
			case ModItem { Type: int type }:
				foreach ((int, int) place in Drops.Where(p => p.Value == type).Select(p => p.Key).ToList())
					Drops.Remove(place);
				Item item = new(type);
				ContentSamples.ItemsByType[type] = item;
				Rename(ContentSamples.ItemPersistentIdsByNetIds, ContentSamples.ItemNetIdsByPersistentIds, type, content.FullName);
				Hidden.Get<IDictionary>(typeof(ItemDropDatabase), "_entriesByItemId", Main.ItemDropsDB).Remove(type);
				ItemLoader.ModifyItemLoot(item, New<ItemLoot>(type, Main.ItemDropsDB));
				break;
			case ModProjectile { Type: int type }:
				Projectile projectile = new();
				projectile.SetDefaults(type);
				ContentSamples.ProjectilesByType[type] = projectile;
				break;
			case ModBlockType block:
				AddToMap(block);
				AddToOpenWorld(block);
				break;
		}
	}

	private static T New<T>(params object[] arguments) => (T)Activator.CreateInstance(typeof(T), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, arguments, null);

	private static void Rename(Dictionary<int, string> names, Dictionary<string, int> numbers, int number, string name)
	{
		if (names.TryGetValue(number, out string old))
			numbers.Remove(old);
		names[number] = name;
		numbers[name] = number;
	}

	/// <summary>The world is saved with this table: number -> mod and name.</summary>
	private static void AddToOpenWorld(ModBlockType block)
	{
		object table = Hidden.Get<object>(Hidden.Type("Terraria.ModLoader.IO.TileIO"), block is ModTile ? "Tiles" : "Walls");
		Array entries = Hidden.Get<Array>(table.GetType(), "entries", table);
		if (entries == null)
			return; // Not made yet.
		entries.SetValue(Hidden.Call(table.GetType(), "ConvertBlockToEntry", table, block), block.Type);
	}

	private static IDictionary MapEntries(ModBlockType block) => Hidden.Get<IDictionary>(Hidden.Type("Terraria.ModLoader.MapLoader"), block is ModTile ? "tileEntries" : "wallEntries");

	private static void AddToMap(ModBlockType block)
	{
		if (Main.dedServ)
			return;
		Type map = Hidden.Type("Terraria.ModLoader.MapLoader"), entry = Hidden.Type("Terraria.ModLoader.MapEntry");
		IList entries = MapEntries(block)[block.Type] as IList;
		IDictionary<ushort, ushort> owners = Hidden.Get<IDictionary<ushort, ushort>>(map, block is ModTile ? "entryToTile" : "entryToWall");
		int first = owners.Where(p => p.Value == block.Type).Min(p => p.Key);
		if (entries?.Count > SpareTile.MapEntries)
			throw new NotSupportedException($"{block.FullName} has more than {SpareTile.MapEntries} map entries");
		(block is ModTile ? MapHelper.tileLookup : MapHelper.wallLookup)[block.Type] = (ushort)(entries == null ? 0 : first);
		for (int i = 0; i < (entries?.Count ?? 0); i++)
		{
			Hidden.Get<Color[]>(typeof(MapHelper), "colorLookup")[first + i] = Hidden.Get<Color>(entry, "color", entries[i]);
			Lang._mapLegendCache[first + i] = Hidden.Get<LocalizedText>(entry, "name", entries[i]);
			Hidden.Get<IDictionary>(map, "nameFuncs")[(ushort)(first + i)] = Hidden.Get<object>(entry, "getName", entries[i]);
		}
	}
}
