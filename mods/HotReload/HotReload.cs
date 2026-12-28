using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;

namespace HotReload;

/// <summary>
/// Watches the folder tModLoader/HotReload. When a new build of a loaded mod appears there:
/// changed pictures, texts, methods and static fields are replaced at once, and new classes, methods, fields, files and recipes are added,
/// also new monsters, items and tiles. For anything else the mods are loaded again, and in single player the game then returns to the
/// same world and place. After every change, "public void HotReloaded()" of the mod's systems runs, if they have such a method.
/// </summary>
public class HotReload : Mod
{
	private const int CheckInterval = 400; // Milliseconds.
	private const string LastAttempt = "HotReload.LastAttempt";

	private sealed class Watched(Mod mod)
	{
		public readonly Mod Mod = mod;
		public readonly Patches Patches = new(mod.Code);
		public DateTime Seen;
		public bool NeedsReload;
		public HashSet<string> Pictures = [], Texts = [], Defaults = [], Assets = [];
		public Comparison Last; // What runs now. Null when the mod is as it was loaded.
		public Supplement Supplement;
		public bool Recipes, Notes;
		public IDisposable Source; // Keeps the file open in which the mod now finds its pictures.
	}

	private readonly Dictionary<string, Watched> mods = [];
	private volatile bool stopped;
	private int busy;

	public static string Folder => Path.Combine(Main.SavePath, "HotReload");
	private static string AllCopies => Path.Combine(Folder, "used");
	private static string Copies => Path.Combine(AllCopies, Environment.ProcessId.ToString());
	private static string Pending(string name) => Path.Combine(Folder, name + ".tmod");

	public override void Load() => Spares.Add(this);

	public override void PostSetupContent()
	{
		Directory.CreateDirectory(AllCopies);
		HashSet<string> alive = Process.GetProcesses().Select(p => p.Id.ToString()).ToHashSet();
		foreach (string left in Directory.GetDirectories(AllCopies).Where(d => !alive.Contains(Path.GetFileName(d))))
			DeleteCopies(left);
		foreach (Mod mod in ModLoader.Mods.Where(m => m != this && m.Name != "ModLoader" && ModFile.Of(m) != null))
			mods[mod.Name] = new Watched(mod);
		AppDomain.CurrentDomain.ProcessExit += InstallOnExit;
		new Thread(Watch) { IsBackground = true, Name = "HotReload" }.Start();
	}

	public override void Unload()
	{
		stopped = true;
		AppDomain.CurrentDomain.ProcessExit -= InstallOnExit;
		foreach (Watched watched in mods.Values)
		{
			watched.Patches.Remove();
			watched.Source?.Dispose();
		}
		mods.Clear();
		Rerun.UndoAll();
		DeleteCopies(Copies);
	}

	private void Watch()
	{
		while (!stopped)
		{
			Thread.Sleep(CheckInterval);
			if (stopped || Interlocked.Exchange(ref busy, 1) == 1)
				continue;
			Main.QueueMainThreadAction(() =>
			{
				try
				{
					if (!stopped)
						Check();
				}
				catch (Exception error)
				{
					Logger.Error("Hot reload failed", error);
				}
				finally
				{
					busy = 0;
				}
			});
		}
	}

	private void Check()
	{
		if (WorldGen.generatingWorld || Main.gameMenu && !Main.dedServ && Main.menuMode == 10)
			return; // Another thread makes, loads or saves a world.
		if (!Main.dedServ && Main.gameMenu && Main.menuMode == 0 && !mods.Values.Any(w => w.NeedsReload) && ReturnToWorld.Try())
			return;
		foreach (Watched watched in mods.Values)
		{
			FileInfo file = new(Pending(watched.Mod.Name));
			// A build that was installed later in the usual way is newer than the one that waits here.
			if (!file.Exists || file.LastWriteTimeUtc == watched.Seen || file.LastWriteTimeUtc <= File.GetLastWriteTimeUtc(ModFile.InstalledPath(watched.Mod.Name)))
				continue;
			watched.Seen = file.LastWriteTimeUtc;
			Update(watched);
		}
		if (!Main.dedServ && mods.Values.Any(w => w.NeedsReload))
			ReloadWhenPossible();
	}

