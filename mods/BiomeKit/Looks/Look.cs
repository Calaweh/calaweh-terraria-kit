using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace BiomeKit.Looks;

/// <summary>
/// What a biome looks and sounds like. Everything can be left out, and then it stays as it is.
/// When several biomes are at one place, the game takes each thing from the one with the highest <see cref="Priority"/>, and then from the strongest.
/// </summary>
public sealed record Look
{
	/// <summary>Bosses and events of the game are above biomes, so their music goes on.</summary>
	public SceneEffectPriority Priority { get; init; } = SceneEffectPriority.BiomeMedium;

	/// <summary>Such as Terraria.ID.MusicID.Eerie. -1 leaves it as it is.</summary>
	public int Music { get; init; } = -1;

	/// <summary>For pictures of the game, <see cref="Biomes.Biome.SurfacePictures"/> is shorter.</summary>
	public ModSurfaceBackgroundStyle Surface { get; init; }

	/// <summary>For pictures of the game, <see cref="Biomes.Biome.UndergroundPictures"/> is shorter.</summary>
	public ModUndergroundBackgroundStyle Underground { get; init; }

	public ModWaterStyle Water { get; init; }

	/// <summary>The path of a picture of 115 by 65 pixels behind the map, or null.</summary>
	public string Map { get; init; }

	/// <summary>The daylight is multiplied with it where the biome is strongest. White changes nothing.</summary>
	public Color Light { get; init; } = Color.White;

	/// <summary>Things that float in the air. All together make at most <see cref="Mote.Most"/> in a second.</summary>
	public IReadOnlyList<Mote> Air { get; init; } = Array.Empty<Mote>();

	/// <summary>What a torch and a campfire become here. -1 leaves them.</summary>
	public int Torch { get; init; } = -1;

	/// <inheritdoc cref="Torch"/>
	public int Campfire { get; init; } = -1;
}

/// <summary>A kind of dust in the air.</summary>
/// <param name="Dust">Such as Terraria.ID.DustID.Snow.</param>
/// <param name="PerSecond">On the whole screen, where the biome is strongest.</param>
public sealed record Mote(int Dust, float PerSecond)
{
	public const int Most = 60;

	/// <summary>Pixels in an update. The wind is added.</summary>
	public Vector2 Drift { get; init; }
	public float Scale { get; init; } = 1;
	public Color Color { get; init; }
	public int Alpha { get; init; } = 80;
	public bool Falls { get; init; }
}
