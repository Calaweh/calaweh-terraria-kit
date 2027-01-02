using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Layouts;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Hearts;

/// <summary>
/// What a place lives from, when it has one. Only enemies can destroy it: players who have declared war, and soldiers of a place at war.
/// Then the place is no place anymore. Its people leave, and its buildings are ordinary buildings. A place without a heart cannot be lost like this.
/// </summary>
public class Heart : PlaceData
{
	public override bool NeedsGround => true;

	/// <summary>Where people stand up again who were knocked out. The tile is the ground.</summary>
	public const string Revival = "revival";

	/// <summary>Where the heart stands.</summary>
	public const string Spot = "heart";

	internal const string Key = "altar/";
	private const float HealsIn = 3 * 1440; // Seconds from nothing to everything, while there is peace.
	private const float Unseen = 0.35f; // Lost with a battle that nobody looks at.
	private const int BodyWithin = 150; // Tiles to the nearest player.
	private const float Told = 0.05f;

	private float health = 1, lastTold = 1;
	private string planter; // The player who may take it up again. Null when it came with the place.

	/// <summary>From 0 to 1.</summary>
	public float Health => Body is NPC body ? body.life / (float)body.lifeMax : health;

	public bool IsStanding => Place.Spots.Exists(spot => spot.Kind == Spot);

	public NPC Body
	{
		get
		{
			foreach (NPC npc in Main.ActiveNPCs)
			{
				if (npc.ModNPC is HeartBody && npc.GetGlobalNPC<Member>().Home == Place)
					return npc;
			}
			return null;
		}
	}

	/// <summary>The ground where people of this place come back, or null without an altar.</summary>
	public static Point? RevivalOf(Place place)
	{
		foreach (Spot spot in place.Spots)
		{
			if (spot.Kind == Revival)
				return spot.Tile;
		}
		return null;
	}

	/// <summary>Whether this player may take the altar up with a pickaxe.</summary>
	public bool MayTake(Player player) => planter != null && planter == player.name;

	/// <summary>Whether it came with a player. Another computer cannot know more about a tile that somebody wants to break.</summary>
	internal bool IsFromPlayer => planter != null;

	/// <summary>An altar stands here now. The first heart counts; every altar after it only revives.</summary>
	/// <param name="by">The player who has put it there, or null.</param>
	internal void Join(Point ground, bool revives, bool isHeart, string by)
	{
		if (Place.Spots.Any(spot => spot.Kind is Revival or Spot && spot.Tile == ground))
			return;
		if (revives)
			Place.Spots.Add(new Spot(Revival, ground));
		if (isHeart && !IsStanding)
		{
			Place.Spots.Add(new Spot(Spot, ground));
			(health, planter) = (1, by);
		}
		if (WorldGen.gen)
			return;
		Atlas.TellAgain(Place);
		Sync();
	}

	public override void UpdateSecond()
	{
		if (Place.Spots.RemoveAll(spot => spot.Kind is Revival or Spot && !AltarTile.StandsOn(spot.Tile)) > 0) // Taken up. That destroys nothing.
		{
			if (!IsStanding)
				(health, planter) = (1, null);
			Resident.Vanish(IsStanding ? null : Body);
			bool isMade = Place.Key.StartsWith(Key) || Place.Key.StartsWith(FlagCare.Key);
			if (isMade && RevivalOf(Place) == null && !IsStanding && !Place.Get<Layout>().HasFlag && Place.Get<Population>().All.Count == 0)
			{
				Atlas.Remove(Place);
				return;
			}
			Atlas.TellAgain(Place);
			Sync();
		}
		if (!IsStanding)
			return;
		NPC body = Body;
		health = Health;
		if (health < 1 && !Place.State.IsDangerous && !Place.Get<Wars>().IsAtWar)
		{
			health = Math.Min(1, health + 1 / HealsIn);
			if (body != null)
				body.life = Math.Max(body.life, (int)MathF.Ceiling(health * body.lifeMax));
		}
		bool isNear = false;
		Point ground = Place.SpotsOf(Spot).First().Tile;
		foreach (Player player in Main.ActivePlayers)
			isNear |= player.Distance(ground.ToWorldCoordinates()) < BodyWithin * 16;
		if (isNear && body == null)
			HeartBody.Appear(Place, ground, health);
		else if (!isNear && body != null)
			Resident.Vanish(body);
		if (Math.Abs(health - lastTold) >= Told)
		{
			lastTold = health;
			Sync();
		}
	}

