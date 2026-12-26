namespace MonsterKit.Core;

public static class Sync
{
	/// <summary>
	/// Updates between two corrections of the same monster on the clients. More often costs traffic (N5),
	/// less often lets the clients drift further from the server (N7).
	/// </summary>
	public const int Interval = 90;
}
