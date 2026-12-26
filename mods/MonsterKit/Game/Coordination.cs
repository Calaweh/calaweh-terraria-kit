using System;
using System.Collections.Generic;
using MonsterKit.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Game;

/// <summary>Before monsters move, copies their state and, on the server, gives them their orders.</summary>
public class Coordination : ModSystem
{
	private static readonly MonsterState[] States = new MonsterState[Main.maxNPCs];
	private static readonly NPC[] Npcs = new NPC[Main.maxNPCs];
	private static readonly int[] IndexOfSlot = new int[Main.maxNPCs];
	private static readonly MonsterState[] Directed = new MonsterState[Main.maxNPCs];
	private static readonly PlayerState[] Players = new PlayerState[Main.maxPlayers];
	private static readonly List<Squad> Squads = new();
	private static readonly HashSet<JointAttack> Joint = new();

	// The object changes when the game reuses a slot, which tells a new monster from the old one.
	private static readonly ModNPC[] Known = new ModNPC[Main.maxNPCs];
	private static readonly int[] Spawns = new int[Main.maxNPCs];

	// Players who have finished joining, by index.
	private static readonly bool[] Joined = new bool[Main.maxPlayers];

	private static Director director;

	public static int Count { get; private set; }

	/// <summary>False when no more coordinated monsters may appear.</summary>
	public static bool HasRoom => Count < ModContent.GetInstance<MonsterKitConfig>().MaxMonsters;

	/// <summary>All coordinated monsters as they were at the start of this update.</summary>
	internal static ReadOnlySpan<MonsterState> Snapshot => States.AsSpan(0, Count);

	/// <summary>Position in <see cref="Snapshot"/>, or -1 for a monster that appeared during this update.</summary>
	internal static int IndexOf(NPC npc)
	{
		int index = IndexOfSlot[npc.whoAmI];
		return index < Count && Npcs[index] == npc && Known[npc.whoAmI] == npc.ModNPC ? index : -1;
	}

	public override void PostSetupContent()
	{
		// Vanilla sends monsters near a player up to twice per second, but never those that stand still. See Sync.Interval instead.
		foreach (ModNPC monster in ModContent.GetContent<ModNPC>())
		{
			if (monster is ICoordinatedMonster)
				NPCID.Sets.UsesMultiplayerProximitySyncing[monster.Type] = false;
		}
	}

	public override void ClearWorld()
	{
		Count = 0;
		Squads.Clear();
		Array.Clear(Known);
		Array.Clear(Npcs);
		Array.Clear(Joined);
		director = new Director(ModContent.GetInstance<MonsterKitConfig>().AttackersPerPlayer);
	}

	public override void Unload()
	{
		Squads.Clear();
		Joint.Clear();
		Array.Clear(Known);
		Array.Clear(Npcs);
		director = null;
	}

	public override void PreUpdateNPCs()
	{
		TakeSnapshot();
		if (Main.netMode == NetmodeID.MultiplayerClient || (Count == 0 && Squads.Count == 0))
			return;

		StartSquads();
		UpdateSquads();
		UpdateJointAttacks();
		UpdateDirector();

		for (int i = 0; i < Count; i++)
		{
			CoordinatedNPC monster = Npcs[i].GetGlobalNPC<CoordinatedNPC>();
			Order squadOrder = monster.Squad?.OrderFor(States[i].Key) ?? default;
			Order joint = monster.JointAttack?.OrderFor(States[i].Key, monster.Station) ?? default;
			monster.Give(Npcs[i], joint.Role != Role.Free ? joint : Order.Combine(director.OrderFor(States[i].Key), squadOrder));

			// The slot spreads the monsters over the interval. The regular message also reaches players who missed an order.
			bool review = (Main.GameUpdateCount + Npcs[i].whoAmI) % Sync.Interval == 0;
			ChooseTarget(Npcs[i], monster.Order, reconsider: review);
			if (review)
				Npcs[i].netUpdate = true;
		}

		if (Main.netMode == NetmodeID.Server)
			UpdateNewPlayers();
	}

	// The game sends all monsters early while a player is joining. Orders that change before the player is ready never reach them.
	private static void UpdateNewPlayers()
	{
		for (int player = 0; player < Main.maxPlayers; player++)
		{
			bool joined = Netplay.Clients[player].State == 10;
			if (joined && !Joined[player])
			{
				for (int i = 0; i < Count; i++)
					NetMessage.SendData(MessageID.SyncNPC, player, -1, null, Npcs[i].whoAmI);
			}
			Joined[player] = joined;
		}
	}

