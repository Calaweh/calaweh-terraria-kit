using System;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

public static class Simulation
{
	/// <summary>Moves every monster once, all based on the same starting positions.</summary>
	/// <param name="own">What each monster wants apart from the flock.</param>
	public static MonsterState[] Move(MonsterState[] monsters, FlockRules rules, float maxSpeed, Func<MonsterState, Vector2> own = null)
	{
		var next = new MonsterState[monsters.Length];
		for (int i = 0; i < monsters.Length; i++)
		{
			Vector2 change = Flock.Steer(monsters, i, rules) + (own?.Invoke(monsters[i]) ?? Vector2.Zero);
			Vector2 velocity = Steering.Limit(monsters[i].Velocity + change, maxSpeed);
			next[i] = monsters[i] with { Position = monsters[i].Position + velocity, Velocity = velocity };
		}
		return next;
	}
}
