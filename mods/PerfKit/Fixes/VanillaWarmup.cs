using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Utilities;

namespace PerfKit.Fixes;

/// <summary>Compiles the largest vanilla update methods while the game loads instead of during play.</summary>
public class VanillaWarmup : ModSystem
{
	private static readonly Type[] Types =
	{
		typeof(NPC), typeof(Projectile), typeof(Player), typeof(WorldGen), typeof(Item),
		typeof(Liquid), typeof(Wiring), typeof(NetMessage), typeof(MessageBuffer),
	};

	// Each of these stopped a server for 5 to 45 ms while players were online.
	private static readonly (Type Type, string Method)[] LongLoops =
	{
		(typeof(Dust), nameof(Dust.UpdateDust)),
		(typeof(NPC), nameof(NPC.SpawnNPC)),
		(typeof(NetMessage), nameof(NetMessage.CompressTileBlock_Inner)),
		(typeof(WorldGen), "GrowCactus"),
		(typeof(WorldGen), "plantDye"),
		(typeof(WorldGen), "UpdateWorld_Inner"),
	};

	public override bool IsLoadingEnabled(Mod mod) => ModContent.GetInstance<PerfKitConfig>().CompileAheadOfTime;

	public override void Load()
	{
		const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
		foreach ((Type type, string name) in LongLoops)
		{
			MethodInfo[] methods = type.GetMethods(any).Where(m => m.Name == name).ToArray();
			if (methods.Length == 0)
				Mod.Logger.Warn($"{type.Name}.{name} not found; it will be compiled during play.");

			foreach (MethodInfo method in methods)
				Warmup.CompileFinal(method);
		}

		// Otherwise this fills a list at some time during play, and once that happened while the game was going through the list to choose a monster.
		RuntimeHelpers.RunClassConstructor(typeof(SpawnCondition).TypeHandle);
	}

	// After every mod has added its hooks, because hooking a method compiles it again.
	public override void PostSetupContent()
	{
		var time = Stopwatch.StartNew();
		Warmup.Run(Types.SelectMany(type => Warmup.LargeMethods(type)))
			.ContinueWith(done => Mod.Logger.Info($"Compiled {done.Result} methods ahead of time in {time.ElapsedMilliseconds} ms"));
	}
}
