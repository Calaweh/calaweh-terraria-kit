using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MonsterKit.Core;

namespace MonsterKit.Training;

/// <summary>
/// Trains the learning monster with the cross-entropy method: try many random brains, keep the best,
/// and look for new ones around them. It starts from a brain that simply chases, because random brains
/// almost never reach the player and only learn to stay away. The same seed always gives the same result.
/// </summary>
public static class Program
{
	private const int Candidates = 120;
	private const int Kept = 15;
	private const int Fights = 12;
	private const int UnseenSeed = 1_000_000_000;

	public static void Main(string[] args)
	{
		string file = args[0];
		int generations = args.Length > 1 ? int.Parse(args[1]) : 200;
		var random = new Random(1);
		float[] mean = Brain.ChaseWeights();
		var spread = Enumerable.Repeat(0.3f, Brain.WeightCount).ToArray();

		Console.WriteLine($"straight chase:  {Arena.Play(Arena.StraightChase, UnseenSeed, 1000)}");
		for (int generation = 0; generation < generations; generation++)
		{
			var candidates = Enumerable.Range(0, Candidates).Select(_ => mean.Select((m, i) => m + spread[i] * Gaussian(random)).ToArray()).ToArray();
			var scores = new double[Candidates];
			// Everyone fights the same players, so luck does not decide who is kept.
			int seed = generation * Fights;
			Parallel.For(0, Candidates, i => scores[i] = Arena.Play(new Brain(candidates[i]).Decide, seed, Fights).Score);

			var best = Enumerable.Range(0, Candidates).OrderByDescending(i => scores[i]).ThenBy(i => i).Take(Kept).Select(i => candidates[i]).ToArray();
			// Extra spread that shrinks over time keeps the search from settling too early.
			float extra = 0.05f * Math.Max(0, 1 - generation / (generations * 0.8f));
			for (int w = 0; w < mean.Length; w++)
			{
				float average = best.Average(b => b[w]);
				spread[w] = MathF.Sqrt(best.Average(b => (b[w] - average) * (b[w] - average))) + extra;
				mean[w] = average;
			}

			if (generation % 40 == 39)
				Console.WriteLine($"generation {generation + 1,4}: {Arena.Play(new Brain(mean).Decide, UnseenSeed, 1000)}");
		}

		var bytes = new byte[mean.Length * sizeof(float)];
		Buffer.BlockCopy(mean, 0, bytes, 0, bytes.Length);
		File.WriteAllBytes(file, bytes);
	}

	private static float Gaussian(Random random)
		=> MathF.Sqrt(-2 * MathF.Log(1 - random.NextSingle())) * MathF.Cos(2 * MathF.PI * random.NextSingle());
}
