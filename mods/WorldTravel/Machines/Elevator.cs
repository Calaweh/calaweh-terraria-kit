using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace WorldTravel.Machines;

/// <summary>Where an elevator belongs, in tiles. <paramref name="Low"/> and <paramref name="High"/> are the floors it stops at.</summary>
public readonly record struct ElevatorShaft(int Left, int Low, int High, int Ceiling, Point Winch);

/// <summary>
/// Rises and sinks when its winch turns. It leaves shortly after someone steps on it, and comes back by itself for a player at the other end.
/// Without power it sinks slowly, so nobody is ever stuck in the shaft.
/// </summary>
public class Elevator : MovingPlatform
{
	public const int Width = 5;
	private const float TopSpeed = 4, SinkSpeed = 1.2f, Acceleration = 0.1f, SlowestArrival = 0.4f, Braking = 0.05f;
	private const int DecisionInterval = 10, BoardingTime = 40, CallTime = 60, SurfaceInPicture = 28;
	private const float CallDistance = 16 * 16, CallHeight = 6 * 16;

	private ElevatorShaft shaft;
	private bool goesUp, powered;
	private bool waitsForLeaving; // Whoever arrives must step off before it moves again.
	private int waited;

	public ElevatorShaft Shaft => shaft;
	public bool Powered => powered;
	public bool GoesUp => goesUp;

	private float Goal => (goesUp ? shaft.High : shaft.Low) * 16;
	private bool Rests => Place.Y == Goal && Step.Y == 0;

	public override string Texture => "WorldTravel/Machines/Art/Elevator";

	public override void SetStaticDefaults()
	{
		base.SetStaticDefaults();
		Main.npcFrameCount[Type] = 2;
	}

	public override void SetDefaults()
	{
		base.SetDefaults();
		NPC.width = Width * 16;
		NPC.height = 16;
	}

	public void Install(ElevatorShaft place)
	{
		shaft = place;
		PutAt(new Vector2(place.Left, place.Low) * 16);
		NPC.netUpdate = true;
	}

	protected override Vector2 NextStep()
	{
		float distance = Math.Abs(Goal - Place.Y);
		if (distance == 0)
			return Vector2.Zero;
		float speed = Math.Min(Math.Abs(Step.Y) + Acceleration, powered ? TopSpeed : SinkSpeed);
		speed = Math.Min(speed, SlowestArrival + distance * Braking);
		return new Vector2(0, Math.Min(speed, distance) * Math.Sign(Goal - Place.Y));
	}

	protected override void Update()
	{
		if (Main.netMode != NetmodeID.MultiplayerClient && Main.GameUpdateCount % DecisionInterval == 0)
			Decide();
		if (Main.dedServ || !powered)
			return;
		foreach (float x in new[] { 6f, NPC.width - 6f })
			Lighting.AddLight(Place + new Vector2(x, -18), 0.3f, 0.75f, 0.85f);
	}

	private void Decide()
	{
		bool turns = Gears.MotionAt(shaft.Winch) != null;
		if (turns != powered)
		{
			powered = turns;
			waited = 0;
			NPC.netUpdate = true;
		}
		if (!powered)
		{
			Send(up: false);
			return;
		}
		if (!Rests)
			return;

		bool ridden = false, here = false, called = false;
		foreach (Player player in Main.ActivePlayers)
		{
			ridden |= IsStoodOnBy(player, 12);
			here |= IsNear(player, goesUp ? shaft.High : shaft.Low);
			called |= IsNear(player, goesUp ? shaft.Low : shaft.High);
		}
		waitsForLeaving &= ridden;
		bool leaves = ridden ? !waitsForLeaving : called && !here;
		waited = leaves ? waited + DecisionInterval : 0;
		if (waited < (ridden ? BoardingTime : CallTime))
			return;
		waitsForLeaving = ridden;
		Send(!goesUp);
	}

	private void Send(bool up)
	{
		if (goesUp == up)
			return;
		goesUp = up;
		waited = 0;
		NPC.netUpdate = true;
	}

	private bool IsNear(Player player, int floor)
		=> !player.dead && Math.Abs(player.Center.X - NPC.Center.X) < CallDistance && Math.Abs(player.position.Y + player.height - floor * 16) < CallHeight;

