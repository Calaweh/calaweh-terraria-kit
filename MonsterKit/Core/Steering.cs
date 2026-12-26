using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>Changes in velocity that bring a monster to a goal.</summary>
public static class Steering
{
	/// <summary>Full speed towards the goal.</summary>
	/// <param name="offset">From the monster to the goal.</param>
	public static Vector2 Chase(Vector2 offset, Vector2 velocity, float maxSpeed, float acceleration)
	{
		float distance = offset.Length();
		Vector2 wanted = distance > 0.01f ? offset * (maxSpeed / distance) : Vector2.Zero;
		return Limit(wanted - velocity, acceleration);
	}

	/// <summary>Slows down near the goal and then moves along with it.</summary>
	public static Vector2 Arrive(Vector2 offset, Vector2 goalVelocity, Vector2 velocity, float maxSpeed, float acceleration)
		=> Limit(Limit(offset * 0.05f + goalVelocity, maxSpeed) - velocity, acceleration);

	public static Vector2 Limit(Vector2 vector, float length)
		=> vector.LengthSquared() > length * length ? vector * (length / vector.Length()) : vector;
}
