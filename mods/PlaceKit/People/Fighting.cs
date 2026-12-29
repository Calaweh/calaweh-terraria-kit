using System;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace PlaceKit.People;

/// <summary>
/// Goes to an enemy of the place and swings a weapon, with the damage, speed and size that it has for a player.
/// Guards and the brave look for the enemy. Others only fight back when one comes close, and hide when they are hurt.
/// </summary>
public class Defend : Habit
{
	private const int Rest = 14; // Updates between two blows.
	private const int Sight = 60 * 16, Close = 9 * 16, HiredSight = 28 * 16, OwnSight = 12 * 16;

	public override float Wish(Resident who)
	{
		bool isHired = who.Persona.IsHired || who.Persona.Order is { Helps: not null } or { Attacks: not null };
		if (!who.Home.State.IsDangerous && !isHired && !Keeps(who) || who.Weapon is not Item weapon || !Uses(weapon) || FindEnemy(who) is not Entity enemy)
			return 0;
		if (isHired || Keeps(who) || Defends(who))
			return 110;
		bool isClose = enemy.Distance(who.NPC.Center) < NearEnough;
		return isClose && !who.Persona.Temper.IsTimid && who.NPC.life > who.NPC.lifeMax / 2 ? 105 : 0;
	}

	public override Point? Goal(Resident who) => FindEnemy(who)?.Bottom.ToTileCoordinates();
	public override int Seconds => 1;
	public override float Reach => 40;
	public override bool Hurries => true;
	public override Pose Pose => Pose.Fight;

	/// <summary>In pixels: from here on also those fight who would rather hide.</summary>
	protected virtual float NearEnough => Close;

	/// <summary>Whether this is the way to fight with this weapon.</summary>
	protected virtual bool Uses(Item weapon) => !IsBow(weapon);

	public static bool IsBow(Item weapon) => weapon.useStyle == ItemUseStyleID.Shoot;

	/// <summary>In updates, from one blow to the next.</summary>
	public static int Pace(Item weapon) => weapon.useAnimation + Rest;

	/// <summary>In tiles: how far from the place an enemy still matters.</summary>
	protected virtual float Around => 10;

	/// <summary>Whether they can do anything about this one.</summary>
	protected virtual bool Takes(Resident who, Entity enemy) => true;

	protected Entity FindEnemy(Resident who)
	{
		Entity nearest = null;
		float best = Sight;
		foreach (NPC npc in Main.ActiveNPCs)
			Offer(npc, IsEnemy(who, npc));
		foreach (Player player in Main.ActivePlayers)
			Offer(player, !player.dead && War.IsAtWar(player, who.Home));
		return nearest;

		void Offer(Entity entity, bool isEnemy)
		{
			if (isEnemy && entity.Distance(who.NPC.Center) is float distance && (entity is NPC { ModNPC: Hearts.HeartBody } ? Sight - 1 : distance) is var rank && rank < best && (who.Persona.IsHired ? distance < HiredSight : (Helped(who) ?? Attacked(who) ?? who.Home).DistanceTo(entity.Center) < Around || IsAtThem(who, entity, distance)) && Takes(who, entity))
				(nearest, best) = (entity, rank); // Soldiers go for the heart, however far, when nobody stands in their way.
		}
	}

	/// <summary>Guards and officials do not wait for the village to be in danger.</summary>
	private static bool Keeps(Resident who) => who.Persona.Job is { IsGuard: true } or { IsOfficial: true };

	/// <summary>A monster near them, wherever they are: they defend themselves.</summary>
	private static bool IsAtThem(Resident who, Entity enemy, float distance)
		=> distance < OwnSight && enemy is NPC and not { ModNPC: Resident } && Keeps(who) && Collision.CanHitLine(who.NPC.position, who.NPC.width, who.NPC.height, enemy.position, enemy.width, enemy.height);

	private static Place Helped(Resident who) => who.Persona.Order?.Helps is string key ? Atlas.Find(key) : null;

	private static Place Attacked(Resident who) => who.Persona.Order?.Attacks is string key ? Atlas.Find(key) : null;

	internal static bool Threatens(Resident who, NPC npc) => IsEnemy(who, npc);

