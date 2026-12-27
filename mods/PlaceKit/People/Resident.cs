using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlaceKit.Events;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.People;

/// <summary>
/// The body of a <see cref="Persona"/>. The server says what somebody does and where; all computers let them walk there.
/// Nobody dies unless the rules allow it: they fall, and come back the next day.
/// </summary>
public class Resident : ModNPC
{
	private const float Walking = 1.1f, Running = 2.8f;
	private const int FallTime = 180, StuckAfter = 8 * 60, Regular = 600;
	private const int SeenWithin = 75 * 16;

	private int thought, still, hop;
	private float lastDistance, walked;
	private readonly List<Point> doors = new(); // That this one has opened and not closed yet.
	private Player partner;
	private int rope = -1; // The column in which they climb.
	private bool isClimbing, isClimbingDown;

	/// <summary>Number in the <see cref="Population"/> of the place.</summary>
	public int PersonaId { get; private set; }

	/// <summary>Null until this computer knows the place.</summary>
	public Place Home => NPC.GetGlobalNPC<Member>().Home;
	public Persona Persona => Home?.Get<Population>().ById(PersonaId);
	public string Side => NPC.GetGlobalNPC<Member>().Side;

	// These are sent by the game itself.
	public Habit Habit => PlaceContent.Get<Habit>((int)NPC.ai[0]);
	private Point? Goal => NPC.ai[1] == 0 ? null : new Point((int)NPC.ai[1], (int)NPC.ai[2]);

	/// <summary>Updates until somebody who was knocked out is carried away. 0 for everybody who stands.</summary>
	private ref float Fallen => ref NPC.ai[3];

	public bool IsDown => Fallen > 0;

	/// <summary>Updates since the last goal was chosen or reached.</summary>
	public int HabitTime { get; private set; }
	public bool HasArrived { get; private set; }

	public override string Texture => "Terraria/Images/NPC_" + NPCID.Guide;
	public override string LocalizationCategory => "People";

