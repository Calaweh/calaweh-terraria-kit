using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.RuntimeDetour;
using MonoMod.RuntimeDetour.HookGen;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Graphics.Renderers;
using Terraria.ID;
using Terraria.ModLoader;

namespace HotReload;

/// <summary>
/// Lets classes of a running mod load again: their old Unload runs, what they changed in the game's own methods is undone, and then the
/// new Load, OnModLoad and PostSetupContent run. When something fails, the caller brings back the old code and it loads once more.
/// </summary>
internal static class Rerun
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

	// Changes of game methods by those that were loaded while the game ran. For all others the code itself tells which are theirs.
	private static readonly Dictionary<object, List<DetourBase>> made = [];

	private static IEnumerable<DetourBase> Detours => Hidden.Get<IDictionary>(typeof(MonoModHooks), "assemblyDetours").Values.Cast<object>()
		.SelectMany(list => Hidden.Get<List<DetourInfo>>(list.GetType(), "detours", list).Cast<DetourBase>().Concat(Hidden.Get<List<ILHookInfo>>(list.GetType(), "ilHooks", list))).ToList();

	private static MethodBase HandlerOf(DetourBase detour) => detour is ILHookInfo change ? change.ManipulatorMethod : ((DetourInfo)detour).Entry;

	private static (Module, int) IdOf(MethodBase method) => (method.Module, method.MetadataToken);

	/// <summary>Remembers which game methods this changes.</summary>
	public static void Record(object content, Action load)
	{
		HashSet<DetourBase> before = [.. Detours];
		try
		{
			load();
		}
		finally
		{
			if (!made.TryGetValue(content, out List<DetourBase> own))
				made[content] = own = [];
			own.AddRange(Detours.Where(d => !before.Contains(d)));
		}
	}

	private static void Undo(IEnumerable<DetourBase> detours)
	{
		HashSet<(Module, int)> handlers = [];
		foreach (DetourBase detour in detours.Reverse())
		{
			if (detour.IsApplied)
				detour.Undo();
			handlers.Add(IdOf(HandlerOf(detour)));
		}
		// A change that is still in one of these tables would be refused the next time.
		IDictionary[] tables = [Hidden.Get<IDictionary>(typeof(MonoModHooks), "_hookCache"), Hidden.Get<IDictionary>(typeof(HookEndpointManager), "Hooks"), Hidden.Get<IDictionary>(typeof(HookEndpointManager), "ILHooks")];
		foreach (IDictionary table in tables)
		{
			foreach (object key in table.Keys.Cast<object>().Where(k => handlers.Contains(IdOf(((ValueTuple<MethodBase, Delegate>)k).Item2.Method))).ToList())
				table.Remove(key);
		}
	}

	/// <summary>For a class that was added while the game ran.</summary>
	public static void Unload(ILoadable content)
	{
		(content as ModSystem)?.OnModUnload();
		content.Unload();
		if (made.Remove(content, out List<DetourBase> own))
			Undo(own);
	}

	/// <summary>tModLoader does not know that these belong to a mod.</summary>
	public static void UndoAll()
	{
		foreach (List<DetourBase> own in made.Values)
			Undo(own);
		made.Clear();
	}

	/// <summary>Undoes what the class did while loading, with the code that is still the old one.</summary>
	/// <param name="old">Of the build that runs now.</param>
	/// <param name="first">Of the build that was there when the game started.</param>
	/// <param name="additions">Static fields that are not in the mod itself but were added later.</param>
	public static void Unload(Mod mod, object content, LoadingCode old, LoadingCode first, LoadingCode next, Func<FieldReference, FieldInfo> additions)
	{
		// What Unload empties but Load does not fill came from elsewhere, for example from a static constructor, which never runs again.
		List<Action> restore = [];
		foreach (FieldReference reference in old.Unloaded.Where(f => !old.Loaded.Contains(f.FullName) && !next.Loaded.Contains(f.FullName)))
		{
			FieldInfo field = additions(reference) ?? mod.Code.GetType(reference.DeclaringType.FullName.Replace('/', '+'))?.GetField(reference.Name, All);
			if (field == null || field.IsLiteral || typeof(Delegate).IsAssignableFrom(field.FieldType) || !field.IsStatic && !field.DeclaringType.IsInstanceOfType(content))
				continue;
			object owner = field.IsStatic ? null : content, value = field.GetValue(owner);
			if (!field.IsInitOnly)
				restore.Add(() => { if (field.GetValue(owner) == null) field.SetValue(owner, value); });
			if (value is IDictionary { IsReadOnly: false } table)
			{
				List<DictionaryEntry> entries = [];
				foreach (DictionaryEntry entry in table)
					entries.Add(entry);
				restore.Add(() => { if (table.Count == 0) entries.ForEach(e => table.Add(e.Key, e.Value)); });
			}
			else if (value is IList { IsFixedSize: false, IsReadOnly: false } list)
			{
				object[] entries = [.. list];
				restore.Add(() => { if (list.Count == 0) Array.ForEach(entries, e => list.Add(e)); });
			}
		}

		(content as ModSystem)?.OnModUnload();
		if (content is Mod whole)
			whole.Unload();
		else
			((ILoadable)content).Unload();
		restore.ForEach(action => action());
		if (made.Remove(content, out List<DetourBase> own))
			Undo(own);
		else
			Undo(Detours.Where(d => HandlerOf(d) is { } handler && handler.Module == mod.Code.ManifestModule && first.Handlers.Contains(handler.MetadataToken)));
	}

	/// <summary>The first half of loading, before new monsters and items are set up.</summary>
	public static void Load(Mod mod, object content) => Loading(mod, content, () =>
	{
		if (content is Mod whole)
			whole.Load();
		else if (content is ModType)
			Hidden.Call(content.GetType(), "Load", content);
		else
			((ILoadable)content).Load(mod);
		(content as ModSystem)?.OnModLoad();
	});

	public static void Finish(Mod mod, object content) => Loading(mod, content, () =>
	{
		(content as Mod)?.PostSetupContent();
		(content as ModSystem)?.PostSetupContent();
	});

	private static void Loading(Mod mod, object content, Action action)
	{
		Hidden.Set(typeof(Mod), "loading", true, mod);
		try
		{
			Record(content, action);
		}
		finally
		{
			Hidden.Set(typeof(Mod), "loading", false, mod);
		}
	}

	/// <summary>Does what NPCHeadLoader does after loading, but keeps what others have already set for the heads.</summary>
	private static void ShowHeads()
	{
		(int heads, int bossHeads) = (Hidden.Get<int>(typeof(NPCHeadLoader), "nextHead"), Hidden.Get<int>(typeof(NPCHeadLoader), "nextBossHead"));
		int before = TextureAssets.NpcHead.Length;
		foreach (FieldInfo set in typeof(NPCHeadID.Sets).GetFields(BindingFlags.Static | BindingFlags.Public))
		{
			if (set.GetValue(null) is not Array { Rank: 1 } old || old.Length != before)
				continue;
			Array grown = Array.CreateInstance(old.GetType().GetElementType(), heads);
			old.CopyTo(grown, 0);
			set.SetValue(null, grown);
		}
		Array.Resize(ref TextureAssets.NpcHead, heads);
		Array.Resize(ref TextureAssets.NpcHeadBoss, bossHeads);
		foreach ((string picture, int number) in Hidden.Get<IDictionary<string, int>>(typeof(NPCHeadLoader), "heads"))
			TextureAssets.NpcHead[number] = ModContent.Request<Texture2D>(picture);
		foreach ((string picture, int number) in Hidden.Get<IDictionary<string, int>>(typeof(NPCHeadLoader), "bossHeads"))
			TextureAssets.NpcHeadBoss[number] = ModContent.Request<Texture2D>(picture);
		foreach ((int npc, int number) in Hidden.Get<IDictionary<int, int>>(typeof(NPCHeadLoader), "npcToBossHead"))
			NPCID.Sets.BossHeadTextures[npc] = number;
		int[] owners = Hidden.Get<int[]>(typeof(Main), "_npcIndexWhoHoldsHeadIndex", Main.instance);
		Array.Resize(ref owners, heads);
		Hidden.Set(typeof(Main), "_npcIndexWhoHoldsHeadIndex", owners, Main.instance);
		Renew(ref Main.TownNPCHeadRenderer, TextureAssets.NpcHead);
		Renew(ref Main.BossNPCHeadRenderer, TextureAssets.NpcHeadBoss);

		static void Renew(ref NPCHeadRenderer renderer, Asset<Texture2D>[] pictures)
		{
			Main.ContentThatNeedsRenderTargets.Remove(renderer);
			Main.ContentThatNeedsRenderTargets.Add(renderer = new NPCHeadRenderer(pictures));
		}
	}

	/// <summary>Runs something that may register keys and head pictures, and then lets the game use them.</summary>
	public static void WithKeysAndHeads(Action action, bool heads = false)
	{
		string keys = Keys();
		(int, int) count = Heads();
		action();
		if (heads || count != Heads())
			ShowHeads();
		if (keys != Keys() && !Main.dedServ)
			Hidden.Call(typeof(PlayerInput), "ReInitialize"); // Reads the player's own choice of keys again.

		static string Keys() => string.Join("\n", Hidden.Get<IDictionary<string, ModKeybind>>(typeof(KeybindLoader), "modKeybinds").Keys);
		static (int, int) Heads() => (Hidden.Get<int>(typeof(NPCHeadLoader), "nextHead"), Hidden.Get<int>(typeof(NPCHeadLoader), "nextBossHead"));
	}
}
