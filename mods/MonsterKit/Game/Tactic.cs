using System.Collections.Generic;
using Microsoft.Xna.Framework;
using MonsterKit.Core;
using Terraria;
using Terraria.ModLoader;

namespace MonsterKit.Game;

/// <summary>A place relative to the player where a member waits for the others.</summary>
public sealed class Station(float x, float y)
{
	public Vector2 Offset { get; } = new(x, y);

	/// <summary>The same on all computers, so an order only needs this number.</summary>
	internal int Number { get; set; }
}

/// <summary>
/// A joint attack. Belongs to the leader's <see cref="MonsterTraits"/>. The first station is the leader's, the others belong to
/// the followers in the order of <see cref="MonsterTraits.Party"/>.
/// </summary>
public sealed class Tactic(Timing timing, params Station[] stations)
{
	public Timing Timing => timing;
	public IReadOnlyList<Station> Stations => stations;

	/// <summary>The number of the station of one member, or -1 when there are more members than stations.</summary>
	internal int StationFor(int member) => member < stations.Length ? stations[member].Number : -1;
}

/// <summary>Numbers all stations. All computers load the same mods in the same order, so the numbers agree.</summary>
internal sealed class StationList : ModSystem
{
	private static readonly List<Station> All = new();

	public static Station Get(int number) => number < All.Count ? All[number] : null;

	public override void PostSetupContent()
	{
		All.Clear();
		foreach (ModNPC monster in ModContent.GetContent<ModNPC>())
		{
			if (monster is not ICoordinatedMonster { Traits: MonsterTraits traits })
				continue;
			Add(traits.Tactic);
			Add(traits.Together?.Team.Tactic);
			traits.Together?.Team.UpdateStations();
		}
		if (All.Count > byte.MaxValue + 1)
			throw new System.InvalidOperationException($"MonsterKit supports at most 256 stations, not {All.Count}.");
	}

	private static void Add(Tactic tactic)
	{
		foreach (Station station in tactic?.Stations ?? System.Array.Empty<Station>())
		{
			if (All.Contains(station))
				continue;
			station.Number = All.Count;
			All.Add(station);
		}
	}

	/// <summary>Called by HotReload after a change while the game runs, because changed traits have new stations.</summary>
	public void HotReloaded() => PostSetupContent();

	public override void Unload() => All.Clear();
}
