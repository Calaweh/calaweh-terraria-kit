using System;
using System.Collections.Generic;
using System.Linq;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit;

/// <summary>
/// What other mods can ask with <see cref="Mod.Call"/>, without a reference to BiomeKit. Only types of the game and of .NET go in and out, and a biome is named by its key.
/// The commands and their names never change; new ones may be added. A wrong call says in the log what is wrong and returns null.
/// </summary>
internal static class Calls
{
	private static readonly (string Usage, Func<object[], object> Answer)[] commands =
	{
		("Biomes, Player player -> Dictionary<string, float>: how strong each biome around them is", given => given is [_, Player player] ? Show(player.Biomes()) : null),
		("BiomesAt, Vector2 world -> Dictionary<string, float>, also where nobody is", given => given is [_, Vector2 world] ? Show(Ecology.At(world.ToTileCoordinates())) : null),
		("Hazards, Player player -> Dictionary<string, float>: what the surroundings do to them, from 0 to 1. Only on the computer of that player", given => given is [_, Player player] ? player.Hazards().All.ToDictionary(hazard => hazard.Key, hazard => player.Hazards()[hazard]) : null),
	};

	private static Dictionary<string, float> Show(Reading reading) => reading.All.ToDictionary(biome => biome.Key, biome => reading[biome]);

	public static object Answer(object[] given)
	{
		string name = given?.FirstOrDefault() as string;
		foreach ((string usage, Func<object[], object> answer) in commands)
		{
			if (!usage.StartsWith(name + ",", StringComparison.OrdinalIgnoreCase) || name == null)
				continue;
			if (answer(given) is object result)
				return result;
			ModContent.GetInstance<BiomeKit>().Logger.Error($"Mod.Call: wrong values. Usage: {usage}");
			return null;
		}
		ModContent.GetInstance<BiomeKit>().Logger.Error($"Mod.Call: there is no command \"{name}\". There are: {string.Join("; ", commands.Select(command => command.Usage))}");
		return null;
	}
}
