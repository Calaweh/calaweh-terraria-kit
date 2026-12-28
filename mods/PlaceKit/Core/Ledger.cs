using System.Collections.Generic;
using System.Linq;

namespace PlaceKit.Core;

/// <summary>Whom one place fights and whom it has not forgiven. Sides are only names here. Knows nothing about the game.</summary>
public sealed class Ledger
{
	// Seconds that an enemy has been away. Negative for enemies that never give up by themselves, such as attackers of an event.
	private const int Lasting = -1;

	private readonly Dictionary<string, int> enemies = new();
	private readonly Dictionary<string, int> grudges = new(); // Seconds left.

	public IReadOnlyCollection<string> Enemies => enemies.Keys;

	public bool IsEnemy(string side) => side != null && enemies.ContainsKey(side);
	public bool HoldsGrudge(string side) => side != null && grudges.ContainsKey(side);

	/// <returns>False when nothing changed.</returns>
	public bool Declare(string side, bool lasting = false)
	{
		int away = lasting ? Lasting : 0;
		if (enemies.TryGetValue(side, out int now) && now == away)
			return false;
		bool isNew = !enemies.ContainsKey(side);
		enemies[side] = away;
		return isNew;
	}

	/// <param name="grudge">Seconds until the place forgives. 0 forgives at once.</param>
	public bool MakePeace(string side, int grudge)
	{
		if (!enemies.Remove(side))
			return false;
		if (grudge > 0)
			grudges[side] = grudge;
		return true;
	}

	public bool Forgive(string side) => grudges.Remove(side);

	/// <summary>Call once per second.</summary>
	/// <param name="isNear">Whether this side is still at the place.</param>
	/// <param name="patience">A war ends when the enemy has been away for so many seconds.</param>
	/// <returns>True when somebody became a friend again or was forgiven.</returns>
	public bool Tick(System.Func<string, bool> isNear, int patience, int grudge)
	{
		bool changed = false;
		foreach ((string side, int away) in enemies.ToList())
		{
			if (away == Lasting)
				continue;
			int now = isNear(side) ? 0 : away + 1;
			enemies[side] = now;
			if (now >= patience)
				changed |= MakePeace(side, grudge);
		}
		foreach ((string side, int left) in grudges.ToList())
		{
			if (left > 1)
				grudges[side] = left - 1;
			else
				changed |= grudges.Remove(side);
		}
		return changed;
	}

	// To save it.

	public (List<string> Sides, List<int> Times) SaveEnemies() => (enemies.Keys.ToList(), enemies.Values.ToList());
	public (List<string> Sides, List<int> Times) SaveGrudges() => (grudges.Keys.ToList(), grudges.Values.ToList());

	public void Load(IEnumerable<(string, int)> savedEnemies, IEnumerable<(string, int)> savedGrudges)
	{
		enemies.Clear();
		grudges.Clear();
		foreach ((string side, int time) in savedEnemies)
			enemies[side] = time;
		foreach ((string side, int time) in savedGrudges)
			grudges[side] = time;
	}
}

/// <summary>How somebody is hurt.</summary>
public enum Attack
{
	/// <summary>Swinging a weapon.</summary>
	Swing,
	/// <summary>Something that a weapon shot and that flies where it was aimed.</summary>
	Shot,
	/// <summary>Minions and sentries, which choose by themselves.</summary>
	Summon,
	/// <summary>Finds its target by itself.</summary>
	Homing,
	/// <summary>Hurts everything around.</summary>
	Blast,
	/// <summary>Everything that a player did not do directly, for example the splinters of a shot.</summary>
	Indirect,
}

public static class AttackRules
{
	/// <summary>An enemy is only hurt by what was meant for them. The others need the target to be marked, as with a whip.</summary>
	public static bool IsMeant(Attack attack, bool isMarked) => attack is Attack.Swing or Attack.Shot || isMarked;
}
