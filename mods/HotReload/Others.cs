using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Tile_Entities;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;

namespace HotReload;

/// <summary>New systems, player classes and commands. They have no numbers, but tModLoader keeps lists of them and of what they override.</summary>
internal static class Others
{
	public static void Add(ModType content, ModType former)
	{
		switch (content)
		{
			case ModSystem system:
				AddSystem(system, (ModSystem)former);
				break;
			case ModPlayer player:
				AddPlayer(player, (ModPlayer)former);
				break;
			case ModCommand command:
				IDictionary<string, List<ModCommand>> commands = Hidden.Get<IDictionary<string, List<ModCommand>>>(typeof(CommandLoader), "Commands");
				foreach (List<ModCommand> list in commands.Values)
					list.Remove((ModCommand)former);
				Hidden.Call(typeof(CommandLoader), "Add", null, command);
				break;
			default:
				throw new NotSupportedException(content.FullName);
		}
	}

	private static List<ModSystem> Systems => Hidden.Get<List<ModSystem>>(typeof(SystemLoader), "Systems");
	private static List<ModPlayer> Players => Hidden.Get<List<ModPlayer>>(typeof(PlayerLoader), "players");

	private static void AddSystem(ModSystem system, ModSystem former)
	{
		if (former == null)
			Hidden.Call(typeof(SystemLoader), "Add", null, system);
		else
		{
			List<ModSystem> own = Hidden.Get<Dictionary<Mod, List<ModSystem>>>(typeof(SystemLoader), "SystemsByMod")[system.Mod];
			Systems[Systems.IndexOf(former)] = system;
			own[own.IndexOf(former)] = system;
		}
		Hidden.Call(typeof(SystemLoader), "RebuildHooks");
		system.OnModLoad();
		system.PostSetupContent();
		if (former != null)
			Living.CopyValues(former, system);
		else if (!Main.gameMenu)
		{
			system.ClearWorld();
			system.OnWorldLoad();
		}
	}

	private static void AddPlayer(ModPlayer content, ModPlayer former)
	{
		if (former == null)
			Hidden.Call(typeof(PlayerLoader), "Add", null, content);
		else
		{
			Hidden.Set(typeof(ModPlayer), "Index", former.Index, content);
			Players[former.Index] = content;
		}
		foreach (Player player in AllPlayers())
		{
			ModPlayer[] parts = Hidden.Get<ModPlayer[]>(typeof(Player), "modPlayers", player);
			if (parts.Length <= content.Index)
				Array.Resize(ref parts, content.Index + 1);
			ModPlayer old = parts[content.Index];
			parts[content.Index] = content.NewInstance(player);
			Hidden.Set(typeof(Player), "modPlayers", parts, player);
			parts[content.Index].Initialize();
			if (old != null)
				Living.CopyValues(old, parts[content.Index]);
		}
		Hidden.Call(typeof(PlayerLoader), "ResizeArrays");
	}

	private static IEnumerable<Player> AllPlayers()
	{
		IEnumerable<Player> dolls = TileEntity.ByID.Values.OfType<TEDisplayDoll>().Select(d => Hidden.Get<Player>(typeof(TEDisplayDoll), "_dollPlayer", d));
		return Main.player.Append(Main.clientPlayer).Append(Main.dresserInterfaceDummy).Concat(Main.PlayerList.Select(p => p.Player)).Concat(dolls)
			.Where(p => p != null && Hidden.Get<ModPlayer[]>(typeof(Player), "modPlayers", p) != null).Distinct();
	}

	/// <summary>tModLoader notes at its start which classes override what. Overrides that came later are added to these notes.</summary>
	public static void UpdateNotes(IReadOnlyCollection<(Type Owner, MethodInfo Method)> overrides)
	{
		Hidden.Call(typeof(SystemLoader), "RebuildHooks");
		Hidden.Call(typeof(PlayerLoader), "ResizeArrays");
		foreach (Type loader in new[] { typeof(NPCLoader), typeof(ItemLoader), typeof(ProjectileLoader) })
			Hidden.Call(loader, "UpdateHookLists");
		foreach ((Type owner, MethodInfo method) in overrides)
		{
			if (owner.IsAssignableTo(typeof(ModSystem)))
				Note(typeof(SystemLoader), owner, method, Systems);
			else if (owner.IsAssignableTo(typeof(ModPlayer)))
				Note(typeof(PlayerLoader), owner, method, Players);
			else if (owner.IsAssignableTo(typeof(GlobalNPC)))
				NoteGlobal<GlobalNPC>(typeof(NPCLoader), owner, method);
			else if (owner.IsAssignableTo(typeof(GlobalItem)))
				NoteGlobal<GlobalItem>(typeof(ItemLoader), owner, method);
			else if (owner.IsAssignableTo(typeof(GlobalProjectile)))
				NoteGlobal<GlobalProjectile>(typeof(ProjectileLoader), owner, method);
		}
	}

	private static IEnumerable<object> NotesFor(Type loader, MethodInfo method)
	{
		MethodInfo first = method.GetBaseDefinition();
		IEnumerable<object> notes = Hidden.Get<IEnumerable>(loader, "hooks").Cast<object>();
		if (loader != typeof(SystemLoader))
			notes = notes.Concat(Hidden.Get<IEnumerable>(loader, "modHooks").Cast<object>());
		return notes.Where(n => Hidden.Get<MethodInfo>(n.GetType(), "Method", n) is { } known && known.MetadataToken == first.MetadataToken && known.Module == first.Module);
	}

	private static void Note<T>(Type loader, Type owner, MethodInfo method, List<T> all) where T : class
	{
		foreach (object note in NotesFor(loader, method))
		{
			int[] places = Enumerable.Range(0, all.Count).Where(owner.IsInstanceOfTypeAt(all)).Union(Hidden.Get<int[]>(note.GetType(), "indices", note)).Order().ToArray();
			Hidden.Set(note.GetType(), "indices", places, note);
			Hidden.Set(note.GetType(), "defaultInstances", places.Select(i => all[i]).ToArray(), note);
		}
	}

	private static Func<int, bool> IsInstanceOfTypeAt<T>(this Type owner, List<T> all) => i => owner.IsInstanceOfType(all[i]);

	private static void NoteGlobal<T>(Type loader, Type owner, MethodInfo method) where T : GlobalType<T>
	{
		foreach (object note in NotesFor(loader, method))
		{
			T[] known = Hidden.Get<T[]>(note.GetType(), "hookGlobals", note);
			T[] all = GlobalList<T>.Globals.Where(g => owner.IsInstanceOfType(g) || known.Contains(g)).ToArray();
			Hidden.Set(note.GetType(), "hookGlobals", all, note);
			Hidden.Set(note.GetType(), "hookGlobalsByType", GlobalTypeLookups<T>.BuildPerTypeGlobalLists(all), note);
		}
	}
}
