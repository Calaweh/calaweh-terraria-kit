using System;
using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>Distances in pixels, forces in pixels per update squared.</summary>
public readonly record struct FlockRules(
	float ViewDistance = 240,
	float PersonalSpace = 64,
	float Separation = 0.3f,
	float Alignment = 0.05f,
	float Cohesion = 0.001f,
	float MaxForce = 0.4f)
{
	public FlockRules() : this(240) { }
}

/// <summary>Boids: every monster influences those near it, and nobody is in charge.</summary>
public static class Flock
{
	/// <summary>The change in velocity for the monster at <paramref name="self"/>.</summary>
	public static Vector2 Steer(ReadOnlySpan<MonsterState> monsters, int self, in FlockRules rules)
	{
		MonsterState me = monsters[self];
		if (me.Flock == 0)
			return Vector2.Zero;

		Vector2 apart = Vector2.Zero, velocity = Vector2.Zero, position = Vector2.Zero;
		int seen = 0;
		for (int i = 0; i < monsters.Length; i++)
		{
			ref readonly MonsterState other = ref monsters[i];
			if (i == self || other.Flock != me.Flock)
				continue;
			Vector2 away = me.Position - other.Position;
			float squared = away.LengthSquared();
			if (squared > rules.ViewDistance * rules.ViewDistance)
				continue;

			seen++;
			velocity += other.Velocity;
			position += other.Position - me.Position;
			if (squared < rules.PersonalSpace * rules.PersonalSpace)
			{
				float distance = MathF.Sqrt(squared);
				// Two monsters on the same spot have no direction between them, so the slot decides who goes where.
				Vector2 direction = distance > 0.01f ? away / distance : new Vector2(me.Key.Slot < other.Key.Slot ? -1 : 1, 0);
				apart += direction * (1 - distance / rules.PersonalSpace);
			}
		}
		if (seen == 0)
			return Vector2.Zero;

		Vector2 force = apart * rules.Separation + (velocity / seen - me.Velocity) * rules.Alignment + position / seen * rules.Cohesion;
		float length = force.Length();
		return length > rules.MaxForce ? force * (rules.MaxForce / length) : force;
	}
}
