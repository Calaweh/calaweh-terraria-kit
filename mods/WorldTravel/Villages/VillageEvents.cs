using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.Places;
using Terraria;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Villages;

/// <summary>Walks to what the attack wants, and fights whoever is near. Looks like a goblin of the game.</summary>
public abstract class RaidingGoblin : ModNPC
{
	protected abstract int Look { get; }
	protected virtual float Speed => 1.8f;

	public override string Texture => "Terraria/Images/NPC_" + Look;

	public override void SetStaticDefaults() => Main.npcFrameCount[Type] = Main.npcFrameCount[Look];

	public override void SetDefaults()
	{
		NPC.CloneDefaults(Look);
		NPC.aiStyle = -1;
		AnimationType = Look;
		Banner = Item.NPCtoBanner(Look);
		BannerItem = Item.BannerToItem(Banner);
	}

	public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry) =>
		entry.Info.AddRange(new IBestiaryInfoElement[] { BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Invasions.Goblins, new FlavorTextBestiaryInfoElement(Mod.GetLocalizationKey("Bestiary." + Name)) });

	/// <summary>The same as its look in the game.</summary>
	public override void ModifyNPCLoot(NPCLoot loot)
	{
		foreach (IItemDropRule rule in Main.ItemDropsDB.GetRulesForNPCID(Look, false))
			loot.Add(rule);
	}

	public override void AI() => March.Walk(NPC, Speed);
}

public class GoblinRaider : RaidingGoblin
{
	protected override int Look => NPCID.GoblinPeon;
}

/// <summary>Faster and weaker. Good at carrying things away.</summary>
public class GoblinRobber : RaidingGoblin
{
	protected override int Look => NPCID.GoblinThief;
	protected override float Speed => 2.4f;
}

/// <summary>A small attack on any village of any mod. In the market they want the money; elsewhere they want to stand on the square.</summary>
public class GoblinRaid : AttackEvent
{
	private const int HoldSeconds = 25;

	public override bool Fits(Place place) => place.Is("village");
	public override float ChancePerDay(Place place) => WorldTravelConfig.Rules.RaidsPerDay / 100f;
	public override Goal Goal(Place place) => place.SpotsOf("treasure").Any() ? new Steal("treasure") : new Hold("square", HoldSeconds);

	public override IReadOnlyList<Wave> Waves(Place place) => new[]
	{
		Wave.Of<GoblinRaider>(3),
		Wave.Of((ModContent.NPCType<GoblinRaider>(), 3), (ModContent.NPCType<GoblinRobber>(), 2)),
	};
}

/// <summary>Everybody comes to the square. There are fireworks, and whoever is there feels good for a while.</summary>
public class VillageFestival : PlaceEvent
{
	public override bool Fits(Place place) => place.Is("village") && place.SpotsOf("square").Any();
	public override float ChancePerDay(Place place) => WorldTravelConfig.Rules.FestivalsPerDay / 100f;
	public override bool Gathers => true;
	public override IReadOnlyList<Phase> Phases(Place place) => new Phase[] { new Lasting(20), new Fireworks(160) };

	private sealed class Fireworks(int seconds) : Lasting(seconds)
	{
		private const int Between = 6, Near = 40 * 16, HappyFor = 5 * 60 * 60;

		private static readonly int[] rockets = { ProjectileID.RocketFireworkRed, ProjectileID.RocketFireworkGreen, ProjectileID.RocketFireworkBlue, ProjectileID.RocketFireworkYellow };

		public override Outcome Update()
		{
			Vector2 square = Place.SpotsOf("square").First().World;
			if (Time % Between == 0)
				Projectile.NewProjectile(null, square + new Vector2(Main.rand.Next(-80, 81), -40), new Vector2(Main.rand.NextFloat(-1, 1), -8), Main.rand.Next(rockets), 0, 0, Main.myPlayer);
			foreach (Player player in Main.ActivePlayers)
			{
				if (player.Distance(square) < Near && !player.HasBuff(BuffID.Sunflower))
					player.AddBuff(BuffID.Sunflower, HappyFor, quiet: false);
			}
			return base.Update();
		}
	}
}

/// <summary>
/// No wild monsters where people live. Only attacks bring them there. In the deep town only where people have built something, or put a background wall or a fence on the ground:
/// the game itself asks for a wall at a point in the air from which it looks for the ground, so that a low wall changes nothing.
/// </summary>
public class QuietVillages : GlobalNPC
{
	public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
	{
		(int x, int y) = (spawnInfo.SpawnTileX, spawnInfo.SpawnTileY);
		if (SubworldLibrary.SubworldSystem.Current is VillageCoast or VillageDeep or Lands.WideLands && Atlas.At(x, y) is Place place && place.Is("village")
			&& (!place.Is("deep") || HasWall(x, y - 1) || HasWall(x, y + 2) || spawnInfo.Water || !PlaceKit.Orders.Ground.IsNatural(Main.tile[x, y].TileType))) // Holes and the mine are as dangerous as anywhere. Also not on roofs, floors and bridges, nor in the lake.
			pool.Clear();
	}

	private static bool HasWall(int x, int y) => Main.tile[x, y].WallType is > 0 and var wall && (Main.wallHouse[wall] || WallID.Sets.AllowsWind[wall]);
}
