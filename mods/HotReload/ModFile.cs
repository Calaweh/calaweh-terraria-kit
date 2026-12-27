using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;

namespace HotReload;

/// <summary>The parts of tModLoader that are not public but are needed here.</summary>
internal static class ModFile
{
	private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	public static TmodFile Create(string path) =>
		(TmodFile)typeof(TmodFile).GetConstructor(Hidden, [typeof(string), typeof(string), typeof(Version)]).Invoke([path, null, null]);

	public static TmodFile Of(Mod mod) => (TmodFile)typeof(Mod).GetProperty("File", Hidden).GetValue(mod);

	public static string InstalledPath(string name) => Path.Combine(ModLoader.ModPath, name + ".tmod");

	/// <summary>Lets go of the mod's file, as tModLoader does before it builds a mod.</summary>
	public static void Close(Mod mod) => typeof(Mod).GetMethod("Close", Hidden).Invoke(mod, null);

	/// <summary>Everyone who holds this asset sees the new picture.</summary>
	public static void Replace(Asset<Texture2D> asset, Texture2D texture) =>
		typeof(Asset<Texture2D>).GetMethod("SubmitLoadedContent", Hidden).Invoke(asset, [texture, asset.Source]);

	/// <summary>Reads all texts again, those of this mod from its new build.</summary>
	public static void ReadTexts(Mod mod, TmodFile fresh)
	{
		PropertyInfo file = typeof(Mod).GetProperty("File", Hidden);
		TmodFile running = Of(mod);
		file.SetValue(mod, fresh);
		try
		{
			typeof(LanguageManager).GetMethod("ReloadLanguage", Hidden, [typeof(bool)]).Invoke(LanguageManager.Instance, [true]);
		}
		finally
		{
			file.SetValue(mod, running);
		}
	}

	public static void ReloadAllMods() => typeof(ModLoader).GetMethod("Reload", Hidden, Type.EmptyTypes).Invoke(null, null);
}