	protected static bool IsEnemy(Resident who, NPC npc)
	{
		if (npc.ModNPC is Resident other) // Of a place that this one is at war with, or on the other side in a fight.
			return other != who && !other.IsDown && !npc.dontTakeDamage && (Side.AreEnemies(who.Side, other.Side) || Meet(who, other) || Meet(other, who));
		if (npc.ModNPC is Hearts.HeartBody heart)
			return who.Persona.Order is Invade { IsBack: false } order && order.To == heart.Home?.Key && Side.AreEnemies(who.Side, Side.Of(npc));
		if (npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter)
			return false;
		string side = Side.Of(npc);
		return Side.AreEnemies(who.Side, side) || who.Persona.IsHired && !npc.immortal || Helped(who) is Place friend && Side.AreEnemies(Side.Of(friend), side);
	}

	/// <summary>One helps where the other one attacks.</summary>
	internal static bool Meet(Resident one, Resident other) => one.Persona?.Order?.Helps is string place && place == other.Persona?.Order?.Attacks;

	public override void Act(Resident who)
	{
		if (who.Weapon is not Item weapon || who.HabitTime % Pace(weapon) != weapon.useAnimation / 2) // When the weapon is in front of them.
			return;
		NPC npc = who.NPC;
		int length = 20 + (int)(Math.Max(weapon.width, weapon.height) * weapon.scale);
		var reach = new Rectangle((int)npc.Center.X - (npc.direction < 0 ? length : 12), (int)npc.position.Y - 16, length + 12, npc.height + 24);
		if (Atlas.IsAuthority)
		{
			foreach (NPC enemy in Main.ActiveNPCs)
			{
				if (enemy.Hitbox.Intersects(reach) && IsEnemy(who, enemy))
					enemy.SimpleStrikeNPC(weapon.damage, npc.direction, knockBack: weapon.knockBack);
			}
		}
		if (!Main.dedServ && Main.LocalPlayer is { dead: false } player && player.Hitbox.Intersects(reach) && War.IsAtWar(player, who.Home))
			player.Hurt(PlayerDeathReason.ByNPC(npc.whoAmI), weapon.damage, npc.direction);
	}
}

/// <summary>Stands still as soon as an enemy is in sight, and shoots arrows.</summary>
public class Shoot : Defend
{
	private const int Range = 26 * 16;
	private const float ArrowSpeed = 3, ArrowWeight = 0.1f; // A wooden arrow flies this much faster than the bow says, and falls after a moment.
	private const int FliesStraight = 15; // Updates.

	protected override float NearEnough => Range;
	protected override bool Uses(Item weapon) => IsBow(weapon);

	public override Point? Goal(Resident who) => FindEnemy(who) is Entity enemy && !CanSee(who, enemy) ? enemy.Bottom.ToTileCoordinates() : null;
	public override float Reach => 10;

	protected virtual bool CanSee(Resident who, Entity enemy) =>
		enemy.Distance(who.NPC.Center) < Range && Collision.CanHitLine(who.NPC.position, who.NPC.width, 20, enemy.position, enemy.width, enemy.height);

	public override void Act(Resident who)
	{
		if (who.Weapon is not Item bow || who.HabitTime % Pace(bow) > 0 || FindEnemy(who) is not Entity enemy || !CanSee(who, enemy)) // They do not turn while they shoot.
			return;
		NPC npc = who.NPC;
		float speed = bow.shootSpeed + ArrowSpeed, duration = enemy.Distance(npc.Center) / speed, falls = Math.Max(0, duration - FliesStraight);
		Vector2 target = enemy.Center + enemy.velocity * duration * 0.5f - new Vector2(0, ArrowWeight / 2 * falls * falls);
		who.Aim = npc.DirectionTo(target);
		npc.direction = npc.spriteDirection = who.Aim.X < 0 ? -1 : 1;
		if (Main.netMode != NetmodeID.Server)
			Terraria.Audio.SoundEngine.PlaySound(bow.UseSound, npc.Center);
		if (!Atlas.IsAuthority)
			return;
		int arrow = enemy is Player ? ProjectileID.WoodenArrowHostile : ProjectileID.WoodenArrowFriendly;
		int damage = enemy is Player ? bow.damage / 2 : bow.damage; // The game doubles what hostile arrows do.
		Projectile shot = Projectile.NewProjectileDirect(npc.GetSource_FromAI(), npc.Center, who.Aim * speed, arrow, damage + 4, bow.knockBack, Main.myPlayer);
		(shot.npcProj, shot.noDropItem) = (true, true);
	}
}
