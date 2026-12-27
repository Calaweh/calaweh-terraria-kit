using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CrowdKit.Core;
using Microsoft.Xna.Framework;
using PathKit.Core;
using PathKit.Game;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace CrowdKit.Game;

/// <summary>
/// The crowd of the world that is loaded. Mods put thousands of any kind of NPC into it:
/// <code>Band band = Crowds.Add(NPCID.GoblinPeon, places, goal); band = Crowds.Hunt(NPCID.Zombie, places, player);</code>
/// Those near a player become real NPCs and go back later. The server decides about life and death; every computer moves all of them by itself.
/// </summary>
public class Crowds : ModSystem
{
	public const int Most = 6000;

	private const double Budget = 0.7; // Milliseconds for new signposts.
	private const int LookAgain = 90, Moved = 3; // Updates; tiles that a hunted player has to move until there is a new goal.

	private static Herd herd;
	private static readonly Dictionary<Band, int> hunted = new(); // The player that a band hunts.

	/// <summary>One of a crowd was killed by this player. Only where the world is calculated.</summary>
	public static event Action<int, Vector2, Player> Killed;

	/// <summary>Null while there is no crowd.</summary>
	public static Herd Herd => herd;
	public static int Count => herd?.Alive ?? 0;

	/// <summary>All that the server has sent for crowds, in bytes, to all players together.</summary>
	public static long Sent => Packets.Bytes;

	/// <summary>Of the last update, in milliseconds.</summary>
	public static double Time { get; private set; }

	internal static bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;
	internal static Herd GetHerd() => herd ??= new Herd(Paths.Ground, Most);

	/// <param name="places">In tiles: the ground on which each of them stands, or something above it.</param>
	/// <param name="goal">In tiles: where they go.</param>
	/// <returns>Null when there are too many already.</returns>
	public static Band Add(int npcType, IEnumerable<Point> places, Point goal)
	{
		if (!IsAuthority || Kind.Of(npcType) is not Kind kind)
			return null;
		var steps = new Steps(Paths.Ground, kind.Body);
		Band band = GetHerd().AddBand(npcType, kind.Body, kind.Speed, steps.Below(new Spot(goal.X, goal.Y), 60) ?? new Spot(goal.X, goal.Y));
		if (band == null)
			return null;
		Packets.SendBand(band);
		var added = new List<int>();
		foreach (Point place in places)
		{
			if (steps.Below(new Spot(place.X, place.Y), 100) is not Spot at)
				continue;
			int walker = herd.Add(band, at.X * 16 + Main.rand.Next(16), at.Y * 16, kind.Life);
			if (walker < 0)
				break;
			added.Add(walker);
		}
		Packets.SendPlaces(added);
		return band;
	}

	/// <summary>Like <see cref="Add"/>, but the goal is where this player is.</summary>
	public static Band Hunt(int npcType, IEnumerable<Point> places, Player player)
	{
		Band band = Add(npcType, places, player.Bottom.ToTileCoordinates());
		if (band != null)
			hunted[band] = player.whoAmI;
		return band;
	}

	/// <summary>Sends a band somewhere else.</summary>
	public static void Send(Band band, Point goal)
	{
		if (!IsAuthority || new Steps(Paths.Ground, band.Body).Below(new Spot(goal.X, goal.Y), 60) is not Spot spot)
			return;
		band.GoTo(spot);
		Packets.SendBand(band);
	}

	public static void Clear()
	{
		herd?.Clear();
		hunted.Clear();
		if (Main.netMode == NetmodeID.Server)
			Packets.SendClear();
	}

	/// <summary>Takes life from one. On the computer of the player who did it, and on the server after it was told.</summary>
	public static void Strike(int walker, int damage, float push, Player player)
	{
		if (herd == null || !herd.IsAlive(walker))
			return;
		bool dies = herd.Hit(walker, damage, push);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			Packets.Strike(walker, damage, push);
		if (!dies)
			return;
		(int type, var place) = (herd.BandOf(walker).Kind, new Vector2(herd.X[walker], herd.Y[walker]));
		Drawing.Die(type, place);
		herd.Remove(walker); // For a player who is not the host: the server will say the same soon.
		if (!IsAuthority)
			return;
		Packets.Gone(walker, isDead: true);
		Kind.Of(type).Drop(place, player);
		Killed?.Invoke(type, place, player);
	}

	public override void ClearWorld()
	{
		herd = null;
		hunted.Clear();
	}

	public override void Unload() => (herd, Killed) = (null, null);

	public override void PostUpdateNPCs()
	{
		if (herd == null)
			return;
		long start = Stopwatch.GetTimestamp();
		herd.Update(() => Stopwatch.GetElapsedTime(start).TotalMilliseconds < Budget);
		if (herd.Alive > 0 && Main.netMode != NetmodeID.Server)
			Fighting.TouchPlayer(Main.LocalPlayer);
		if (IsAuthority)
		{
			Follow();
			Realness.Update(herd);
		}
		Packets.Update(herd);
		Time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
	}

	private static void Follow()
	{
		if (hunted.Count == 0 || Main.GameUpdateCount % LookAgain != 0)
			return;
		foreach ((Band band, int number) in hunted.ToArray())
		{
			Player player = Main.player[number];
			if (band.Alive == 0 || herd.BandById(band.Id) != band)
				hunted.Remove(band);
			else if (player.active && !player.dead && player.velocity.Y == 0 && new Steps(Paths.Ground, band.Body).Below(new Spot(player.Center.ToTileCoordinates().X, (int)(player.Bottom.Y / 16)), 40) is Spot spot && Math.Abs(spot.X - band.Goal.X) + Math.Abs(spot.Y - band.Goal.Y) > Moved)
				Send(band, new Point(spot.X, spot.Y));
		}
	}
}

