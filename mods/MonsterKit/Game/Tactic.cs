using System.Collections.Generic;
using System.Runtime.InteropServices;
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
			if (monster is not ICoordinatedMonster { Traits.Tactic: Tactic tactic })
				continue;
			foreach (Station station in tactic.Stations)
			{
				if (All.Contains(station))
					continue;
				station.Number = All.Count;
				All.Add(station);
			}
		}
		if (All.Count > byte.MaxValue + 1)
			throw new System.InvalidOperationException($"MonsterKit supports at most 256 stations, not {All.Count}.");
	}

	public override void Unload() => All.Clear();
}

/// <summary>One squad that carries out a tactic. Exists on the server only.</summary>
internal sealed class JointAttack(Tactic tactic)
{
	private readonly Maneuver maneuver = new(tactic.Timing);
	private readonly List<NPC> members = new();
	private readonly List<(MonsterKey, bool)> state = new();
	private int target = -1;

	public Station StationFor(int member) => member < tactic.Stations.Count ? tactic.Stations[member] : null;

	/// <summary>Call for every living member, then <see cref="Update"/>.</summary>
	public void Report(NPC npc, MonsterKey key, bool ready)
	{
		members.Add(npc);
		state.Add((key, ready));
	}

	public void Update()
	{
		if (members.Count > 0)
		{
			if (target < 0 || Main.player[target] is not { active: true, dead: false })
				target = FindPlayer(members[0]);
			if (target >= 0)
				maneuver.Update(CollectionsMarshal.AsSpan(state));
		}
		members.Clear();
		state.Clear();
	}

	public Order OrderFor(MonsterKey monster, Station station)
		=> target < 0 || station == null ? default : new Order(maneuver.RoleOf(monster), target, station.Number);

	private static int FindPlayer(NPC npc)
	{
		int player = Player.FindClosest(npc.position, npc.width, npc.height);
		return Main.player[player] is { active: true, dead: false } ? player : -1;
	}
}
