using MonsterKit.Core;
using MonsterKit.Game;
using Terraria.ModLoader;

namespace MonsterProbe;

/// <summary>A monster from another mod that uses only the public interface. Proves that new monsters need no change in MonsterKit.</summary>
public class Outsider : ModNPC, ICoordinatedMonster
{
	private static readonly MonsterTraits Directed = new() { ObeysDirector = true, Flock = new FlockRules() };
	public MonsterTraits Traits => Directed;

	public override string Texture => "Terraria/Images/NPC_1";

	public override void SetDefaults()
	{
		NPC.width = NPC.height = 30;
		NPC.lifeMax = 50;
		NPC.noGravity = NPC.noTileCollide = true;
	}

	public override void AI() => Movement.Fly(NPC, maxSpeed: 5, acceleration: 0.2f);
}
