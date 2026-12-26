using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>Identifies one monster. The game reuses the slot of a dead monster, so the slot alone is not enough.</summary>
public readonly record struct MonsterKey(int Slot, int Spawn);

/// <summary>A monster as it was at the start of the update. Everyone decides from the same copy, so update order does not matter.</summary>
/// <param name="Flock">Only monsters with the same number influence each other. 0 means none.</param>
public readonly record struct MonsterState(MonsterKey Key, Vector2 Position, Vector2 Velocity, int Flock = 0);

public readonly record struct PlayerState(int Index, Vector2 Position);

public enum Role : byte
{
	/// <summary>No order: the monster acts on its own.</summary>
	Free,
	/// <summary>Keep a place in the formation of the monster in slot <see cref="Order.Target"/>.</summary>
	Follow,
	/// <summary>Attack player <see cref="Order.Target"/>.</summary>
	Attack,
	/// <summary>Keep a place around player <see cref="Order.Target"/> without attacking.</summary>
	Surround,

	// The parts of a joint attack on player Order.Target, in this order. See Maneuver. Order.Place is the number of a station.
	/// <summary>Go to the station and wait for the others.</summary>
	Gather,
	/// <summary>Stay and warn the player.</summary>
	Windup,
	/// <summary>Attack now, together with the others.</summary>
	Strike,
	/// <summary>Leave the player alone for a moment.</summary>
	Rest,
}

/// <summary>
/// What a monster has been told to do. Holds no coordinates: those change every update and would have to be sent
/// every update. Clients work out the position from the target, which they already know.
/// </summary>
public readonly record struct Order(Role Role, int Target = 0, int Place = 0)
{
	/// <summary>An attack order always wins, then the squad, then the director's other orders.</summary>
	public static Order Combine(Order director, Order squad)
		=> director.Role == Role.Attack || squad.Role == Role.Free ? director : squad;
}
