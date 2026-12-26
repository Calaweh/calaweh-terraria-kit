using MonsterKit.Core;
using MonsterKit.Game;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples;

/// <summary>Type 1: acts alone.</summary>
public class Loner() : ExampleMonster(NPCID.CaveBat)
{
	private static readonly MonsterTraits Alone = new();
	public override MonsterTraits Traits => Alone;
}

/// <summary>Type 2: leads a squad.</summary>
public class Captain() : ExampleMonster(NPCID.EaterofSouls)
{
	private static readonly MonsterTraits Leads = new() { Followers = 6, FollowerType = ModContent.NPCType<Recruit> };
	public override MonsterTraits Traits => Leads;
	public override void AI() => Movement.Fly(NPC, Speed * 0.7f, acceleration: 0.1f);
}

public class Recruit() : ExampleMonster(NPCID.DemonEye)
{
	private static readonly MonsterTraits Follows = new();
	public override MonsterTraits Traits => Follows;
}

/// <summary>Type 3: the director decides who attacks. Walks on the ground.</summary>
public class Soldier() : ExampleMonster(NPCID.Zombie)
{
	private static readonly MonsterTraits Directed = new() { ObeysDirector = true, Flock = new FlockRules { Alignment = 0, Cohesion = 0 } };
	public override MonsterTraits Traits => Directed;

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.height = 40;
		NPC.noGravity = false;
		NPC.noTileCollide = false;
	}

	public override void AI() => Movement.Walk(NPC, maxSpeed: 3, acceleration: 0.15f);
}

/// <summary>Type 4: everyone influences everyone nearby.</summary>
public class Swarmer() : ExampleMonster(NPCID.Raven)
{
	private static readonly MonsterTraits Swarm = new() { Flock = new FlockRules() };
	public override MonsterTraits Traits => Swarm;
	// Weaker than the flock's own forces, otherwise everyone just chases.
	public override void AI() => Movement.Fly(NPC, Speed, acceleration: 0.08f);
}

/// <summary>Type 5: moved by a trained brain. Speed and acceleration must be those of its training.</summary>
public class Hunter() : ExampleMonster(NPCID.Hornet)
{
	private static Brain brain;
	private static readonly MonsterTraits Learned = new() { Brain = () => brain };
	public override MonsterTraits Traits => Learned;

	public override void Load() => brain = Brain.FromBytes(Mod.GetFileBytes("Assets/hunter.weights"));
	public override void Unload() => brain = null;

	public override void AI() => Movement.Fly(NPC, maxSpeed: 6, acceleration: 0.25f);
}

/// <summary>Everything together: a pack that keeps formation and distance, while the director picks the attackers.</summary>
public class PackHunter() : ExampleMonster(NPCID.Harpy)
{
	private static readonly MonsterTraits Pack = new()
	{
		Followers = 5,
		FollowerType = ModContent.NPCType<PackHunter>,
		ObeysDirector = true,
		Flock = new FlockRules { Cohesion = 0 },
	};
	public override MonsterTraits Traits => Pack;
}
