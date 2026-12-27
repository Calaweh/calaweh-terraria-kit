using System;
using MonsterKit.Core;

namespace MonsterKit.Game;

/// <summary>
/// Add this to any ModNPC, from any mod, to let MonsterKit coordinate it:
/// <code>
/// public class Wolf : ModNPC, ICoordinatedMonster
/// {
/// 	private static readonly MonsterTraits Wolves = new() { Flock = new FlockRules(), ObeysDirector = true };
/// 	public MonsterTraits Traits => Wolves;
/// 	public override void AI() => Movement.Walk(NPC, maxSpeed: 4, acceleration: 0.2f);
/// }
/// </code>
/// </summary>
public interface ICoordinatedMonster
{
	/// <summary>What the monster is by itself. Read every update, so return the same object each time.</summary>
	MonsterTraits Traits { get; }
}

/// <summary>
/// What a kind of monster is made of. Five independent questions, so every answer goes with every other.
/// Leave everything out for a monster that acts alone and runs straight at the nearest player.
/// </summary>
public sealed record MonsterTraits
{
	// 1. Who commands it? With several, the first of these that has something to say: its squad's tactic, the director's
	// attack order, its leader, the director. See Commander.

	/// <summary>The director decides who attacks and who surrounds.</summary>
	public bool ObeysDirector { get; init; }

	/// <summary>How many followers appear together with this monster, which leads them.</summary>
	public int Followers { get; init; }

	/// <summary>The type of the followers, for example <c>ModContent.NPCType&lt;Wolf&gt;</c>. May be the leader's own type.</summary>
	public Func<int> FollowerType { get; init; }

	/// <summary>Followers of different types. Replaces <see cref="Followers"/> and <see cref="FollowerType"/>.</summary>
	public Func<int>[] Party { get; init; }

	public LeaderLost WhenLeaderLost { get; init; }

	/// <summary>The squad attacks together in this way. Without followers the monster carries it out alone.</summary>
	public Tactic Tactic { get; init; }

	// 2. Do its neighbours influence it?

	/// <summary>Monsters of the same type with these rules influence each other.</summary>
	public FlockRules? Flock { get; init; }

	// 3. How does it go for a player?

	/// <summary>A trained brain instead of the straight way.</summary>
	public Func<Brain> Brain { get; init; }

	// 4. What does it do when a tactic says strike?

	/// <summary>Without one it goes for the player, as always.</summary>
	public IAttack Attack { get; init; }

	// 5. What does it become when it meets others?

	/// <summary>Its team. MonsterKit then changes the logic of the monster while it lives, see <see cref="Strategy"/>.</summary>
	public Together Together { get; init; }

	/// <summary>The same monster while it uses another logic.</summary>
	internal MonsterTraits With(Strategy strategy) => strategy switch
	{
		Strategy.Directed => this with { ObeysDirector = true },
		Strategy.Flock => this with { Flock = Together?.Flock },
		Strategy.Brain => this with { Brain = Together?.Brain },
		_ => this,
	};

	internal int FollowerCount => Party?.Length ?? (FollowerType == null ? 0 : Followers);

	/// <summary>What the author of this monster probably did not mean, or null.</summary>
	internal string Mistake()
	{
		if (Followers > 0 && Party == null && FollowerType == null)
			return "Followers needs a FollowerType. It appears without followers.";
		if (Party != null && (Followers > 0 || FollowerType != null))
			return "Party replaces Followers and FollowerType, which do nothing here.";
		if (Tactic is { Stations.Count: 0 })
			return "its Tactic has no stations, so nobody takes part.";
		if (Tactic != null && Tactic.Stations.Count > FollowerCount + 1)
			return $"its Tactic has {Tactic.Stations.Count} stations for {FollowerCount + 1} monsters.";
		if (Together != null && Together.Team.KindOf(Together.Role) < 0)
			return $"its team has no role \"{Together.Role}\", only {string.Join(", ", Together.Team.Roles)}.";
		if (Together != null && Tactic == null && Attack == null)
			return "it is in a team but has no Attack, so it only flies at the player when the others strike.";
		return null;
	}
}
