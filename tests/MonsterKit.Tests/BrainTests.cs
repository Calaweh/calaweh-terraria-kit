using System;
using System.IO;
using Microsoft.Xna.Framework;
using MonsterKit.Core;
using MonsterKit.Training;

namespace MonsterKit.Tests;

public static class BrainTests
{
	// Fights that were not used in training.
	private const int UnseenSeed = 2_000_000_000;

	private static readonly Brain Hunter = Read("hunter.weights");

	private static Brain Read(string file) => Brain.FromBytes(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file)));

	[Test("F11")]
	public static void Learned_hunter_beats_flying_straight_at_the_player() => BeatsStraightChase(Hunter, Arena.Hunter);

	[Test("F15")]
	public static void Learned_glider_beats_flying_straight_at_the_player() => BeatsStraightChase(Read("glider.weights"), Arena.Glider);

	private static void BeatsStraightChase(Brain brain, Arena.Body body)
	{
		Arena.Result learned = Arena.Play(brain.Decide, body, UnseenSeed, 400), chase = Arena.Play(Arena.StraightChase, body, UnseenSeed, 400);
		Console.WriteLine($"     touches per fight: learned {learned.Touches:F1}, straight chase {chase.Touches:F1}; times shot: {learned.TimesShot:F1} and {chase.TimesShot:F1}");
		Check.True(learned.Touches >= chase.Touches * 1.2, "must touch the player at least 20% more often");
		Check.True(learned.TimesShot <= chase.TimesShot, "must not be shot more often");
	}

	[Test("F11")]
	public static void Same_situation_gives_the_same_decision()
	{
		var senses = new Senses(new Vector2(1, 2), new Vector2(300, -40), new Vector2(5, 0), new Vector2(50, 50), new Vector2(-8, -8));
		Check.Equal(Hunter.Decide(senses), Hunter.Decide(senses), "decision");
	}

	[Test("F11")]
	public static void Extreme_situations_give_a_usable_direction()
	{
		foreach (float size in new[] { 0f, 1e-6f, 1e6f })
		{
			var far = new Vector2(size, -size);
			foreach (Vector2? bullet in new Vector2?[] { null, Vector2.Zero, far })
			{
				Vector2 decision = Hunter.Decide(new Senses(far, far, far, bullet, far));
				Check.True(decision.Length() <= 1.0001f, $"direction {decision} is too long or not a number");
			}
		}
	}

	[Test("F11")]
	public static void Wrong_number_of_weights_is_refused()
	{
		try
		{
			_ = new Brain(new float[Brain.WeightCount - 1]);
		}
		catch (ArgumentException)
		{
			return;
		}
		throw new Exception("accepted a damaged file");
	}
}