	private void Update(Watched watched)
	{
		string name = watched.Mod.Name;
		string reason;
		watched.NeedsReload = false;
		try
		{
			// A copy, because the next build replaces this file while the game may still read pictures from it.
			string copy = Path.Combine(Copies, $"{name}-{++copies}.tmod");
			Directory.CreateDirectory(Copies);
			File.Copy(Pending(name), copy);
			TmodFile fresh = ModFile.Create(copy), running = ModFile.Of(watched.Mod);
			using (fresh.Open())
			using (running.Open())
			{
				reason = Replace(watched, running, fresh, out int methods, out int added, out int pictures);
				if (reason == null)
				{
					watched.Source?.Dispose();
					watched.Source = fresh.Open();
					Report(name, "Updated", methods, pictures, added);
					return;
				}
			}
		}
		catch (Exception error)
		{
			Logger.Error($"{name} could not be changed while running", error);
			reason = error.GetBaseException().Message;
		}
		watched.NeedsReload = true;
		Logger.Info($"{name} must be loaded again: {reason}");
		Report(name, Main.dedServ ? "ServerNeedsRestart" : Main.netMode == NetmodeID.SinglePlayer ? "Reloading" : "ReloadAtMenu", reason);
	}

	private int copies;

	private void DeleteCopies(string folder)
	{
		try
		{
			if (Directory.Exists(folder))
				Directory.Delete(folder, recursive: true);
		}
		catch (IOException error) // Something still reads them. They are small.
		{
			Logger.Info("Old builds are kept: " + error.Message);
		}
	}

	/// <returns>Why the mods must be loaded again, or null.</returns>
	private string Replace(Watched watched, TmodFile running, TmodFile fresh, out int methods, out int added, out int pictures)
	{
		methods = added = pictures = 0;
		string library = watched.Mod.Name + ".dll";
		HashSet<string> before = running.GetFileNames().Where(Matters).ToHashSet(), after = fresh.GetFileNames().Where(Matters).ToHashSet();
		string different = before.Except(after).Concat(after.Except(before)).FirstOrDefault(file => !IsPicture(file) && !IsText(file) && !IsAsset(file));
		if (different != null)
			return different;
		List<string> changed = after.Where(file => !before.Contains(file) || !running.GetBytes(file).AsSpan().SequenceEqual(fresh.GetBytes(file))).ToList();
		string other = changed.FirstOrDefault(file => file != library && !IsPicture(file) && !IsText(file) && (!IsAsset(file) || IsMusic(file)));
		if (other != null)
			return other;

		using Libraries libraries = new();
		ReaderParameters parameters = new() { AssemblyResolver = libraries };
		using ModuleDefinition oldModule = ModuleDefinition.ReadModule(new MemoryStream(running.GetBytes(library)), parameters);
		using ModuleDefinition newModule = ModuleDefinition.ReadModule(new MemoryStream(fresh.GetBytes(library)), parameters);
		Comparison comparison = new(oldModule, newModule, watched.Last);
		if (comparison.ReloadReason != null)
			return comparison.ReloadReason;
		Supplement supplement = null;
		if (!comparison.Nothing)
		{
			supplement = new Supplement(comparison, newModule);
			supplement.Load(watched.Mod.Code);
		}

		HashSet<string> texts = changed.Where(IsText).ToHashSet();
		if (texts.Count + watched.Texts.Count > 0)
			ModFile.ReadTexts(watched.Mod, fresh);
		watched.Texts = texts;
		if (!Main.dedServ)
			ModFile.LookIn(watched.Mod, fresh);
		bool items = ReplaceCode(watched, comparison, supplement);
		bool notes = watched.Patches.Overrides.Count > 0;
		if (notes || watched.Notes)
			Others.UpdateNotes(mods.Values.SelectMany(w => w.Patches.Overrides).ToList());
		watched.Notes = notes;
		methods = comparison.Changed;
		added = comparison.Added;
		// Also what was changed earlier and is now as it was at first.
		HashSet<string> defaults = [.. comparison.StaticDefaultsOf];
		foreach (ModType content in watched.Mod.GetContent<ModType>().Where(c => Family(c.GetType()).Any(t => defaults.Contains(t) || watched.Defaults.Contains(t))))
			Slots.WithOpenTileData(content.SetStaticDefaults);
		watched.Defaults = defaults;
		if (items || comparison.Recipes || watched.Recipes)
			MakeRecipes();
		watched.Recipes = comparison.Recipes;

		if (!Main.dedServ)
		{
			// Also those that were changed earlier and are now as they were at first.
			HashSet<string> wanted = changed.Where(IsPicture).ToHashSet();
			foreach (string picture in wanted.Union(watched.Pictures).ToList())
				ReplacePicture(watched.Mod, picture, fresh.GetBytes(picture));
			pictures = wanted.Count;
			watched.Pictures = wanted;
			HashSet<string> assets = changed.Where(IsAsset).ToHashSet();
			foreach (string asset in assets.Union(watched.Assets).ToList())
				ModFile.ReplaceLoaded(watched.Mod, asset);
			pictures += assets.Count;
			watched.Assets = assets;
		}
		foreach (ModSystem system in watched.Mod.GetContent<ModSystem>())
			system.GetType().GetMethod("HotReloaded", Type.EmptyTypes)?.Invoke(system, null);
		return null;
	}

