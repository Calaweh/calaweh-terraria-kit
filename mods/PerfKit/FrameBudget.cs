using System.Diagnostics;
using Terraria;

namespace PerfKit;

/// <summary>
/// Limits how much time optional work may take in one game update. What does not fit waits for a later update.
/// <code>
/// static readonly FrameBudget Budget = new(milliseconds: 2);
/// while (HasWork() &amp;&amp; Budget.TryBegin()) { DoOnePiece(); Budget.End(); }
/// </code>
/// Main thread only. At least one piece runs per update, so work always finishes even if a piece exceeds the budget.
/// </summary>
public sealed class FrameBudget
{
	private readonly double milliseconds;
	private uint update;
	private double used;
	private long started;

	public FrameBudget(double milliseconds) => this.milliseconds = milliseconds;

	/// <summary>Returns false when this update's time is used up.</summary>
	public bool TryBegin()
	{
		if (update != Main.GameUpdateCount)
		{
			update = Main.GameUpdateCount;
			used = 0;
		}

		if (used >= milliseconds)
			return false;

		started = Stopwatch.GetTimestamp();
		return true;
	}

	/// <summary>Charges the time since <see cref="TryBegin"/> to this update.</summary>
	public void End() => used += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
}