	public override void SetStaticDefaults()
	{
		Main.npcFrameCount[Type] = Main.npcFrameCount[NPCID.Guide];
		NPCID.Sets.ActsLikeTownNPC[Type] = true;
		NPCID.Sets.NoTownNPCHappiness[Type] = true;
		NPCID.Sets.SpawnsWithCustomName[Type] = true;
		NPCID.Sets.UsesMultiplayerProximitySyncing[Type] = false; // Their orders are enough.
		NPCID.Sets.NPCBestiaryDrawOffset[Type] = new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true };
	}

	public override void SetDefaults()
	{
		(NPC.width, NPC.height) = (18, 40);
		(NPC.lifeMax, NPC.defense, NPC.damage, NPC.knockBackResist) = (120, 6, 0, 0.5f);
		(NPC.friendly, NPC.aiStyle, NPC.npcSlots) = (true, -1, 0);
		(NPC.HitSound, NPC.DeathSound) = (SoundID.NPCHit1, null);
	}

	// Coming and going. Only where the world is calculated.

	internal static void Appear(Place place, Persona persona)
	{
		Point start = place.SpotsOf("bed").Select(spot => (Point?)spot.Tile).ElementAtOrDefault(persona.Bed) ?? place.Area.Center;
		start = GroundAt(start) ?? start;
		NPC npc = NPC.NewNPCDirect(null, start.X * 16 + 8, start.Y * 16, ModContent.NPCType<Resident>());
		if (npc.whoAmI == Main.maxNPCs)
			return;
		Member.Join(npc, place);
		var body = (Resident)npc.ModNPC;
		body.PersonaId = persona.Id;
		npc.GivenName = persona.DisplayName;
		body.Decide();
		if (body.Goal is Point goal) // They have been there for a while.
			body.MoveTo(goal);
		npc.netUpdate = true;
	}

	internal static void Vanish(NPC npc)
	{
		if (npc == null)
			return;
		npc.active = false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
	}

	public override void SendExtraAI(BinaryWriter writer) => writer.Write7BitEncodedInt(PersonaId);
	public override void ReceiveExtraAI(BinaryReader reader) => PersonaId = reader.Read7BitEncodedInt();

	public override bool CheckActive() => false;
	public override bool NeedSaving() => false; // The place remembers them.
	public override bool CanChat() => !IsDown;

	// Falling.

	public override bool CheckDead()
	{
		if (PlaceKitConfig.Rules.PeopleCanDie || Home == null || Home.Get<Happening>().Event is { PeopleCanDie: true })
		{
			if (Atlas.IsAuthority && Persona is Persona dead)
				Home.Get<Population>().Remove(dead);
			return true;
		}
		(NPC.life, NPC.dontTakeDamage) = (1, true);
		if (!IsDown && Atlas.IsAuthority)
		{
			Fallen = FallTime;
			NPC.netUpdate = true;
		}
		return false;
	}

	// Every update.

	public override void AI()
	{
		if (Persona is not Persona persona)
		{
			if (Atlas.IsAuthority)
				Vanish(NPC); // The place is gone.
			return;
		}
		NPC.dontTakeDamage = IsDown;
		if (IsDown)
		{
			NPC.velocity.X *= 0.85f;
			if (--Fallen <= 0 && Atlas.IsAuthority)
			{
				Home.Get<Population>().KnockOut(persona);
				Vanish(NPC);
			}
			else
				Fallen = Math.Max(Fallen, 1); // Only the server lets them disappear.
			return;
		}
		if (!Main.dedServ)
		{
			NPC.GivenName = persona.DisplayName; // In the language of this player.
			Bubbles.Update(this);
		}

		HabitTime++;
		if (Atlas.IsAuthority)
			Think();
		if (Partner() is Player partner)
		{
			NPC.velocity.X *= 0.8f;
			NPC.direction = NPC.spriteDirection = partner.Center.X > NPC.Center.X ? 1 : -1;
			return;
		}
		Go();
		if (HasArrived)
			Habit?.Act(this);
	}

	/// <summary>The player who talks to them.</summary>
	public Player Partner()
	{
		if ((Main.GameUpdateCount + (uint)NPC.whoAmI) % 6 == 0 || partner != null && (!partner.active || partner.talkNPC != NPC.whoAmI))
			partner = FindPartner();
		return partner;
	}

	private Player FindPartner()
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.talkNPC == NPC.whoAmI)
				return player;
		}
		return null;
	}

	private void Think()
	{
		// Not all in the same update.
		if ((++thought + NPC.whoAmI) % 60 == 0)
		{
			Decide();
			if (NPC.life < NPC.lifeMax && !Home.State.IsDangerous)
				NPC.life = Math.Min(NPC.lifeMax, NPC.life + 4);
		}
		if ((thought + NPC.whoAmI) % Regular == 0)
			NPC.netUpdate = true;
		CloseDoorsBehind();
	}

	/// <summary>Chooses what to do now.</summary>
	private void Decide()
	{
		const float Loyalty = 2; // To what they already do, so that nobody changes back and forth.
		Habit best = null;
		float strongest = 0;
		foreach (PlaceContent content in PlaceContent.All<Habit>())
		{
			var habit = (Habit)content;
			float wish = habit.Wish(this);
			if (wish > 0 && habit == Habit)
				wish += Loyalty;
			if (wish > strongest)
				(best, strongest) = (habit, wish);
		}
		if (best == null || best == Habit && HabitTime > 0 && (best.Seconds == 0 || HabitTime < best.Seconds * 60))
			return;
		Point goal = best.Goal(this) ?? Point.Zero;
		bool isNew = best != Habit || goal != (Goal ?? Point.Zero);
		(NPC.ai[0], NPC.ai[1], NPC.ai[2]) = (best.Type, goal.X, goal.Y);
		if (!isNew && best.Seconds == 1)
			return; // Keeps the rhythm of a fight.
		(HabitTime, HasArrived, still) = (best.Seconds == 1 ? HabitTime : 0, false, 0);
		NPC.netUpdate |= isNew;
	}

	private void Go()
	{
		Habit habit = Habit;
		if (Goal is not Point goal || habit == null)
		{
			HasArrived = true;
			NPC.velocity.X *= 0.8f;
			return;
		}
		Vector2 target = goal.ToWorldCoordinates(8, 0);
		if (Climb(target))
		{
			HasArrived = false;
			if (Atlas.IsAuthority)
				HelpIfStuck(goal, Vector2.Distance(target, NPC.Bottom));
			return;
		}
		float away = target.X - NPC.Center.X, distance = Vector2.Distance(target, NPC.Bottom);
		HasArrived = Math.Abs(away) < habit.Reach && Math.Abs(target.Y - NPC.Bottom.Y) < 40;
		if (Math.Abs(away) < habit.Reach)
		{
			NPC.velocity.X *= 0.7f;
			if (habit.Reach > 20)
				NPC.direction = NPC.spriteDirection = away > 0 ? 1 : -1;
		}
		else
			Walk(Math.Sign(away), habit.Hurries ? Running : Walking);
		if (Atlas.IsAuthority && !HasArrived)
			HelpIfStuck(goal, distance);
	}

	/// <summary>Uses a rope or ladder in the house to get to another floor.</summary>
	/// <returns>False when there is nothing to climb, or no need.</returns>
	private bool Climb(Vector2 target)
	{
		const int near = 14; // Tiles between the goal and the rope.
		float up = NPC.Bottom.Y - target.Y;
		isClimbingDown = false;
		if (Math.Abs(up) < (isClimbing ? 2 : 40) || Math.Abs(target.X - NPC.Center.X) > near * 32)
			return isClimbing = false;
		// Seen from the upper floor, a rope hangs down through it; from the lower one, it hangs right there.
		int middle = (int)target.X / 16;
		if (HabitTime % 30 == 0 || rope < 0)
			rope = FindRope(middle, near, (int)Math.Min(NPC.Bottom.Y, target.Y) / 16 + 1, (int)Math.Max(NPC.Bottom.Y, target.Y) / 16 - 1);
		if (rope < 0)
			return isClimbing = false;
		float away = rope * 16 + 8 - NPC.Center.X;
		if (Math.Abs(away) > 5 && !isClimbing)
		{
			Walk(Math.Sign(away), Habit.Hurries ? Running : Walking);
			return true;
		}
		isClimbing = true;
		isClimbingDown = up < 0;
		NPC.velocity = new Vector2(away * 0.2f, up > 0 ? -Math.Min(2, up) - 0.3f : Math.Min(2, -up)); // A little more against the weight.
		return true;
	}

	/// <summary>The nearest column with a rope through all these rows, or -1.</summary>
	private static int FindRope(int middle, int distance, int top, int bottom)
	{
		for (int i = 0; i <= distance * 2; i++)
		{
			int x = middle + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
			bool isThere = top <= bottom && WorldGen.InWorld(x, top, 5);
			for (int y = top; isThere && y <= bottom; y++)
				isThere = Main.tile[x, y] is { HasTile: true } tile && Main.tileRope[tile.TileType];
			if (isThere)
				return x;
		}
		return -1;
	}

	public override bool? CanFallThroughPlatforms() => isClimbingDown;

	private void Walk(int direction, float speed)
	{
		NPC.direction = NPC.spriteDirection = direction;
		NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X + direction * 0.12f, -speed, speed);
		if (NPC.velocity.Y == 0 && Atlas.IsAuthority)
			OpenDoorAhead(direction);
		if (NPC.collideX && NPC.velocity.Y == 0 && --hop <= 0)
			(NPC.velocity.Y, hop) = (-6.2f, 20);
		Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY);
	}

	/// <summary>Whoever cannot get to the goal is brought there, if possible while nobody looks.</summary>
	private void HelpIfStuck(Point goal, float distance)
	{
		still = distance < lastDistance - 0.5f ? Math.Max(0, still - 2) : still + 1;
		lastDistance = distance;
		if (still < StuckAfter || still < StuckAfter * 4 && (IsSeen(NPC.Center) || IsSeen(goal.ToWorldCoordinates())))
			return;
		MoveTo(goal);
		NPC.netUpdate = true;
	}

	private static bool IsSeen(Vector2 place)
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (player.DistanceSQ(place) < (float)SeenWithin * SeenWithin)
				return true;
		}
		return false;
	}

	private void MoveTo(Point tile)
	{
		NPC.Bottom = tile.ToWorldCoordinates(8, 0);
		NPC.velocity = Vector2.Zero;
		still = 0;
	}

	/// <summary>The first tile below that somebody can stand on, or above when this one is solid. The feet stand on its upper edge.</summary>
	public static Point? GroundAt(Point tile)
	{
		for (int y = tile.Y; y > tile.Y - 12 && y > 10; y--) // Out of the ground.
		{
			if (IsFree(tile.X, y - 1))
			{
				for (int below = y; below < y + 30 && below < Main.maxTilesY - 10; below++)
				{
					if (Main.tile[tile.X, below] is { HasUnactuatedTile: true } ground && (Main.tileSolid[ground.TileType] || Main.tileSolidTop[ground.TileType]))
						return new Point(tile.X, below);
				}
				return null;
			}
		}
		return null;
	}

	private static bool IsFree(int x, int y) => WorldGen.InWorld(x, y, 5) && !Collision.SolidCollision(new Vector2(x * 16, y * 16 - 32), 16, 48);

	private void OpenDoorAhead(int direction)
	{
		if (OpenDoor(NPC, direction) is Point door)
			doors.Add(door);
	}

	/// <summary>Opens the door in front of somebody. Only where the world is calculated.</summary>
	/// <returns>Where it is, or null when there is none.</returns>
	internal static Point? OpenDoor(NPC npc, int direction)
	{
		int x = (int)((direction > 0 ? npc.position.X + npc.width + 6 : npc.position.X - 6) / 16), y = (int)((npc.Bottom.Y - 8) / 16);
		if (!WorldGen.InWorld(x, y, 5) || Main.tile[x, y] is not { HasTile: true } tile || TileLoader.OpenDoorID(tile) < 0 || !WorldGen.OpenDoor(x, y, direction))
			return null;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.ToggleDoorState, -1, -1, null, 0, x, y, direction);
		return new Point(x, y);
	}

	private void CloseDoorsBehind() => doors.RemoveAll(door => Math.Abs(door.X * 16 + 8 - NPC.Center.X) >= 40 && CloseDoor(door));

	/// <returns>False when somebody stands in it. Then it is tried again.</returns>
	private static bool CloseDoor(Point door)
	{
		if (Main.tile[door.X, door.Y] is not { HasTile: true } tile || TileLoader.CloseDoorID(tile) < 0)
			return true; // Closed by somebody else, or gone.
		if (!WorldGen.CloseDoor(door.X, door.Y))
			return false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.ToggleDoorState, -1, -1, null, 1, door.X, door.Y, 0);
		return true;
	}

	// Talking.

	public override string GetChat() => Conversation.Begin(this);
	public override void SetChatButtons(ref string button, ref string button2) => Conversation.SetButtons(ref button, ref button2);
	public override void OnChatButtonClicked(bool firstButton, ref string shopName) => Conversation.Press(firstButton);

	// Drawing.

	private Pose PoseNow()
	{
		if (IsDown)
			return Pose.Lie;
		if (Partner() != null)
			return Main.GameUpdateCount / 30 % 3 == 0 ? Pose.Talk : Pose.Stand;
		return HasArrived && Habit != null ? Habit.Pose : Pose.Stand;
	}

	public override void FindFrame(int frameHeight) => walked = Math.Abs(NPC.velocity.X) > 0.3f && !IsDown ? walked + Math.Abs(NPC.velocity.X) * 1.3f : 0;

	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (Persona is Persona persona)
			Look.Of(persona).Draw(spriteBatch, NPC, screenPos, drawColor, walked > 0 ? Pose.Stand : PoseNow(), walked > 0 ? walked : null);
		return false;
	}

	public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => Bubbles.Draw(this, spriteBatch, screenPos);
}