	/// <summary>Either everything of this happens, or nothing.</summary>
	/// <returns>True when recipes have to be made again.</returns>
	private bool ReplaceCode(Watched watched, Comparison comparison, Supplement supplement)
	{
		Mod mod = watched.Mod;
		// In the order in which tModLoader loads them.
		List<object> again = [.. mod.GetContent().Append<object>(mod).Where(c => c.GetType().Assembly == mod.Code && comparison.LoadAgain.Contains(NameOf(c.GetType())))];
		List<object> unloaded = [];
		bool replaced = false, items = false;
		try
		{
			foreach (object content in again.AsEnumerable().Reverse())
			{
				unloaded.Insert(0, content);
				Unload(content, watched.Last?.Loading ?? comparison.FirstLoading, comparison.Loading, watched.Supplement);
			}
			watched.Patches.Apply(comparison, supplement);
			replaced = true;
			foreach (string type in comparison.Renewed.Keys.Select(t => t.FullName))
			{
				foreach (object content in Others.Single(mod).Where(c => Family(c.GetType()).Contains(type)))
					supplement.RenewFields(type, content);
			}
			Rerun.WithKeysAndHeads(() => again.ForEach(content => Rerun.Load(mod, content)));
			items = supplement != null && Slots.Fill(mod, supplement.Content);
			again.ForEach(content => Rerun.Finish(mod, content));
		}
		catch (Exception error)
		{
			Logger.Warn($"{mod.Name}: the former version comes back, because the new one failed", error);
			if (replaced)
			{
				foreach (object content in unloaded.AsEnumerable().Reverse())
					Try(() => Unload(content, comparison.Loading, comparison.Loading, supplement));
				watched.Patches.Revert();
			}
			unloaded.ForEach(content => Try(() => Rerun.Load(mod, content)));
			unloaded.ForEach(content => Try(() => Rerun.Finish(mod, content)));
			throw;
		}
		watched.Patches.Keep();
		(watched.Last, watched.Supplement) = (comparison, supplement);
		return items;

		void Unload(object content, Dictionary<string, LoadingCode> old, Dictionary<string, LoadingCode> next, Supplement additions)
		{
			string type = NameOf(content.GetType());
			Rerun.Unload(mod, content, old[type], comparison.FirstLoading[type], next[type], field => additions?.FindField(field.DeclaringType.FullName, field.Name));
		}

		void Try(Action action)
		{
			try
			{
				action();
			}
			catch (Exception error)
			{
				Logger.Error($"{mod.Name}: part of the former version did not come back", error);
			}
		}
	}

	private static string NameOf(Type type) => type.FullName.Replace('+', '/');

	private static void MakeRecipes()
	{
		Hidden.Set(typeof(RecipeLoader), "FirstRecipeForItem", new Recipe[ItemLoader.ItemCount]);
		Hidden.Call(typeof(ModContent), "SetupRecipes", null, CancellationToken.None);
		if (!Main.dedServ && !Main.gameMenu)
			Recipe.FindRecipes();
	}

