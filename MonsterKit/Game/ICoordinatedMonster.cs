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
	/// <summary>Read every update, so return the same object each time.</summary>
	MonsterTraits Traits { get; }
}

/// <summary>What a kind of monster listens to. Leave everything out for a monster that acts alone.</summary>
public sealed record MonsterTraits
{
	/// <summary>Monsters of the same type with these rules influence each other.</summary>
	public FlockRules? Flock { get; init; }

	/// <summary>The director decides who attacks and who surrounds.</summary>
	public bool ObeysDirector { get; init; }

	/// <summary>How many followers appear together with this monster, which leads them.</summary>
	public int Followers { get; init; }

	/// <summary>The type of the followers, for example <c>ModContent.NPCType&lt;Wolf&gt;</c>. May be the leader's own type.</summary>
	public Func<int> FollowerType { get; init; }

	/// <summary>Followers of different types. Replaces <see cref="Followers"/> and <see cref="FollowerType"/>.</summary>
	public Func<int>[] Party { get; init; }

	/// <summary>The squad attacks together in this way. Without followers the monster carries it out alone.</summary>
	public Tactic Tactic { get; init; }

	/// <summary>What this monster itself does when a tactic says strike.</summary>
	public IAttack Attack { get; init; }

	internal int FollowerCount => Party?.Length ?? Followers;

	public LeaderLost WhenLeaderLost { get; init; }

	/// <summary>A trained brain that moves this monster whenever it goes for a player.</summary>
	public Func<Brain> Brain { get; init; }
}
