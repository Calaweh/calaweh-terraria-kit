using System;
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
	private static readonly Member[] Members = new Member[Main.maxNPCs];
	private static readonly Order[] Orders = new Order[Main.maxNPCs];
	private static readonly PlayerState[] Players = new PlayerState[Main.maxPlayers];

	// The object changes when the game reuses a slot, which tells a new monster from the old one.
	private static readonly ModNPC[] Known = new ModNPC[Main.maxNPCs];
	private static readonly int[] Spawns = new int[Main.maxNPCs];

	// Players who have finished joining, by index.
	private static readonly bool[] Joined = new bool[Main.maxPlayers];

	private static Commander commander;
	private static Groups groups;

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
		foreach (ModNPC monster in ModContent.GetContent<ModNPC>())
		{
			if (monster is ICoordinatedMonster { Traits: MonsterTraits traits } && traits.Mistake() is string mistake)
				Mod.Logger.Warn($"{monster.FullName}: {mistake}");
		}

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
		Array.Clear(Known);
		Array.Clear(Npcs);
		Array.Clear(Members);
		Array.Clear(Joined);
		commander = new Commander(ModContent.GetInstance<MonsterKitConfig>().AttackersPerPlayer);
		groups = new Groups(commander, new GroupRules());
	}

	public override void Unload()
	{
		Array.Clear(Known);
		Array.Clear(Npcs);
		Array.Clear(Members);
		commander = null;
		groups = null;
	}

	public override void PreUpdateNPCs()
	{
		TakeSnapshot();
		if (Main.netMode == NetmodeID.MultiplayerClient || (Count == 0 && !commander.HasSquads))
			return;

		Welcome();
		ReadOnlySpan<PlayerState> players = Players.AsSpan(0, FindPlayers());
		groups.Update(Snapshot, Members.AsSpan(0, Count), players);
		commander.Update(Snapshot, Members.AsSpan(0, Count), players, Orders);

		for (int i = 0; i < Count; i++)
		{
			CoordinatedNPC monster = Npcs[i].GetGlobalNPC<CoordinatedNPC>();
			monster.Give(Npcs[i], Orders[i]);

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
		CoordinatedNPC monster = npc.GetGlobalNPC<CoordinatedNPC>();
		MonsterTraits traits = monster.TraitsNow(npc);
		States[Count] = new MonsterState(key, npc.Center, npc.velocity, traits.Flock == null ? 0 : npc.type);
		Members[Count] = monster.Member;
		Members[Count].InPool = traits.ObeysDirector;
		Npcs[Count] = npc;
		IndexOfSlot[slot] = Count++;
		return key;
	}

	/// <summary>Prepares monsters that have just appeared, and lets the followers of new leaders appear.</summary>
	private static void Welcome()
	{
		// Followers are added to the end while going through the list. They already have a squad, so they do not start another.
		for (int i = 0; i < Count; i++)
		{
			NPC leader = Npcs[i];
			MonsterTraits traits = ((ICoordinatedMonster)leader.ModNPC).Traits;
			Member member = Members[i];
			if (member.Welcomed)
				continue;

			member.Welcomed = true;
			if (traits.Tactic != null)
			{
				member.OwnAttack = new JointAttack(traits.Tactic.Timing);
				member.OwnStation = traits.Tactic.StationFor(0);
			}
			if (traits.Together is Together together && together.Team.KindOf(together.Role) is >= 0 and int kind)
			{
				member.Band = together.Team.Band;
				member.Kind = kind;
				member.CanFlock = together.Flock != null;
				member.CanLearn = together.Brain != null;
			}
			if (member.Squad != null) // It came with a leader.
				continue;
			if (traits.FollowerCount == 0)
			{
				member.ActAlone(Strategy.Own);
				continue;
			}

			member.ReadyMade = true;
			var squad = new Squad(traits.WhenLeaderLost);
			squad.Join(States[i].Key);
			member.Squad = squad;
			commander.Add(squad);
			if (traits.Tactic != null)
			{
				member.JointAttack = new JointAttack(traits.Tactic.Timing);
				member.Station = traits.Tactic.StationFor(0);
			}

			for (int n = 0; n < traits.FollowerCount && HasRoom; n++)
			{
				int slot = NPC.NewNPC(leader.GetSource_FromAI(), (int)leader.Center.X, (int)leader.Bottom.Y, traits.Party?[n]() ?? traits.FollowerType(), leader.whoAmI);
				if (slot >= Main.maxNPCs)
					break;

				squad.Join(Add(Main.npc[slot]));
				Member follower = Members[Count - 1];
				follower.Squad = squad;
				follower.ReadyMade = true;
				follower.JointAttack = member.JointAttack;
				follower.Station = traits.Tactic?.StationFor(n + 1) ?? -1;
			}
		}
	}

	private static int FindPlayers()
	{
		int players = 0;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			Player player = Main.player[i];
			if (player.active && !player.dead)
				Players[players++] = new PlayerState(i, player.Center);
		}
		return players;
	}
}