	private static IEnumerable<string> Family(Type type)
	{
		for (; type != null; type = type.BaseType)
			yield return NameOf(type);
	}

	private static bool IsText(string file) => file.EndsWith(".hjson");
	private static bool IsSound(string file) => file.EndsWith(".ogg") || file.EndsWith(".wav") || file.EndsWith(".mp3");
	private static bool IsAsset(string file) => IsSound(file) || file.EndsWith(".fxc") || file.EndsWith(".xnb");
	private static bool IsMusic(string file) => IsSound(file) && (file.StartsWith("Music/") || file.Contains("/Music/")); // It gets a number while tModLoader starts.
	private static bool IsPicture(string file) => file.EndsWith(".rawimg");
	private static bool Matters(string file) => file != "Info" && file != "description.txt" && !file.EndsWith(".pdb") && !file.EndsWith(".fx");

	private static void ReplacePicture(Mod mod, string file, byte[] data)
	{
		Asset<Texture2D> asset = mod.Assets.Request<Texture2D>(Path.ChangeExtension(file, null), AssetRequestMode.ImmediateLoad);
		// tModLoader's own format: version, width, height, then four bytes for each pixel.
		int width = BitConverter.ToInt32(data, 4), height = BitConverter.ToInt32(data, 8);
		byte[] pixels = data[12..];
		if (asset.Value.Width == width && asset.Value.Height == height)
		{
			asset.Value.SetData(pixels);
			return;
		}
		Texture2D texture = new(Main.graphics.GraphicsDevice, width, height);
		texture.SetData(pixels);
		ModFile.Replace(asset, texture);
	}

	private void ReloadWhenPossible()
	{
		if (Main.gameMenu)
		{
			if (Main.menuMode == 0)
				InstallAndReload();
			return;
		}
		if (Main.netMode != NetmodeID.SinglePlayer)
			return;
		ReturnToWorld.Remember();
		foreach (Watched watched in mods.Values)
			watched.Patches.Remove();
		if (Subworlds.Current != null)
		{
			Subworlds.Leave(); // This goes on in the main menu, see above.
			return;
		}
		stopped = true; // Nothing else may start until the mods are loaded again.
		Main.menuMode = 10;
		Main.gameMenu = true;
		WorldGen.SaveAndQuit(() => Main.QueueMainThreadAction(InstallAndReload));
	}

	private void InstallAndReload()
	{
		// This survives a reload. Without it, a file that cannot be installed would make the game load the mods again and again.
		string attempt = string.Join(",", mods.Values.Where(w => w.NeedsReload).Select(w => w.Mod.Name + w.Seen.Ticks));
		if (AppDomain.CurrentDomain.GetData(LastAttempt) as string == attempt)
		{
			Logger.Warn("The new build could not be installed. It is tried again when the game closes.");
			foreach (Watched watched in mods.Values)
				watched.NeedsReload = false;
			return;
		}
		AppDomain.CurrentDomain.SetData(LastAttempt, attempt);
		stopped = true;
		Install();
		ModFile.ReloadAllMods();
	}

	private void InstallOnExit(object sender, EventArgs e) => Install();

	private void Install()
	{
		foreach (Watched watched in mods.Values.Where(w => w.Seen != default))
		{
			try
			{
				ModFile.Close(watched.Mod);
				File.Copy(Pending(watched.Mod.Name), ModFile.InstalledPath(watched.Mod.Name), overwrite: true);
			}
			catch (Exception error) // For example when a world server still uses the file. It is tried again at the next start.
			{
				Logger.Warn($"{watched.Mod.Name} could not be installed", error);
			}
		}
	}

	private void Report(string name, string key, params object[] values)
	{
		string text = $"{name}: {this.GetLocalization("Messages." + key).Format(values)}";
		Logger.Info(text);
		if (Main.dedServ)
			Console.WriteLine("[HotReload] " + text);
		else if (!Main.gameMenu)
			Main.NewText(text, key == "Updated" ? Color.LightGreen : Color.Orange);
		// tools/hot.py waits for this line.
		File.AppendAllText(Path.Combine(Folder, "status.txt"), $"{File.GetLastWriteTimeUtc(Pending(name)).Ticks}\t{(Main.dedServ ? "server" : "game")}\t{key}\t{text}\n");
	}
}