	// Vanilla's NPC.TargetClosest is not used here, because it also sends the monster to all players whenever it turns around.
	private static void ChooseTarget(NPC npc, Order order, bool reconsider)
	{
		int target = npc.target;
		if (order.Role is not (Role.Free or Role.Follow))
			target = order.Target;
		else if (reconsider || !npc.HasValidTarget)
			target = Player.FindClosest(npc.position, npc.width, npc.height);

		if (target == npc.target)
			return;

		npc.target = target;
		npc.netUpdate = true;
	}

	private static void TakeSnapshot()
	{
		Count = 0;
		for (int slot = 0; slot < Main.maxNPCs; slot++)
		{
			NPC npc = Main.npc[slot];
			if (npc.active && npc.ModNPC is ICoordinatedMonster)
				Add(npc);
		}
	}

	private static MonsterKey Add(NPC npc)
	{
		int slot = npc.whoAmI;
		if (Known[slot] != npc.ModNPC)
		{
			Known[slot] = npc.ModNPC;
			Spawns[slot]++;
		}

		var key = new MonsterKey(slot, Spawns[slot]);
		int flock = ((ICoordinatedMonster)npc.ModNPC).Traits.Flock == null ? 0 : npc.type;
		States[Count] = new MonsterState(key, npc.Center, npc.velocity, flock);
		Npcs[Count] = npc;
		IndexOfSlot[slot] = Count++;
		return key;
	}

	private static void StartSquads()
	{
		// Followers are added to the end while going through the list. They already have a squad, so they do not start another.
		for (int i = 0; i < Count; i++)
		{
			NPC leader = Npcs[i];
			MonsterTraits traits = ((ICoordinatedMonster)leader.ModNPC).Traits;
			CoordinatedNPC monster = leader.GetGlobalNPC<CoordinatedNPC>();
			if (traits.FollowerCount == 0 && traits.Tactic == null || monster.Squad != null)
				continue;

			var squad = new Squad(traits.WhenLeaderLost);
			squad.Join(States[i].Key);
			monster.Squad = squad;
			Squads.Add(squad);
			if (traits.Tactic != null)
			{
				monster.JointAttack = new JointAttack(traits.Tactic);
				monster.Station = monster.JointAttack.StationFor(0);
			}

			for (int n = 0; n < traits.FollowerCount && HasRoom; n++)
			{
				int slot = NPC.NewNPC(leader.GetSource_FromAI(), (int)leader.Center.X, (int)leader.Bottom.Y, traits.Party?[n]() ?? traits.FollowerType(), leader.whoAmI);
				if (slot >= Main.maxNPCs)
					break;

				NPC follower = Main.npc[slot];
				CoordinatedNPC member = follower.GetGlobalNPC<CoordinatedNPC>();
				member.Squad = squad;
				member.JointAttack = monster.JointAttack;
				member.Station = monster.JointAttack?.StationFor(n + 1);
				squad.Join(Add(follower));
			}
		}
	}

	private static void UpdateSquads()
	{
		for (int i = Squads.Count - 1; i >= 0; i--)
		{
			Squads[i].Update(Snapshot);
			if (Squads[i].Leader == null)
				Squads.RemoveAt(i);
		}
	}

	private static void UpdateJointAttacks()
	{
		Joint.Clear();
		for (int i = 0; i < Count; i++)
		{
			CoordinatedNPC monster = Npcs[i].GetGlobalNPC<CoordinatedNPC>();
			if (monster.JointAttack == null || monster.Station == null)
				continue;
			monster.JointAttack.Report(Npcs[i], States[i].Key, monster.Ready);
			Joint.Add(monster.JointAttack);
		}
		foreach (JointAttack attack in Joint)
			attack.Update();
	}

	private static void UpdateDirector()
	{
		int monsters = 0;
		for (int i = 0; i < Count; i++)
		{
			if (((ICoordinatedMonster)Npcs[i].ModNPC).Traits.ObeysDirector)
				Directed[monsters++] = States[i];
		}

		int players = 0;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player player = Main.player[i];
			if (player.active && !player.dead)
				Players[players++] = new PlayerState(i, player.Center);
		}

		director.Update(Directed.AsSpan(0, monsters), Players.AsSpan(0, players));
	}
}
