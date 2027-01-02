using System;
using System.Collections.Generic;
using BiomeKit.Biomes;
using Microsoft.Xna.Framework;
using Terraria;

namespace BiomeKit.Hazards;

/// <summary>How much of each hazard somebody has now.</summary>
public sealed class Levels
{
	private float[] levels = Array.Empty<float>(), targets = Array.Empty<float>();

	public float this[Hazard hazard] => hazard != null && hazard.Type < levels.Length ? levels[hazard.Type] : 0;

	/// <summary>Whether there is anything at all.</summary>
	public bool Any { get; private set; }

	internal void Clear()
	{
		Array.Clear(levels);
		Array.Clear(targets);
		Any = false;
	}

	/// <summary>Looks at the surroundings and at what protects. Several biomes do not add up: the strongest counts.</summary>
	internal void Aim(Reading reading, Entity who, Affected kind)
	{
		IReadOnlyList<BiomeContent> all = BiomeContent.All<Hazard>();
		if (levels.Length != all.Count)
			(levels, targets) = (new float[all.Count], new float[all.Count]);
		Array.Clear(targets);
		Point tile = who.Center.ToTileCoordinates();
		IReadOnlyList<BiomeContent> biomes = BiomeContent.All<Biome>();
		for (int i = 0; i < biomes.Count; i++)
		{
			var biome = (Biome)biomes[i];
			float strength = reading.Active(biome);
			if (strength <= 0 || who is NPC npc && biome.IsHome(npc))
				continue;
			Aim(biome, strength, tile, kind);
			if (biome is not Layer layer)
				continue;
			foreach (Layer above in layer.Above) // Who is here has come through all of it.
				Aim(above, 1, tile, kind);
		}
		for (int i = 0; i < targets.Length; i++)
		{
			if (targets[i] > 0)
				targets[i] = Math.Min(1, targets[i]) * (1 - ((Hazard)all[i]).ResistanceOf(who));
		}
	}

	private void Aim(Biome biome, float strength, Point tile, Affected kind)
	{
		if (!biome.HasHazards)
			return;
		foreach (Exposure exposure in biome.Exposures)
		{
			if ((exposure.To & kind) != 0 && exposure.When?.Invoke(tile) != false)
				targets[exposure.Hazard.Type] = Math.Max(targets[exposure.Hazard.Type], exposure.Amount * strength);
		}
	}

	/// <summary>Lets time pass.</summary>
	/// <param name="warned">Called when one has just reached the point of warning.</param>
	internal void Pass(float seconds, Action<Hazard> warned = null)
	{
		Any = false;
		for (int i = 0; i < levels.Length; i++)
		{
			(float now, float target) = (levels[i], targets[i]);
			if (now == 0 && target == 0)
				continue;
			var hazard = BiomeContent.Get<Hazard>(i);
			levels[i] = now < target ? Math.Min(target, now + seconds * target / hazard.RisesIn) : Math.Max(target, now - seconds / hazard.FallsIn);
			if (now < hazard.WarnAt && levels[i] >= hazard.WarnAt)
				warned?.Invoke(hazard);
			Any |= levels[i] > 0;
		}
	}

	/// <summary>All that are there.</summary>
	public IEnumerable<Hazard> All
	{
		get
		{
			for (int i = 0; i < levels.Length; i++)
			{
				if (levels[i] > 0)
					yield return BiomeContent.Get<Hazard>(i);
			}
		}
	}

	/// <summary>Life lost each second, and to which hazard most of it.</summary>
	internal float Loss(out Hazard worst)
	{
		(float sum, float most, worst) = (0, 0, null);
		for (int i = 0; i < levels.Length; i++)
		{
			if (levels[i] <= 0)
				continue;
			var hazard = BiomeContent.Get<Hazard>(i);
			float loss = hazard.LossAt(levels[i]);
			sum += loss;
			if (loss > most)
				(most, worst) = (loss, hazard);
		}
		return sum;
	}
}