	/// <summary>The soldiers have won while nobody was near.</summary>
	/// <returns>False when nothing is left of it.</returns>
	internal bool HurtUnseen()
	{
		health -= Unseen;
		if (health > 0.01f)
			return true;
		health = 0.01f;
		return !PlaceKitConfig.Rules.PlacesCanFall;
	}

	/// <summary>It is destroyed, and the place with it. For good: it does not come back with the world.</summary>
	public void Fall()
	{
		if (!Atlas.IsAuthority || Atlas.ById(Place.Id) != Place)
			return;
		var wars = Place.Get<Wars>();
		Place[] enemies = wars.Enemies.ToArray();
		wars.Battle?.WinByHeart();
		Packets.Tell(Place, "Mods.PlaceKit.Heart.Fell");
		foreach (Persona persona in Place.Get<Population>().All)
			Resident.Vanish(Place.Get<Population>().BodyOf(persona));
		foreach (Spot spot in Place.SpotsOf(Spot).ToList())
			AltarTile.Clear(spot.Tile);
		Resident.Vanish(Body);
		Atlas.Destroy(Place);
		foreach (Place enemy in enemies)
			enemy.Get<Wars>().EndWithNobody(Place.Key);
	}

	public override void Save(TagCompound tag)
	{
		if (IsStanding && Health < 1)
			tag["health"] = Health;
		if (planter != null)
			tag["planter"] = planter;
	}

	public override void Load(TagCompound tag)
	{
		health = tag.ContainsKey("health") ? tag.GetFloat("health") : 1;
		planter = tag.ContainsKey("planter") ? tag.GetString("planter") : null;
	}
}

/// <summary>What is hit when somebody attacks a heart: it has its life, its side and the place of the altar, and no picture. The altar is the picture.</summary>
public class HeartBody : ModNPC
{
	public override string Texture => "Terraria/Images/NPC_" + NPCID.Guide;
	public override string LocalizationCategory => "People";

	public Place Home => NPC.GetGlobalNPC<Member>().Home;

	public override void SetStaticDefaults()
	{
		NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
		NPCID.Sets.ImmuneToAllBuffs[Type] = true;
	}

	public override void SetDefaults()
	{
		(NPC.width, NPC.height) = (AltarTile.Wide * 16, AltarTile.High * 16);
		(NPC.lifeMax, NPC.defense, NPC.damage, NPC.knockBackResist) = (PlaceKitConfig.Rules?.HeartLife ?? 6000, 10, 0, 0);
		(NPC.friendly, NPC.aiStyle, NPC.npcSlots) = (true, -1, 0);
		(NPC.noGravity, NPC.noTileCollide, NPC.lavaImmune, NPC.trapImmune, NPC.dontTakeDamageFromHostiles) = (true, true, true, true, true);
		(NPC.HitSound, NPC.DeathSound) = (SoundID.NPCHit5, SoundID.Shatter);
	}

	internal static void Appear(Place place, Point ground, float health)
	{
		NPC npc = NPC.NewNPCDirect(null, ground.X * 16 + 8, ground.Y * 16, ModContent.NPCType<HeartBody>());
		if (npc.whoAmI == Main.maxNPCs)
			return;
		npc.Bottom = ground.ToWorldCoordinates(8, 0);
		npc.life = Math.Clamp((int)(health * npc.lifeMax), 1, npc.lifeMax);
		Member.Join(npc, place);
	}

	public override void AI()
	{
		NPC.velocity = Vector2.Zero;
		if (Atlas.IsAuthority && (Home == null || !Home.Get<Heart>().IsStanding))
			Resident.Vanish(NPC);
	}

	public override bool CheckActive() => false;
	public override bool NeedSaving() => false;
	public override bool CanChat() => false;
	public override bool PreDraw(Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => false;

	/// <summary>Monsters, also those of an event, leave it alone. Soldiers strike it with <see cref="Defend"/>.</summary>
	public override bool CanBeHitByNPC(NPC attacker) => IsOfPlace(Side.Of(attacker));
	public override bool? CanBeHitByProjectile(Projectile projectile) => projectile.GetGlobalProjectile<Thrown>().Side is string side && !IsOfPlace(side) ? false : null;
	private static bool IsOfPlace(string side) => side?.StartsWith("place/", StringComparison.Ordinal) == true;

	public override void HitEffect(NPC.HitInfo hit)
	{
		for (int i = 0; i < (NPC.life > 0 ? 4 : 60) && !Main.dedServ; i++)
			Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GemEmerald, hit.HitDirection * 2, -1);
	}

	public override bool CheckDead()
	{
		if (!PlaceKitConfig.Rules.PlacesCanFall)
		{
			NPC.life = 1;
			return false;
		}
		Home?.Get<Heart>().Fall();
		return true;
	}
}
