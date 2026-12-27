using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Events;

/// <summary>Enemies come to a place, wave after wave. It is won when all of them are beaten, and lost when they reach their <see cref="Goal"/>.</summary>
public abstract class AttackEvent : PlaceEvent
{
	/// <summary>Who attacks. Monsters of other sides leave the people alone, except wild ones.</summary>
	public virtual string Side => Sides.Side.Group(FullName);

	public abstract IReadOnlyList<Wave> Waves(Place place);

	/// <summary>What they want. A new object, because it remembers how far they are.</summary>
	public virtual Goal Goal(Place place) => new Beat();

	/// <summary>Seconds between the message and the first wave.</summary>
	public virtual int Warning => 15;

	public override IReadOnlyList<Phase> Phases(Place place)
		=> new Phase[] { new Lasting(Warning, ModContent.GetInstance<Alert>()), new Assault(this, Waves(place), Goal(place)) };
}

/// <summary>Some monsters that come together.</summary>
/// <param name="Spawn">Makes them near the given point on the ground, for example a whole team of MonsterKit.</param>
public sealed record Wave(Func<Vector2, IEnumerable<NPC>> Spawn)
{
	private const int Gap = 40; // Pixels between two of them.

	/// <summary>Any monsters of any mod.</summary>
	public static Wave Of(params (int Type, int Count)[] monsters) => new(start => Make(start, monsters));

	public static Wave Of<T>(int count) where T : ModNPC => Of((ModContent.NPCType<T>(), count));

	private static IEnumerable<NPC> Make(Vector2 start, (int Type, int Count)[] monsters)
	{
		int number = 0;
		foreach ((int type, int count) in monsters)
		{
			for (int i = 0; i < count; i++)
			{
				var tile = new Point((int)start.X / 16 + ++number / 2 * (number % 2 * 2 - 1) * Gap / 16, (int)start.Y / 16);
				Vector2 place = Resident.GroundAt(tile)?.ToWorldCoordinates(8, 0) ?? start;
				yield return NPC.NewNPCDirect(null, (int)place.X, (int)place.Y, type);
			}
		}
	}
}

/// <summary>The part of an attack in which it is fought.</summary>
public sealed class Assault(AttackEvent attack, IReadOnlyList<Wave> waves, Goal goal) : Phase
{
	private const int Pause = 5; // Seconds between waves.
	private const int Outside = 12; // Tiles beyond the edge.

	private readonly List<NPC> attackers = new();
	private int wave, size, pause;
	private int from;

	public override PlaceState State => ModContent.GetInstance<Attacked>();
	public override (int, int) Count => (wave, waves.Count);
	public override int Direction => from;
	public override float Progress => size == 0 ? 0 : (wave - (float)attackers.Count / size) / waves.Count;

	/// <summary>Those who still fight.</summary>
	public IReadOnlyList<NPC> Attackers => attackers;

	public override void Begin()
	{
		Place.Get<Relations>().Declare(attack.Side, lasting: true);
		from = ChooseSide();
		goal.Assault = this;
	}

	/// <summary>Not where it is built up or where they would stand far below or above the place.</summary>
	private int ChooseSide()
	{
		int first = Main.rand.NextBool() ? 1 : -1;
		return StartOn(first) != null || StartOn(-first) == null ? first : -first;
	}

	private Vector2? StartOn(int side)
	{
		Rectangle area = Place.Area;
		for (int away = Outside; away > -area.Width / 3; away -= 6) // Closer when there is no ground.
		{
			int x = side < 0 ? area.Left - away : area.Right + away;
			if (WorldGen.InWorld(x, area.Center.Y, 20) && Resident.GroundAt(new Point(x, area.Center.Y)) is Point ground && ground.Y > area.Top - 20 && ground.Y < area.Bottom + 20)
				return ground.ToWorldCoordinates(8, 0);
		}
		return null;
	}

	public override Outcome Update()
	{
		attackers.RemoveAll(npc => !npc.active || Main.npc[npc.whoAmI] != npc);
		if (goal.Update() is Outcome result and not Outcome.GoesOn)
			return result;
		if (attackers.Count == 0)
		{
			if (wave == waves.Count)
				return Outcome.Won;
			if (pause-- > 0)
				return Outcome.GoesOn;
			pause = Pause;
			attackers.AddRange(waves[wave++].Spawn(StartOn(from) ?? Place.Center).Where(npc => npc.whoAmI < Main.maxNPCs));
			size = attackers.Count;
			foreach (NPC npc in attackers)
				Member.Join(npc, attack.Side);
		}
		foreach (NPC npc in attackers)
		{
			npc.timeLeft = Math.Max(npc.timeLeft, NPC.activeTime); // They do not lose interest when no player is near.
			March.Send(npc, goal.TargetOf(npc));
			March.HelpIfStuck(npc);
		}
		return Outcome.GoesOn;
	}

	public override void End()
	{
		Place.Get<Relations>().MakePeace(attack.Side, forgive: true);
		foreach (NPC npc in attackers)
			Resident.Vanish(npc);
		attackers.Clear();
	}

	/// <summary>The waves that are beaten stay beaten. The present one comes again.</summary>
	public override void Save(TagCompound tag) => tag["beaten"] = attackers.Count > 0 ? wave - 1 : wave;

	public override void Load(TagCompound tag) => wave = Math.Clamp(tag.GetInt("beaten"), 0, waves.Count);

	/// <summary>Everybody who protects the place and can still stand: players, guards and brave people.</summary>
	public IEnumerable<Entity> Defenders()
		=> Main.player.Where(IsDefender).Concat<Entity>(Main.npc.Where(IsDefender));

	private bool IsDefender(Player player)
		=> player.active && !player.dead && Place.DistanceTo(player.Center) < 10 && !War.IsAtWar(player, Place);

	private bool IsDefender(NPC npc)
		=> npc.active && npc.ModNPC is Resident { IsDown: false } body && body.Home == Place && body.Persona is Persona persona && (persona.Job.Fights || persona.Temper.IsBrave);
}
