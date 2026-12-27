using System;

namespace ClassKit.Core;

/// <summary>Fills up, can be released when full, and then works for a while.</summary>
public sealed class Gauge
{
	/// <summary>From 0 to 1. Only known on the computer of the player.</summary>
	public float Fill { get; private set; }

	/// <summary>Updates until the effect ends.</summary>
	public int Remaining { get; private set; }

	public bool Released => Remaining > 0;
	public bool Full => Fill >= 1;

	/// <summary>Adds a share of the whole, or takes it away. While released, nothing changes.</summary>
	public void Add(float share)
	{
		if (!Released)
			Fill = Math.Clamp(Fill + share, 0, 1);
	}

	public bool TryRelease(int duration)
	{
		if (!Full || Released || duration <= 0)
			return false;
		Start(duration);
		return true;
	}

	/// <summary>For the other computers, which only hear that it was released.</summary>
	public void Start(int duration)
	{
		Fill = 0;
		Remaining = duration;
	}

	/// <summary>Call once per update.</summary>
	public void Tick()
	{
		if (Remaining > 0)
			Remaining--;
	}

	public void Clear() => (Fill, Remaining) = (0, 0);
}