/// <summary>What the crowd needs to know about a type of NPC. Taken from the NPC itself, so every monster of every mod can be in a crowd.</summary>
public sealed class Kind
{
	private static readonly Dictionary<int, Kind> all = new();

	public int Type { get; private init; }
	public int Life { get; private init; }
	public int Damage { get; private init; }
	public int Defense { get; private init; }
	public int Width { get; private init; }
	public int Height { get; private init; }
	public float KnockBack { get; private init; }
	public Body Body { get; private init; }
	public float Speed { get; set; } = 1.5f;

	/// <summary>The pictures of walking in the sheet of this NPC: the first and how many. Set it when the guess is wrong.</summary>
	public (int First, int Count) Walk { get; set; }

	/// <summary>Null when there is no such NPC, or when it does not walk.</summary>
	public static Kind Of(int type)
	{
		if (all.TryGetValue(type, out Kind known))
			return known;
		if (!ContentSamples.NpcsByNetId.TryGetValue(type, out NPC sample) || type <= 0 || sample.noGravity || sample.boss)
			return null;
		int frames = Main.npcFrameCount[type];
		return all[type] = new Kind
		{
			Type = type, Life = Math.Max(1, sample.lifeMax), Damage = sample.friendly ? 0 : sample.damage, Defense = sample.defense, Width = sample.width, Height = sample.height, KnockBack = sample.knockBackResist,
			Body = Walker.BodyOf(sample), Walk = frames >= 14 ? (2, 12) : (0, Math.Max(1, frames)),
		};
	}

	internal static void Forget() => all.Clear();

	/// <summary>The same loot as from the real one.</summary>
	internal void Drop(Vector2 feet, Player player)
	{
		if (!CrowdConfig.Rules.DropsLoot || player == null)
			return;
		var npc = new NPC { whoAmI = Main.maxNPCs };
		npc.SetDefaults(Type);
		npc.Bottom = feet;
		npc.lastInteraction = player.whoAmI;
		npc.playerInteraction[player.whoAmI] = true;
		npc.NPCLoot();
	}
}

/// <summary>Whether somebody in the game world was in a crowd before.</summary>
internal sealed class FromCrowd : GlobalNPC
{
	public Band Band;

	public override bool InstancePerEntity => true;

	/// <summary>The game would remove them when the players are far away, but they go back into the crowd.</summary>
	public override bool CheckActive(NPC npc) => Band is not { Alive: > 0 } || Crowds.Herd?.BandById(Band.Id) != Band;
}

/// <summary>The nearest of the crowd become real NPCs with everything that belongs to it, and go back when the players are far away.</summary>
internal static class Realness
{
	private const int Every = 12, AtOnce = 6; // Updates; for each player.
	private const float Near = 40 * 16, Low = 24 * 16, Far = 75 * 16; // Pixels.
	private const int LeaveFree = 60; // Places for the game and other mods.

	private static readonly List<int> found = new();

	public static void Update(Herd herd)
	{
		if (Main.GameUpdateCount % Every != 0)
			return;
		(int all, int real) = (0, 0);
		foreach (NPC npc in Main.ActiveNPCs)
		{
			all++;
			if (npc.GetGlobalNPC<FromCrowd>().Band is not Band band)
				continue;
			if (herd.BandById(band.Id) == band && !Main.player.Any(player => player.active && player.Distance(npc.Center) < Far))
				GoBack(herd, npc, band);
			else
				real++;
		}
		if (herd.Alive == 0)
			return;
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.dead)
				continue;
			int free = Math.Min(AtOnce, Math.Min(CrowdConfig.Rules.MostRealOnes - real, Main.maxNPCs - LeaveFree - all));
			if (free <= 0)
				return;
			herd.Find(player.Center.X - Near, player.Center.Y - Low, player.Center.X + Near, player.Center.Y + Low, found);
			foreach (int walker in found.OrderBy(i => Math.Abs(herd.X[i] - player.Center.X) + Math.Abs(herd.Y[i] - player.Center.Y)).Take(free).ToArray())
			{
				if (!ComeAlive(herd, walker))
					return;
				(real, all) = (real + 1, all + 1);
			}
		}
	}

	internal static bool ComeAlive(Herd herd, int walker)
	{
		Band band = herd.BandOf(walker);
		int index = NPC.NewNPC(new EntitySource_Misc("CrowdKit"), (int)herd.X[walker], (int)herd.Y[walker], band.Kind);
		if (index >= Main.maxNPCs)
			return false;
		NPC npc = Main.npc[index];
		npc.life = Math.Clamp((int)((long)npc.lifeMax * herd.Life[walker] / Kind.Of(band.Kind).Life), 1, npc.lifeMax);
		npc.direction = npc.spriteDirection = herd.Direction[walker];
		npc.GetGlobalNPC<FromCrowd>().Band = band;
		npc.netUpdate = true;
		herd.Remove(walker);
		Packets.Gone(walker, isDead: false);
		return true;
	}

	internal static void GoBack(Herd herd, NPC npc, Band band)
	{
		int walker = herd.Add(band, npc.Center.X, npc.Bottom.Y, Math.Max(1, (int)((long)Kind.Of(band.Kind).Life * npc.life / npc.lifeMax)));
		if (walker < 0)
			return;
		Packets.SendPlaces(new List<int> { walker });
		npc.active = false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
	}
}
