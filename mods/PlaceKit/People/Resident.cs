using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PathKit.Game;
using PlaceKit.Events;
using PlaceKit.Life;
using PlaceKit.Places;
using PlaceKit.Sides;
using PlaceKit.Orders;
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
	private Worker worker;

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

	/// <summary>What they fight with, or null.</summary>
	public Item Weapon => Persona?.Weapon is int type and > 0 ? ContentSamples.ItemsByType[type] : null;

	/// <summary>The direction of their last shot.</summary>
	public Vector2 Aim { get; internal set; }
	public bool HasArrived { get; private set; }

	/// <summary>The item they work with right now, or 0.</summary>
	public int Hand { get; private set; }

	/// <summary>Brings goods to another place at the moment.</summary>
	public bool HasGoods { get; private set; }

	/// <summary>Only where the world is calculated.</summary>
	public Worker Worker => worker ??= new Worker(this);

	internal bool HasNoGoal => Goal == null;
	internal int GoalX => Goal?.X ?? 0;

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

	/// <param name="where">Null for their bed.</param>
	internal static void Appear(Place place, Persona persona, Point? where = null)
	{
		Point start = place.SpotsOf("bed").Select(spot => (Point?)spot.Tile).ElementAtOrDefault(persona.Bed) ?? place.Area.Center;
		if (where == null && !HasFloor(start)) // The house is gone.
			where = Hearts.Heart.RevivalOf(place);
		start = where ?? GroundAt(start) ?? start;
		NPC npc = NPC.NewNPCDirect(null, start.X * 16 + 8, start.Y * 16, ModContent.NPCType<Resident>());
		if (npc.whoAmI == Main.maxNPCs)
			return;
		Member.Join(npc, place);
		var body = (Resident)npc.ModNPC;
		body.PersonaId = persona.Id;
		npc.GivenName = persona.DisplayName;
		body.Strengthen(persona);
		npc.life = npc.lifeMax;
		body.Decide();
		if (where == null && body.Goal is Point goal && body.Habit.HasToArrive && HasFloor(goal)) // They have been there for a while.
			body.MoveTo(goal);
		npc.netUpdate = true;
	}

	/// <summary>Their life and defense, which grow and change with what they wear.</summary>
	private void Strengthen(Persona persona)
	{
		int most = persona.Get<MaxLife>();
		if (most > NPC.lifeMax)
			NPC.life += most - NPC.lifeMax;
		NPC.lifeMax = most;
		NPC.life = Math.Min(NPC.life, most);
		NPC.defense = NPC.defDefense + persona.Outfit.Defense;
	}

	internal static void Vanish(NPC npc)
	{
		if (npc == null)
			return;
		npc.active = false;
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
	}

	public override void SendExtraAI(BinaryWriter writer)
	{
		writer.Write7BitEncodedInt(PersonaId);
		writer.Write7BitEncodedInt(Hand);
		writer.Write7BitEncodedInt(NPC.lifeMax);
		writer.Write7BitEncodedInt(NPC.defense);
		writer.Write(NPC.direction > 0);
		writer.Write(HasGoods);
	}

	public override void ReceiveExtraAI(BinaryReader reader)
	{
		(PersonaId, Hand) = (reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
		(NPC.lifeMax, NPC.defense) = (reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
		bool isRight = reader.ReadBoolean();
		HasGoods = reader.ReadBoolean();
		if (Hand > 0)
			NPC.direction = NPC.spriteDirection = isRight ? 1 : -1;
	}

	public override bool CheckActive() => false;
	public override bool NeedSaving() => false; // The place remembers them.
	public override bool CanChat() => !IsDown;

	// Falling.

	public override bool CheckDead()
	{
		if (!IsDown && Atlas.IsAuthority && Persona?.Order is Journey load)
			load.Drop(NPC.Center);
		if (!IsDown && Atlas.IsAuthority && Persona is Persona fallen)
			Home?.Get<Mischief>().Drop(fallen, NPC.Center);
		if (PlaceKitConfig.Rules.PeopleCanDie || Home == null || Home.Get<Happening>().Event is { PeopleCanDie: true } || Home.Get<Bands.Roaming>().PeopleCanDie)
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
		if (Habit is Patrol && !Main.dedServ)
			Lighting.AddLight(NPC.Center, 0.9f, 0.7f, 0.4f);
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
			Hand = 0;
			NPC.velocity = Walker.Of(NPC).IsClimbing ? new Vector2(0, -0.3f) : new Vector2(NPC.velocity.X * 0.8f, NPC.velocity.Y); // Holds the rope.
			NPC.direction = NPC.spriteDirection = partner.Center.X > NPC.Center.X ? 1 : -1;
			return;
		}
		if (Atlas.IsAuthority)
		{
			Worker.Update(Habit is Labour);
			bool hasGoods = persona.Order is Life.Journey { Count: > 0 };
			NPC.netUpdate |= hasGoods != HasGoods;
			HasGoods = hasGoods;
		}
		Go();
		if (HasArrived)
			Habit?.Act(this);
	}

	/// <summary>The player who talks to them.</summary>
	public Player Partner()
	{
		if ((Main.GameUpdateCount + (uint)NPC.whoAmI) % 6 == 0 || partner != null && (!partner.active || !Conversation.Talks(partner, this)))
			partner = FindPartner();
		return partner;
	}

	private Player FindPartner()
	{
		foreach (Player player in Main.ActivePlayers)
		{
			if (Conversation.Talks(player, this))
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
			if (Persona is Persona persona)
				Strengthen(persona);
			if (NPC.life < NPC.lifeMax && !Home.State.IsDangerous)
				NPC.life = Math.Min(NPC.lifeMax, NPC.life + 4);
		}
		if ((thought + NPC.whoAmI) % Regular == 0)
			NPC.netUpdate = true;
		CloseDoorsBehind();
	}

	/// <summary>For somebody at work: where to go next, or null to stay.</summary>
	internal void GoTo(Point? feet)
	{
		Point goal = feet ?? Point.Zero;
		if (goal == (Goal ?? Point.Zero))
			return;
		(NPC.ai[1], NPC.ai[2]) = (goal.X, goal.Y);
		(HabitTime, HasArrived, still, lastDistance) = (0, false, 0, float.MaxValue);
		if (feet == null)
			Walker.Of(NPC).Stop();
		NPC.netUpdate = true;
	}

	/// <summary>Shows a tool in the hand. 0 puts it away.</summary>
	internal void Use(int item, int direction)
	{
		if (Hand == item && (item == 0 || direction == NPC.direction))
			return;
		Hand = item;
		if (item > 0)
			NPC.direction = NPC.spriteDirection = direction;
		NPC.netUpdate = true;
	}

	private Trait[] traits = Array.Empty<Trait>();
	private int[] traitValues;

	private void LookAtTraits()
	{
		if (Persona is not Persona persona || (thought / 60 % 30 != 0 && traits.Length > 0)) // Characters do not change quickly.
			return;
		traits = PlaceContent.All<Stat>().OfType<Trait>().ToArray();
		traitValues = Array.ConvertAll(traits, persona.Get);
	}

	/// <summary>Chooses what to do now.</summary>
	internal void Decide()
	{
		const float Loyalty = 2; // To what they already do, so that nobody changes back and forth.
		Habit best = null;
		float strongest = 0;
		LookAtTraits();
		foreach (PlaceContent content in PlaceContent.All<Habit>())
		{
			var habit = (Habit)content;
			float wish = habit.Wish(this);
			for (int i = 0; wish > 0 && i < traits.Length; i++)
				wish = traits[i].Change(this, habit, wish, traitValues[i]);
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
		lastDistance = float.MaxValue;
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
		Walker walker = Walker.Of(NPC);
		float away = target.X - NPC.Center.X, high = Math.Abs(target.Y - NPC.Bottom.Y), speed = habit.Hurries || Persona.IsHired || Persona.Order is { Hurries: true } ? Running : Walking;
		HasArrived = Math.Abs(away) < habit.Reach && high < (walker.IsClimbing ? 2 : 40);
		if (HasArrived)
		{
			walker.Stop();
			NPC.velocity.X *= 0.7f;
			if (habit.Reach > 20)
				NPC.direction = NPC.spriteDirection = away > 0 ? 1 : -1;
			return;
		}
		bool knowsWay = walker.Follow(NPC, goal, out int direction);
		if (!knowsWay)
			direction = Math.Abs(away) < habit.Reach || !habit.HasToArrive ? 0 : Math.Sign(away);
		if (direction != 0)
			Walk(direction, speed);
		else if (!walker.IsClimbing)
			NPC.velocity.X *= 0.7f;
		bool waits = knowsWay && walker.Left == 0; // For the answer.
		if (Atlas.IsAuthority && habit.HasToArrive && !waits)
			HelpIfStuck(goal, knowsWay ? walker.Left * 16 : Vector2.Distance(target, NPC.Bottom));
	}

	public override bool? CanFallThroughPlatforms() => Walker.Of(NPC).IsGoingDown;

	private void Walk(int direction, float speed)
	{
		NPC.direction = NPC.spriteDirection = direction;
		NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X + direction * 0.12f, -speed, speed);
		if (NPC.velocity.Y == 0 && Atlas.IsAuthority)
			OpenDoorAhead(direction);
		int rise = Walker.Of(NPC).Rise;
		if ((NPC.collideX || rise > 1) && NPC.velocity.Y == 0 && --hop <= 0)
			(NPC.velocity.Y, hop) = (-6.2f, 20);
		Collision.StepUp(ref NPC.position, ref NPC.velocity, NPC.width, NPC.height, ref NPC.stepSpeed, ref NPC.gfxOffY, holdsMatching: rise == 1);
	}

	/// <summary>Whoever cannot get to the goal is brought there, if possible while nobody looks.</summary>
	private void HelpIfStuck(Point goal, float distance)
	{
		still++;
		if (distance < lastDistance - 0.5f || distance > lastDistance + 80) // Nearer than ever, or on another way.
			(still, lastDistance) = (0, distance);
		if (still < StuckAfter || still < StuckAfter * 4 && (IsSeen(NPC.Center) || IsSeen(goal.ToWorldCoordinates())))
			return;
		if (!HasFloor(goal)) // The floor is gone, and they would fall again and again.
		{
			still = 0;
			if (IsSeen(NPC.Center) || Hearts.Heart.RevivalOf(Home) is not Point altar || IsSeen(altar.ToWorldCoordinates()))
				return;
			goal = altar;
		}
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

	internal void MoveTo(Point tile)
	{
		NPC.Bottom = tile.ToWorldCoordinates(8, 0);
		NPC.velocity = Vector2.Zero;
		still = 0;
		Walker.Of(NPC).Stop();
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

	/// <summary>Whether somebody who is brought here stays here.</summary>
	internal static bool HasFloor(Point tile)
	{
		const int deep = 3;
		for (int x = tile.X - 1; x <= tile.X + 1; x++)
		{
			for (int y = tile.Y - 1; y < tile.Y + deep; y++)
			{
				if (WorldGen.InWorld(x, y, 5) && Main.tile[x, y] is { HasUnactuatedTile: true } tile1 && (Main.tileSolid[tile1.TileType] || Main.tileSolidTop[tile1.TileType] || Main.tileRope[tile1.TileType]))
					return true;
			}
		}
		return false;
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
		if (!WorldGen.InWorld(x, y, 5) || Main.tile[x, y] is not { HasTile: true } tile || TileLoader.OpenDoorID(tile) < 0)
			return null;
		if (!WorldGen.OpenDoor(x, y, direction) && !WorldGen.OpenDoor(x, y, direction = -direction)) // Something stands behind it: then towards them, as players do.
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

	/// <summary>Whoever talks to a player puts the tool away.</summary>
	private Pose PoseNow()
	{
		if (IsDown)
			return Pose.Lie;
		if (Partner() != null)
			return Main.GameUpdateCount / 30 % 3 == 0 ? Pose.Talk : Pose.Stand;
		if (Hand > 0)
			return Pose.Work;
		return HasArrived && Habit != null ? Habit.Pose : Pose.Stand;
	}

	public override void FindFrame(int frameHeight) => walked = Math.Abs(NPC.velocity.X) > 0.3f && !IsDown ? walked + Math.Abs(NPC.velocity.X) * 1.3f : 0;

	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (Persona is Persona persona)
		{
			Atlas.ForGlobals(global => global.DrawBehind(this, spriteBatch, screenPos));
			Look.Of(persona).Draw(spriteBatch, NPC, screenPos, drawColor, walked > 0 ? Pose.Stand : PoseNow(), walked > 0 ? walked : null, HabitTime, Aim, Hand);
		}
		return false;
	}

	public override void PostDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) => Bubbles.Draw(this, spriteBatch, screenPos);
}
