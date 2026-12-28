using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Content.Sources;
using ReLogic.Utilities;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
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

	/// <summary>Sounds and effects. What was never used is not loaded, so it will come from the new build anyway.</summary>
	public static void ReplaceLoaded(Mod mod, string file)
	{
		string name = Path.ChangeExtension(file, null);
		IAsset asset = Hidden.Get<IDictionary>(typeof(AssetRepository), "_assets", mod.Assets).Values.Cast<IAsset>().FirstOrDefault(a => a.Name.Replace('\\', '/') == name && a.IsLoaded);
		if (asset == null)
			return;
		typeof(ModFile).GetMethod(nameof(ReplaceLoadedAsset), All).MakeGenericMethod(asset.GetType().GetGenericArguments()).Invoke(null, BindingFlags.DoNotWrapExceptions, null, [mod, asset], null);
	}

	private static void ReplaceLoadedAsset<T>(Mod mod, Asset<T> asset) where T : class
	{
		// Reads it with the usual readers but without the store of the mod, which would give the old one.
		AssetRepository reader = new(Main.instance.Services.Get<AssetReaderCollection>(), [mod.RootContentSource]);
		T old = asset.Value, fresh = reader.Request<T>(asset.Name, AssetRequestMode.ImmediateLoad).Value;
		if (old is Effect)
			Hidden.Set(typeof(Asset<T>), "ownValue", null, asset); // Otherwise it is destroyed, and some mods still draw with it.
		typeof(Asset<T>).GetMethod("SubmitLoadedContent", All).Invoke(asset, [fresh, asset.Source]);
		if (old is not Effect effect)
			return;
		IEnumerable<ShaderData> shaders = GameShaders.Misc.Values.Cast<ShaderData>()
			.Concat(Hidden.Get<IEnumerable<ShaderData>>(typeof(ArmorShaderDataSet), "_shaderData", GameShaders.Armor))
			.Concat(Hidden.Get<IEnumerable<ShaderData>>(typeof(HairShaderDataSet), "_shaderData", GameShaders.Hair))
			.Concat(Hidden.Get<IDictionary>(typeof(EffectManager<Filter>), "_effects", Filters.Scene).Values.Cast<Filter>().Select(f => f.GetShader()));
		foreach (ShaderData shader in shaders)
		{
			if (Hidden.Get<Ref<Effect>>(typeof(ShaderData), "_shader", shader) is { } holder && holder.Value == effect)
				holder.Value = fresh as Effect;
		}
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
