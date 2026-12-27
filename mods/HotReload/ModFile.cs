using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Content.Sources;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Assets;
using Terraria.ModLoader.Core;

namespace HotReload;

/// <summary>The parts of tModLoader that are not public but are needed here.</summary>
internal static class ModFile
{
	private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	public static TmodFile Create(string path) =>
		(TmodFile)typeof(TmodFile).GetConstructor(All, [typeof(string), typeof(string), typeof(Version)]).Invoke([path, null, null]);

	public static TmodFile Of(Mod mod) => (TmodFile)typeof(Mod).GetProperty("File", All).GetValue(mod);

	public static string InstalledPath(string name) => Path.Combine(ModLoader.ModPath, name + ".tmod");

	/// <summary>From now on this is where the mod looks for pictures and sounds. What it has already loaded stays.</summary>
	public static void LookIn(Mod mod, TmodFile fresh)
	{
		TModContentSource source = new(fresh);
		typeof(Mod).GetProperty("RootContentSource", All).SetValue(mod, source);
		typeof(AssetRepository).GetProperty("_sources", All).SetValue(mod.Assets, new IContentSource[] { source });
	}

	/// <summary>Lets go of the mod's file, as tModLoader does before it builds a mod.</summary>
	public static void Close(Mod mod) => typeof(Mod).GetMethod("Close", All).Invoke(mod, null);

	/// <summary>Everyone who holds this asset sees the new picture.</summary>
	public static void Replace(Asset<Texture2D> asset, Texture2D texture) =>
		typeof(Asset<Texture2D>).GetMethod("SubmitLoadedContent", All).Invoke(asset, [texture, asset.Source]);

	/// <summary>Reads all texts again, those of this mod from its new build.</summary>
	public static void ReadTexts(Mod mod, TmodFile fresh)
	{
		PropertyInfo file = typeof(Mod).GetProperty("File", All);
		TmodFile running = Of(mod);
		file.SetValue(mod, fresh);
		try
		{
			typeof(LanguageManager).GetMethod("ReloadLanguage", All, [typeof(bool)]).Invoke(LanguageManager.Instance, [true]);
		}
		finally
		{
			file.SetValue(mod, running);
		}
	}

	public static void ReloadAllMods() => typeof(ModLoader).GetMethod("Reload", All, Type.EmptyTypes).Invoke(null, null);
}
