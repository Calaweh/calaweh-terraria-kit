using System;
using Microsoft.Xna.Framework;

namespace MonsterKit.Core;

/// <summary>What a learning monster knows. Positions are relative to the monster, in pixels.</summary>
/// <param name="Bullet">Position of the nearest dangerous projectile, or null.</param>
public readonly record struct Senses(Vector2 Velocity, Vector2 Player, Vector2 PlayerVelocity, Vector2? Bullet, Vector2 BulletVelocity);

/// <summary>
/// A small neural network that steers one monster. It is trained beforehand (see MonsterKit.Training) and never changes
/// during play, so its difficulty is the same for everyone and every computer calculates the same movement.
/// </summary>
public sealed class Brain
{
	private const int Inputs = 11;
	private const int Hidden = 16;
	private const int Outputs = 2;

	public const int WeightCount = (Inputs + 1) * Hidden + (Hidden + 1) * Outputs;

	private readonly float[] weights;

	public Brain(float[] weights)
	{
		if (weights.Length != WeightCount)
			throw new ArgumentException($"A brain needs {WeightCount} weights, not {weights.Length}.", nameof(weights));
		this.weights = weights;
	}

	/// <summary>Weights that fly straight at the player: a starting point for training.</summary>
	public static float[] ChaseWeights()
	{
		var weights = new float[WeightCount];
		for (int axis = 0; axis < Outputs; axis++)
		{
			// Hidden value "axis" repeats the direction to the player, and output "axis" repeats that. Index 0 is the constant.
			weights[axis * (Inputs + 1) + 1 + axis] = 1.5f;
			weights[Hidden * (Inputs + 1) + axis * (Hidden + 1) + 1 + axis] = 2;
		}
		return weights;
	}

	/// <summary>Reads weights saved as 32-bit floats.</summary>
	public static Brain FromBytes(byte[] bytes)
	{
		var weights = new float[bytes.Length / sizeof(float)];
		Buffer.BlockCopy(bytes, 0, weights, 0, weights.Length * sizeof(float));
		return new Brain(weights);
	}

	/// <summary>The direction to accelerate in, with a length of at most 1.</summary>
	public Vector2 Decide(in Senses senses)
	{
		Span<float> input = stackalloc float[Inputs];
		float distance = senses.Player.Length();
		// Direction and distance are separate, so far away the direction stays exact.
		Vector2 direction = distance > 0.01f ? senses.Player / distance : Vector2.Zero;
		input[0] = direction.X;
		input[1] = direction.Y;
		input[2] = distance / (distance + 200);
		input[3] = senses.Velocity.X / 8;
		input[4] = senses.Velocity.Y / 8;
		input[5] = senses.PlayerVelocity.X / 8;
		input[6] = senses.PlayerVelocity.Y / 8;
		if (senses.Bullet is Vector2 bullet)
		{
			float bulletDistance = bullet.Length();
			float near = 100 / (bulletDistance + 100);
			Vector2 bulletDirection = bulletDistance > 0.01f ? bullet / bulletDistance : Vector2.Zero;
			input[7] = bulletDirection.X * near;
			input[8] = bulletDirection.Y * near;
			input[9] = senses.BulletVelocity.X / 12 * near;
			input[10] = senses.BulletVelocity.Y / 12 * near;
		}

		Span<float> hidden = stackalloc float[Hidden];
		int w = 0;
		for (int h = 0; h < Hidden; h++)
		{
			float sum = weights[w++];
			for (int i = 0; i < Inputs; i++)
				sum += weights[w++] * input[i];
			hidden[h] = Tanh(sum);
		}

		Vector2 output;
		output.X = Output(hidden, ref w);
		output.Y = Output(hidden, ref w);
		float length = output.Length();
		return length > 1 ? output / length : output;
	}

	private float Output(ReadOnlySpan<float> hidden, ref int w)
	{
		float sum = weights[w++];
		foreach (float value in hidden)
			sum += weights[w++] * value;
		return Tanh(sum);
	}

	/// <summary>
	/// tanh, wrong by at most 0.0001. MathF.Tanh asks the operating system, whose answers differ in the last digits,
	/// and on Linux the switch between .NET and that library made a brain ten times slower.
	/// </summary>
	internal static float Tanh(float x)
	{
		x = Math.Clamp(x, -4.97f, 4.97f);
		float square = x * x;
		return x * (135135 + square * (17325 + square * (378 + square))) / (135135 + square * (62370 + square * (3150 + square * 28)));
	}
}
