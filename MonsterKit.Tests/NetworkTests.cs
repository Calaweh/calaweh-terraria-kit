using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Tests;

/// <summary>
/// Clients move monsters themselves between messages from the server. With a delay they see their own player earlier
/// than the server does, so the monsters drift apart until the next message puts them back.
/// </summary>
public static class NetworkTests
{
	// 100 ms there and back.
	private const int Delay = 6;

	[Test("N7")]
	public static void Corrections_stay_small_with_100_ms_delay()
	{
		const float threeTiles = 48;
		float flock = Correction(Sync.Interval, true, 0.95), alone = Correction(Sync.Interval, false, 0.95);
		Console.WriteLine($"     95% of corrections are under {flock:F0} pixels in a flock and {alone:F0} when chasing alone");
		Check.True(Math.Max(flock, alone) <= threeTiles, "monsters visibly jump");
	}

	private static float Correction(int interval, bool flock, double part)
	{
		var random = new Random(3);
		var players = PlayerPath(random, 3000 + Delay);
		var server = Enumerable.Range(0, 40).Select(i => new MonsterState(new MonsterKey(i, 1),
			new Vector2(random.Next(-600, 600), random.Next(-500, -100)), Vector2.Zero, flock ? 1 : 0)).ToArray();
		var client = server.ToArray();
		var corrections = new List<float>();

		for (int update = 0; update < 3000; update++)
		{
			server = Move(server, players[update]);
			client = Move(client, players[update + Delay]);
			for (int i = 0; i < server.Length; i++)
			{
				if ((update + i * 7) % interval != 0)
					continue;
				corrections.Add(Vector2.Distance(server[i].Position, client[i].Position));
				client[i] = server[i];
			}
		}
		corrections.Sort();
		return corrections[(int)((corrections.Count - 1) * part)];
	}

	private static MonsterState[] Move(MonsterState[] monsters, Vector2 player) => Simulation.Move(monsters, new FlockRules(), maxSpeed: 5,
		m => Steering.Chase(player - m.Position, m.Velocity, 5, m.Flock == 0 ? 0.2f : 0.08f));

	// Runs left and right and jumps.
	private static Vector2[] PlayerPath(Random random, int updates)
	{
		var path = new Vector2[updates];
		Vector2 position = Vector2.Zero, velocity = Vector2.Zero;
		int direction = 1;
		for (int i = 0; i < updates; i++)
		{
			if (random.Next(60) == 0)
				direction = random.Next(-1, 2);
			velocity.X += Math.Clamp(direction * 5 - velocity.X, -0.3f, 0.3f);
			velocity.Y = position.Y >= 0 && random.Next(50) == 0 ? -9 : velocity.Y + 0.4f;
			position += velocity;
			if (position.Y > 0)
				position.Y = velocity.Y = 0;
			path[i] = position;
		}
		return path;
	}
}
