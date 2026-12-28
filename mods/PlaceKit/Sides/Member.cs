using System.IO;
using System.Linq;
using PlaceKit.Core;
using PlaceKit.Places;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit.Sides;

/// <summary>
/// Gives any NPC a side. The people of a place get <see cref="Home"/> and are then protected from everybody who is not an enemy.
/// Attackers get a <see cref="Side"/>, for example that of an event.
/// </summary>
public class Member : GlobalNPC
{
	private int home; // Number of the place.
	private string side;

	public override bool InstancePerEntity => true;

	public Place Home => home == 0 ? null : Atlas.ById(home);

	/// <summary>Null when it takes no side.</summary>
	public string Side => Home is Place place ? Sides.Side.Of(place) : side;

	public static void Join(NPC npc, Place place)
	{
		Member member = npc.GetGlobalNPC<Member>();
		(member.home, member.side) = (place.Id, null);
		npc.netUpdate = true;
	}

	public static void Join(NPC npc, string side)
	{
		Member member = npc.GetGlobalNPC<Member>();
		(member.home, member.side) = (0, side);
		npc.netUpdate = true;
	}

	public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
	{
		bitWriter.WriteBit(home != 0);
		bitWriter.WriteBit(side != null);
		if (home != 0)
			binaryWriter.Write7BitEncodedInt(home);
		if (side != null)
			binaryWriter.Write(side);
	}

	public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
	{
		(bool hasHome, bool hasSide) = (bitReader.ReadBit(), bitReader.ReadBit());
		home = hasHome ? binaryReader.Read7BitEncodedInt() : 0;
		side = hasSide ? binaryReader.ReadString() : null;
	}

	/// <summary>Somebody with a home under the mouse of this player.</summary>
	public static NPC UnderMouse()
	{
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.GetGlobalNPC<Member>().home != 0 && npc.Hitbox.Contains(Main.MouseWorld.ToPoint()))
				return npc;
		}
		return null;
	}

	// Who can hurt whom.

	public override bool? CanBeHitByItem(NPC npc, Player player, Item item)
		=> home == 0 ? null : MayHurt(npc, player, Attack.Swing);

	public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile)
	{
		if (home == 0)
			return null;
		Thrown thrown = projectile.GetGlobalProjectile<Thrown>();
		if (thrown.Side != null)
			return Sides.Side.AreEnemies(thrown.Side, Side) || npc.ModNPC is People.Resident who && thrown.Archer is { NPC.active: true } archer && (People.Defend.Meet(who, archer) || People.Defend.Meet(archer, who));
		return projectile.TryGetOwner(out Player player) && !projectile.npcProj && !projectile.trap && MayHurt(npc, player, thrown.KindOf(projectile));
	}

	/// <summary>Asked by the player and again by the server, which does not believe everybody.</summary>
	private bool MayHurt(NPC npc, Player player, Attack attack)
		=> (War.IsAtWar(player, Home) || IsThiefOf(npc, player)) && AttackRules.IsMeant(attack, player.MinionAttackTargetNPC == npc.whoAmI);

	/// <summary>Whoever was robbed may stop the thief, and nobody else is angry about it.</summary>
	internal static bool IsThiefOf(NPC npc, Player player) => npc.ModNPC is People.Resident body && body.Home is Place place && place.Get<Life.Mischief>().IsThief(body.PersonaId, player);

	public override bool CanBeHitByNPC(NPC npc, NPC attacker) => home == 0 || Sides.Side.AreEnemies(Side, Sides.Side.Of(attacker));

	public override bool CanHitNPC(NPC npc, NPC target) => side == null || target.GetGlobalNPC<Member>().home != 0 || target.friendly;
}

/// <summary>Remembers where a projectile comes from.</summary>
public class Thrown : GlobalProjectile
{
	private bool isDirect;
	private int home; // Number of the place that the archer defends. Told to all players, because each finds out by themselves what hits them.

	public override bool InstancePerEntity => true;

	/// <summary>Of the NPC that shot it. Null for players and for monsters without a side.</summary>
	public string Side { get; private set; }

	/// <summary>Only where the world is calculated.</summary>
	internal People.Resident Archer { get; private set; }

	public override void OnSpawn(Projectile projectile, IEntitySource source)
	{
		isDirect = source is EntitySource_ItemUse; // Also with ammunition.
		if (source is EntitySource_Parent { Entity: NPC npc })
			(Archer, Side, home) = (npc.ModNPC as People.Resident, Sides.Side.Of(npc), npc.GetGlobalNPC<Member>().Home?.Id ?? 0);
		else if (source is EntitySource_Parent { Entity: Projectile parent })
			Side = parent.GetGlobalProjectile<Thrown>().Side;
	}

	/// <summary>Arrows of residents fly past everybody who is not at war with them.</summary>
	public override bool CanHitPlayer(Projectile projectile, Player target) => home == 0 || Atlas.ById(home) is Place place && War.IsAtWar(target, place);

	public override void SendExtraAI(Projectile projectile, BitWriter bitWriter, BinaryWriter binaryWriter)
	{
		bitWriter.WriteBit(home != 0);
		if (home != 0)
			binaryWriter.Write7BitEncodedInt(home);
	}

	public override void ReceiveExtraAI(Projectile projectile, BitReader bitReader, BinaryReader binaryReader)
		=> home = bitReader.ReadBit() ? binaryReader.Read7BitEncodedInt() : 0;

	internal Attack KindOf(Projectile projectile)
	{
		int type = projectile.type;
		if (projectile.minion || projectile.sentry || ProjectileID.Sets.MinionShot[type] || ProjectileID.Sets.SentryShot[type])
			return Attack.Summon;
		if (ProjectileID.Sets.Explosive[type] || projectile.aiStyle == ProjAIStyleID.Explosive)
			return Attack.Blast;
		bool isSteered = projectile.aiStyle == ProjAIStyleID.MagicMissile; // It follows the mouse of the player.
		if (ProjectileID.Sets.CultistIsResistantTo[type] && !isSteered) // The game's own list of what finds its target by itself.
			return Attack.Homing;
		return isDirect ? Attack.Shot : Attack.Indirect;
	}
}

/// <summary>The server refuses hits on people from players who are not at war with them.</summary>
public class HitGuard : ModSystem
{
	public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
	{
		if (messageType != MessageID.DamageNPC || Main.netMode != NetmodeID.Server)
			return false;
		long start = reader.BaseStream.Position;
		int target = reader.ReadInt16();
		reader.BaseStream.Position = start;
		if (target < 0 || target >= Main.maxNPCs || !Main.npc[target].active || Main.npc[target].GetGlobalNPC<Member>().Home is not Place home)
			return false;
		return !War.IsAtWar(Main.player[playerNumber], home) && !Member.IsThiefOf(Main.npc[target], Main.player[playerNumber]);
	}
}
