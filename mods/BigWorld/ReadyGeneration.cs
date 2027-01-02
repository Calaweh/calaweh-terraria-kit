using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PerfKit;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace BigWorld;

/// <summary>
/// Compiles the largest methods that make a world to their final form before the first step. Each of them runs only once or a few times,
/// so .NET would otherwise run the slow first form with its counters for most of the time. This takes 2.5 seconds and saves about 10 in a world of 10000 x 3000.
/// The world stays the same.
/// </summary>
public class ReadyGeneration : ModSystem
{
	private const int Large = 1000; // Bytes of IL. More methods cost as much as they save.
	private const int WorthIt = 8400 * 2400; // Tiles. Smaller worlds are finished too soon.

	private static readonly string[] other = { "Dust", "Sounds", "UpdateWorld" }; // In the same class, but not for making worlds.

	private static bool isReady; // Until the game is closed: compiled methods stay.

	public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
	{
		if (!isReady && Main.maxTilesX * Main.maxTilesY >= WorthIt)
			tasks.Insert(0, new PassLegacy("Big World: Ready", (progress, _) =>
			{
				progress.Message = Mod.GetLocalization("Generation.Ready").Value;
				Compile();
			}));
	}

	private void Compile()
	{
		isReady = true;
		int failed = 0;
		// The steps themselves are methods without a name in classes inside WorldGen.
		foreach (MethodBase method in typeof(WorldGen).GetNestedTypes(BindingFlags.NonPublic).Where(type => type.Name.StartsWith("<>c") && !type.ContainsGenericParameters)
			.Prepend(typeof(WorldGen)).SelectMany(type => Warmup.LargeMethods(type, Large)).Where(method => !other.Any(method.Name.Contains)))
		{
			try
			{
				Warmup.CompileFinal(method);
			}
			catch (Exception)
			{
				failed++; // It runs at the usual speed.
			}
		}
		if (failed > 0)
			Mod.Logger.Info($"{failed} methods that make worlds could not be compiled ahead of time.");
	}
}
