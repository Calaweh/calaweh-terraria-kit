using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime;
using Terraria.ModLoader;

namespace PerfKit;

/// <summary>
/// Logs slow game updates and what they spent their time on. Off by default; see <see cref="PerfKitConfig.LogSpikes"/>.
/// <code>using (SpikeLog.Measure("MyMod: pathfinding")) { ... }</code>
/// Main thread only. Costs almost nothing while the log is off.
/// </summary>
public class SpikeLog : ModSystem
{
	private static readonly Dictionary<string, (double Milliseconds, int Calls)> Sections = new();
	private static bool active;
	private static long updateStart;
	private static double gcStart;
	private static double jitStart;

	public readonly struct Scope : IDisposable
	{
		private readonly string name;
		private readonly long start;

		internal Scope(string name)
		{
			this.name = name;
			start = Stopwatch.GetTimestamp();
		}

		public void Dispose()
		{
			if (name == null)
				return;

			Sections.TryGetValue(name, out var total);
			Sections[name] = (total.Milliseconds + Stopwatch.GetElapsedTime(start).TotalMilliseconds, total.Calls + 1);
		}
	}

	public static Scope Measure(string name) => active ? new Scope(name) : default;

	private long phaseStart;

	private void BeginPhase() => phaseStart = Stopwatch.GetTimestamp();

	private void EndPhase(string name)
	{
		if (active)
			Sections[name] = (Stopwatch.GetElapsedTime(phaseStart).TotalMilliseconds, 1);
	}

	public override void PreUpdateEntities()
	{
		active = ModContent.GetInstance<PerfKitConfig>().LogSpikes;
		if (!active)
			return;

		Sections.Clear();
		gcStart = GC.GetTotalPauseDuration().TotalMilliseconds;
		jitStart = JitInfo.GetCompilationTime(currentThread: true).TotalMilliseconds;
		updateStart = Stopwatch.GetTimestamp();
	}

	public override void PreUpdatePlayers() => BeginPhase();
	public override void PostUpdatePlayers() => EndPhase("players");
	public override void PreUpdateNPCs() => BeginPhase();
	public override void PostUpdateNPCs() => EndPhase("NPCs");
	public override void PreUpdateProjectiles() => BeginPhase();
	public override void PostUpdateProjectiles() => EndPhase("projectiles");
	public override void PreUpdateWorld() => BeginPhase();
	public override void PostUpdateWorld() => EndPhase("world");

	public override void PostUpdateEverything()
	{
		if (!active || updateStart == 0)
			return;

		double total = Stopwatch.GetElapsedTime(updateStart).TotalMilliseconds;
		if (total < ModContent.GetInstance<PerfKitConfig>().SpikeThreshold)
			return;

		double gc = GC.GetTotalPauseDuration().TotalMilliseconds - gcStart;
		double jit = JitInfo.GetCompilationTime(currentThread: true).TotalMilliseconds - jitStart;
		string sections = string.Join(", ", Sections.OrderByDescending(s => s.Value.Milliseconds)
			.Where(s => s.Value.Milliseconds >= 0.5)
			.Select(s => $"{s.Key} {s.Value.Milliseconds:F1} ms x{s.Value.Calls}"));
		Mod.Logger.Info($"Slow update: {total:F1} ms (garbage collection {gc:F1}, compiling {jit:F1}) | {sections}");
	}

	public override void Unload()
	{
		active = false;
		Sections.Clear();
	}
}
