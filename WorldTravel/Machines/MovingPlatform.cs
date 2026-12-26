using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WorldTravel.Machines;

/// <summary>
/// Something to stand on that moves. Players can jump on it from below and drop through with the down key.
/// A new kind only decides its next step in <see cref="NextStep"/>. All computers calculate the same movement;
/// the server only sends something when a decision changes (<c>NPC.netUpdate</c>).
/// </summary>
public abstract class MovingPlatform : ModNPC
{
	private const float LargestCorrection = 0.5f, TooFar = 96;

	private Vector2 correction;
	private bool placed;

	/// <summary>Left top corner of the surface.</summary>
	public Vector2 Place { get; private set; }

	/// <summary>Where it goes in the next update. Known in advance, because players move before monsters do.</summary>
	public Vector2 Step { get; private set; }

	/// <summary>The movement from <see cref="Place"/> in the next update. Runs on all computers.</summary>
	protected abstract Vector2 NextStep();

	public override void SetStaticDefaults()
	{
		NPCID.Sets.MustAlwaysDraw[Type] = true;
		NPCID.Sets.ImmuneToAllBuffs[Type] = true;
		NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
	}

	public override void SetDefaults()
	{
		NPC.lifeMax = 1;
		NPC.immortal = NPC.dontTakeDamage = NPC.dontTakeDamageFromHostiles = true;
		NPC.noGravity = NPC.noTileCollide = NPC.behindTiles = NPC.netAlways = true;
		NPC.knockBackResist = 0;
		NPC.npcSlots = 0; // Does not keep monsters from appearing.
		NPC.aiStyle = -1;
		NPC.ShowNameOnHover = false;
	}

	public override bool CheckActive() => false;
	public override bool? CanBeHitByItem(Player player, Item item) => false;
	public override bool? CanBeHitByProjectile(Projectile projectile) => false;

	protected void PutAt(Vector2 place)
	{
		Place = NPC.position = place;
		Step = correction = Vector2.Zero;
		placed = true;
	}

	public sealed override void AI()
	{
		if (!placed)
			return;
		Place += Step;
		Step = NextStep();
		if (correction != Vector2.Zero)
		{
			Vector2 part = Vector2.Clamp(correction, new Vector2(-LargestCorrection), new Vector2(LargestCorrection));
			Step += part;
			correction -= part;
		}
		NPC.position = Place;
		NPC.velocity = NPC.netOffset = Vector2.Zero;
		NPC.timeLeft = NPC.activeTime;
		Update();
	}

	/// <summary>Decisions, light and sound, after it has moved.</summary>
	protected virtual void Update()
	{
	}

	public override void SendExtraAI(BinaryWriter writer)
	{
		writer.WriteVector2(Place);
		writer.WriteVector2(Step);
	}

	public override void ReceiveExtraAI(BinaryReader reader)
	{
		Vector2 place = reader.ReadVector2(), step = reader.ReadVector2();
		if (!placed || Vector2.Distance(place, Place) > TooFar)
		{
			PutAt(place);
			Step = step;
		}
		else
			correction = place - Place; // Moves there a little at a time, so that nobody is shaken off.
	}

	private bool IsAbove(Player player) => player.position.X + player.width > Place.X && player.position.X < Place.X + NPC.width;

	/// <param name="tolerance">In pixels. The server knows the place of a player only roughly.</param>
	public bool IsStoodOnBy(Player player, float tolerance)
		=> player.active && !player.dead && !player.ghost && IsAbove(player) && player.velocity.Y == 0 && Math.Abs(player.position.Y + player.height - Place.Y) <= tolerance;

	/// <summary>Called before the player moves. Holds them on the surface.</summary>
	internal bool TryCarry(Player player)
	{
		float feet = player.position.Y + player.height, next = Place.Y + Step.Y, speed = player.velocity.Y;
		if (!placed || !IsAbove(player) || speed < Math.Min(0, Step.Y))
			return false; // Jumps faster than the platform rises.

		bool stands = Math.Abs(feet - Place.Y) <= (player.whoAmI == Main.myPlayer ? 2 : 24); // Others are drawn where they were a moment ago.
		bool lands = feet <= Place.Y + 4 && feet + speed >= next;
		var target = new Vector2(player.position.X + Step.X, next - player.height);
		if (!stands && !lands || Collision.SolidCollision(target, player.width, player.height))
			return false;

		player.position = target;
		player.velocity.Y = 0;
		player.fallStart = player.fallStart2 = (int)(target.Y / 16);
		return true;
	}
}

public class PlatformRider : ModPlayer
{
	public override void PreUpdateMovement()
	{
		if (Player.dead || Player.ghost || Player.controlDown || Player.gravDir < 0 || Player.grappling[0] >= 0 || Player.pulley)
			return;
		foreach (NPC npc in Main.ActiveNPCs)
		{
			if (npc.ModNPC is MovingPlatform platform && platform.TryCarry(Player))
				return;
		}
	}
}
