using System;
using System.Collections.Generic;
using System.Linq;

namespace BiomeKit.Biomes;

/// <summary>Which biomes are at a place or around a player, and how strong each is, from 0 to 1.</summary>
public sealed class Reading
{
	private const float Least = 0.01f, Unknown = -1, Busy = -2;

	private float[] strengths = Array.Empty<float>();
	private float[] values = Array.Empty<float>();
	private bool[] covered = Array.Empty<bool>();
	private bool isStale; // Somebody else has told the numbers.

	/// <summary>0 when it is not there.</summary>
	public float this[Biome biome] => biome != null && biome.Type < strengths.Length ? strengths[biome.Type] : 0;

	public bool In(Biome biome) => this[biome] > 0;

	/// <summary>It is there, but another one has taken its place, see <see cref="Biome.Covers"/>.</summary>
	public bool IsCovered(Biome biome) => biome != null && biome.Type < covered.Length && Fresh()[biome.Type];

	private bool[] Fresh()
	{
		if (isStale)
			Cover();
		isStale = false;
		return covered;
	}

	/// <summary>How strong its own parts are: 0 when it is covered.</summary>
	public float Active(Biome biome) => IsCovered(biome) ? 0 : this[biome];

	public bool In<T>() where T : Biome => In(Terraria.ModLoader.ModContent.GetInstance<T>());

	/// <summary>All that are there, in the order in which they were added.</summary>
	public IEnumerable<Biome> All
	{
		get
		{
			for (int i = 0; i < strengths.Length; i++)
			{
				if (strengths[i] > 0)
					yield return BiomeContent.Get<Biome>(i);
			}
		}
	}

	internal int Count => strengths.Length;

	internal void Set(int biome, float strength)
	{
		Grow();
		if (biome >= 0 && biome < strengths.Length)
			strengths[biome] = strength;
		isStale = true;
	}

	internal void Clear()
	{
		Array.Clear(strengths);
		Array.Clear(covered);
	}

	private void Grow()
	{
		int count = BiomeContent.All<Biome>().Count;
		if (strengths.Length != count)
		{
			Array.Resize(ref strengths, count);
			Array.Resize(ref values, count);
			Array.Resize(ref covered, count);
		}
	}

	/// <summary>Looks at everything again. What was there before stays a little longer at the edge.</summary>
	internal void Update(Func<Reading, Spot> look)
	{
		Grow();
		Array.Fill(values, Unknown);
		Spot spot = look(this);
		IReadOnlyList<BiomeContent> all = BiomeContent.All<Biome>();
		for (int i = 0; i < values.Length; i++)
		{
			var biome = (Biome)all[i];
			float value = ValueOf(biome, spot), border = strengths[i] > 0 ? Trait.Border - biome.Slack : Trait.Border;
			strengths[i] = value < border ? 0 : Math.Clamp((value - Trait.Border) / (1 - Trait.Border), Least, 1);
		}
		foreach (Layer layer in Layers)
		{
			if (strengths[layer.Type] <= 0)
				continue;
			foreach (Layer above in layer.Above)
				strengths[above.Type] = 0;
		}
		Cover();
	}

	private void Cover()
	{
		Array.Clear(covered);
		foreach (Biome biome in Covering)
		{
			if (strengths[biome.Type] <= 0)
				continue;
			foreach (Biome below in biome.Covers)
			{
				if (below != biome)
					covered[below.Type] = true;
			}
		}
	}

	// Few biomes are like that, so they are only looked for once.
	private static List<Layer> layers;
	private static List<Biome> covering;
	private static List<Layer> Layers => layers ??= BiomeContent.All<Biome>().OfType<Layer>().ToList();
	private static List<Biome> Covering => covering ??= BiomeContent.All<Biome>().Cast<Biome>().Where(biome => biome.Covers.Any()).ToList();

	/// <summary>After biomes were added or replaced.</summary>
	internal static void Forget()
	{
		(layers, covering) = (null, null);
		Life.Sprouts.Forget();
	}

	/// <summary>The numbers behind the answer, for players who want to know why.</summary>
	internal string Explain(Biome biome, Terraria.Player player) => biome.Trait.Explain(Spot.Of(player, this));

	/// <summary>The trait of one biome. Biomes may depend on others, but not in a circle.</summary>
	internal float ValueOf(Biome biome, Spot spot)
	{
		ref float value = ref values[biome.Type];
		if (value == Busy)
			throw new InvalidOperationException($"The trait of {biome} depends on itself.");
		if (value == Unknown)
		{
			value = Busy;
			float found = biome.ValueAt(spot);
			values[biome.Type] = float.IsNaN(found) ? 0 : found;
			return values[biome.Type];
		}
		return value;
	}
}
