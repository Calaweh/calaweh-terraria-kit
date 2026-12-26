using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Terraria.ModLoader;

namespace PerfKit;

/// <summary>
/// Compiles methods in the background before they are first needed. Otherwise .NET compiles a method
/// during the update that first calls it, which takes over 20 ms for the largest vanilla methods.
/// </summary>
public static class Warmup
{
	private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

	/// <summary>Every method of <paramref name="type"/> with at least <paramref name="minimumSize"/> bytes of IL.</summary>
	public static IEnumerable<MethodBase> LargeMethods(Type type, int minimumSize = 1000)
		=> type.GetMethods(Declared).Where(m => !m.ContainsGenericParameters && m.GetMethodBody()?.GetILAsByteArray()?.Length >= minimumSize);

	/// <summary>
	/// Compiles one method to its final form right now. Use it for large methods with long loops: .NET first compiles
	/// those without optimization, then stops the game to optimize them once the loop has run often enough.
	/// </summary>
	/// <remarks>Works by adding a hook that changes nothing, because hooked methods are always fully compiled. Call it from <c>Load</c>.</remarks>
	public static void CompileFinal(MethodBase method) => MonoModHooks.Modify(method, _ => { });

	/// <summary>Compiles the methods on a background thread and returns how many succeeded.</summary>
	public static Task<int> Run(IEnumerable<MethodBase> methods)
	{
		MethodBase[] all = methods.ToArray();
		return Task.Run(() =>
		{
			int compiled = 0;
			foreach (MethodBase method in all)
			{
				try
				{
					RuntimeHelpers.PrepareMethod(method.MethodHandle);
					compiled++;
				}
				catch (Exception)
				{
					// Warming up is optional: the method is compiled on first use instead.
				}
			}
			return compiled;
		});
	}
}
