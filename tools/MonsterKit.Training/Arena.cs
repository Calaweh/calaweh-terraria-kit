using System;
using Microsoft.Xna.Framework;
using MonsterKit.Core;

namespace MonsterKit.Training;

/// <summary>
/// A simplified fight: one flying monster against a player who runs, jumps and shoots.
/// A good monster touches the player often and is rarely shot.
/// </summary>
public static class Arena
{
	/// <summary>How the monster moves. A brain only suits the body that it was trained with.</summary>
	public readonly record struct Body(float MaxSpeed, float Acceleration);

	public static readonly Body Hunter = new(6, 0.25f), Glider = new(7, 0.3f);

	private const int Updates = 900;
	private const int ShotInterval = 40;
	private const int BulletLife = 90;
	private const float BulletSpeed = 10;

	public delegate Vector2 Pilot(in Senses senses);

	/// <summary>What a simple hand-written monster does.</summary>
	public static Vector2 StraightChase(in Senses senses)
		=> senses.Player.Length() > 0.01f ? Vector2.Normalize(senses.Player) : Vector2.Zero;

	/// <summary>Averages per fight.</summary>
	/// <param name="Distance">Average distance to the player, counted as at most 1000.</param>
	public readonly record struct Result(double Touches, double TimesShot, double Distance)
	{
		/// <summary>Distance counts, because otherwise staying away and never being shot is the best plan.</summary>
		/// <param name="caution">How bad it is to be shot, compared with how good it is to touch the player. With 1 or more it stays away.</param>
		public double Score(double caution) => Touches - caution * TimesShot - Distance / 200;
	}

	public static Result Play(Pilot pilot, Body body, int firstSeed, int fights)
	{
		double touches = 0, shot = 0, distance = 0;
		for (int i = 0; i < fights; i++)
		{
			Result result = Fight(pilot, body, new Random(firstSeed + i));
			touches += result.Touches;
			shot += result.TimesShot;
			distance += result.Distance;
		}
		return new Result(touches / fights, shot / fights, distance / fights);
	}

	private static Result Fight(Pilot pilot, Body body, Random random)
	{
		Vector2 player = Vector2.Zero, playerVelocity = Vector2.Zero;
		float angle = random.NextSingle() * MathF.PI;
		Vector2 monster = new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * (300 + random.Next(300)), velocity = Vector2.Zero;
		Span<(Vector2 Position, Vector2 Velocity, int Life)> bullets = stackalloc (Vector2, Vector2, int)[BulletLife / ShotInterval + 1];
		bool flees = random.Next(2) == 0;
		int direction = 1, untilTurn = 0, untilTouch = 0, nextBullet = 0;
		int touches = 0, shot = 0;
		double distance = 0;

		for (int update = 0; update < Updates; update++)
		{
			if (untilTurn-- <= 0)
			{
				untilTurn = random.Next(20, 90);
				direction = flees && random.Next(4) > 0 ? (player.X > monster.X ? 1 : -1) : random.Next(-1, 2);
			}
			playerVelocity.X += Math.Clamp(direction * 5 - playerVelocity.X, -0.3f, 0.3f);
			if (player.Y >= 0 && random.Next(50) == 0)
				playerVelocity.Y = -9;
			playerVelocity.Y = Math.Min(playerVelocity.Y + 0.4f, 10);
			player += playerVelocity;
			if (player.Y > 0)
			{
				player.Y = 0;
				playerVelocity.Y = 0;
			}

			if (update % ShotInterval == ShotInterval - 1)
			{
				Vector2 aim = monster - player;
				bullets[nextBullet] = (player, aim / Math.Max(aim.Length(), 1) * BulletSpeed, BulletLife);
				nextBullet = (nextBullet + 1) % bullets.Length;
			}

			Vector2? nearest = null;
			Vector2 nearestVelocity = Vector2.Zero;
			foreach (ref var bullet in bullets)
			{
				if (bullet.Life-- <= 0)
					continue;

				bullet.Position += bullet.Velocity;
				Vector2 offset = bullet.Position - monster;
				if (offset.Length() < 22)
				{
					shot++;
					bullet.Life = 0;
				}
				else if (nearest == null || offset.LengthSquared() < nearest.Value.LengthSquared())
				{
					nearest = offset;
					nearestVelocity = bullet.Velocity;
				}
			}

			velocity += pilot(new Senses(velocity, player - monster, playerVelocity, nearest, nearestVelocity)) * body.Acceleration;
			if (velocity.Length() > body.MaxSpeed)
				velocity *= body.MaxSpeed / velocity.Length();
			monster += velocity;
			if (monster.Y > 0)
			{
				monster.Y = 0;
				velocity.Y = 0;
			}

			distance += Math.Min(Vector2.Distance(monster, player), 1000);

			// After a touch the player cannot be hurt for a while, as in the game.
			if (untilTouch-- <= 0 && Vector2.Distance(monster, player) < 30)
			{
				touches++;
				untilTouch = 40;
			}
		}
		return new Result(touches, shot, distance / Updates);
	}
}
