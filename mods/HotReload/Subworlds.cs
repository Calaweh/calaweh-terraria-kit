using System.Reflection;
using Terraria.IO;
using Terraria.ModLoader;

namespace HotReload;

/// <summary>The worlds of Subworld Library, which does not have to be there. While one is open, the library draws its own screen over every menu, so nothing can be loaded before it is left.</summary>
internal static class Subworlds
{
	private const BindingFlags All = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
	private const int MainMenu = int.MinValue; // The library's own word for it.

	private static Mod Library => ModLoader.TryGetMod("SubworldLibrary", out Mod mod) ? mod : null;
	private static System.Type Worlds => Library?.Code.GetType("SubworldLibrary.SubworldSystem");

	/// <summary>The full name of the open one, or null in a usual world.</summary>
	public static string Current => (Worlds?.GetField("current", All)?.GetValue(null) as ModType)?.FullName;

	/// <summary>The world from which it was entered, or null.</summary>
	public static WorldFileData Main => Current == null ? null : Worlds.GetField("main", All)?.GetValue(null) as WorldFileData;

	/// <summary>Saves and goes to the main menu. It takes a moment.</summary>
	public static void Leave() => Worlds.GetMethod("BeginEntering", All, [typeof(int)]).Invoke(null, [MainMenu]);

	public static bool Enter(string name) => Library?.Call("Enter", name) is true;
}