	public override void SendExtraAI(BinaryWriter writer)
	{
		base.SendExtraAI(writer);
		foreach (int number in new[] { shaft.Left, shaft.Low, shaft.High, shaft.Ceiling, shaft.Winch.X, shaft.Winch.Y })
			writer.Write((ushort)number);
		writer.Write((byte)((goesUp ? 1 : 0) | (powered ? 2 : 0)));
	}

	public override void ReceiveExtraAI(BinaryReader reader)
	{
		bool had = powered, known = shaft != default;
		base.ReceiveExtraAI(reader);
		int[] n = Enumerable.Range(0, 6).Select(_ => (int)reader.ReadUInt16()).ToArray();
		shaft = new ElevatorShaft(n[0], n[1], n[2], n[3], new Point(n[4], n[5]));
		byte state = reader.ReadByte();
		(goesUp, powered) = ((state & 1) != 0, (state & 2) != 0);
		if (known && powered != had)
			SoundEngine.PlaySound(SoundID.Item37 with { Pitch = powered ? -0.6f : -0.9f }, NPC.Center);
	}

	public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
	{
		if (shaft == default)
			return false;
		float ceiling = shaft.Ceiling * 16 - screenPos.Y;
		foreach (int side in new[] { 14, NPC.width - 14 })
		{
			Vector2 foot = Place + new Vector2(side, 0) - screenPos;
			GearTile.DrawChain(spriteBatch, GearTile.Chain, foot, ceiling, 0);
			var pulley = new Vector2(foot.X, ceiling + 22);
			GearTile.DrawWheel(spriteBatch, pulley, 1, (side < 40 ? 1 : -1) * Place.Y / 16, Lighting.GetColor((pulley + screenPos).ToTileCoordinates()));
		}

		Texture2D picture = TextureAssets.Npc[Type].Value;
		Rectangle source = picture.Frame(1, 2, 0, powered ? 1 : 0);
		spriteBatch.Draw(picture, (Place + new Vector2(NPC.width / 2, -SurfaceInPicture) - screenPos).Floor(), source, Lighting.GetColor(NPC.Center.ToTileCoordinates()), 0, new Vector2(source.Width / 2, 0), 1, SpriteEffects.None, 0);
		return false;
	}
}

/// <summary>Remembers the elevators of a world and makes sure that each one exists.</summary>
public class Elevators : ModSystem
{
	private const int CheckInterval = 60, Numbers = 6;

	private static readonly List<ElevatorShaft> shafts = new();

	public static IReadOnlyList<ElevatorShaft> All => shafts;

	public static void Add(ElevatorShaft shaft) => shafts.Add(shaft);

	public override void ClearWorld()
	{
		shafts.Clear();
		Gears.Forget();
	}

	public override void SaveWorldData(TagCompound tag)
	{
		if (shafts.Count > 0)
			tag["shafts"] = shafts.Select(s => new TagCompound { ["left"] = s.Left, ["low"] = s.Low, ["high"] = s.High, ["ceiling"] = s.Ceiling, ["winchX"] = s.Winch.X, ["winchY"] = s.Winch.Y }).ToList();
	}

	public override void LoadWorldData(TagCompound tag)
	{
		shafts.Clear();
		shafts.AddRange(tag.GetList<TagCompound>("shafts").Select(s => new ElevatorShaft(s.GetInt("left"), s.GetInt("low"), s.GetInt("high"), s.GetInt("ceiling"), new Point(s.GetInt("winchX"), s.GetInt("winchY")))));
		int[] n = tag.GetIntArray("elevators"); // Until WorldTravel 0.13: six numbers for each.
		for (int i = 0; i + Numbers <= n.Length; i += Numbers)
			shafts.Add(new ElevatorShaft(n[i], n[i + 1], n[i + 2], n[i + 3], new Point(n[i + 4], n[i + 5])));
	}

	public override void PostUpdateNPCs()
	{
		if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % CheckInterval != 0)
			return;
		foreach (ElevatorShaft shaft in shafts)
		{
			bool exists = false;
			foreach (NPC npc in Main.ActiveNPCs)
				exists |= npc.ModNPC is Elevator elevator && elevator.Shaft == shaft;
			if (exists)
				continue;
			int index = NPC.NewNPC(new EntitySource_WorldEvent(), shaft.Left * 16, shaft.Low * 16, ModContent.NPCType<Elevator>());
			if (index < Main.maxNPCs)
				((Elevator)Main.npc[index].ModNPC).Install(shaft);
		}
	}
}
