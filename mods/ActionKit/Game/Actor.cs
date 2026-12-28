using System;
using System.Collections.Generic;
using System.IO;
using ActionKit.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ActionKit.Game;

/// <summary>For a <see cref="ModNPC"/> that does moves. Everything else about it stays its own business.</summary>
public interface IActor
{
	/// <summary>The parts of the fight. They hold no state, so keep them in a static field. Null when the monster asks for its moves by itself.</summary>
	IReadOnlyList<Stage<NPC>> Stages => null;

	/// <summary>Where to aim. Null when there is nobody: then nothing new begins.</summary>
	Vector2? Aim(NPC npc) => npc.HasValidTarget && npc.HasPlayerTarget ? Main.player[npc.target].Center : null;
}

/// <summary>
/// Lets the monsters with <see cref="IActor"/> do their moves. The server chooses, and tells only which one began and when; everybody works out the rest.
/// Other monsters, such as those of the game, do not have one, so they cost nothing.
/// </summary>
public sealed class Actor : GlobalNPC
{
	private Performer<NPC> performer;
	private Fighter<NPC> fighter;

	public override bool InstancePerEntity => true;

	public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => lateInstantiation && npc.ModNPC is IActor;

	/// <summary>Null for a monster without <see cref="IActor"/>.</summary>
	public static Performer<NPC> Of(NPC npc) => npc.TryGetGlobalNPC(out Actor actor) ? actor.Prepare(npc) : null;

	/// <summary>The present stage of its fight, from 0.</summary>
	public static int StageOf(NPC npc) => npc.TryGetGlobalNPC(out Actor actor) ? actor.stage : 0;

	private int stage;

	private Performer<NPC> Prepare(NPC npc)
	{
		if (performer != null)
			return performer;
		performer = new Performer<NPC>(npc);
		if (Main.netMode == NetmodeID.MultiplayerClient)
			return performer;
		performer.Began += _ => npc.netUpdate = true;
		performer.Ended += (_, isDone) => npc.netUpdate |= !isDone;
		if (((IActor)npc.ModNPC).Stages is { Count: > 0 } stages)
		{
			fighter = new Fighter<NPC>(performer, stages, Main.rand.NextFloat);
			fighter.StageBegan += number =>
			{
				stage = number;
				npc.netUpdate = true;
			};
		}
		return performer;
	}

	public override void AI(NPC npc)
	{
		Performer<NPC> mine = Prepare(npc);
		fighter?.Update(((IActor)npc.ModNPC).Aim(npc));
		mine.Update();
	}

	public override void OnKill(NPC npc) => performer?.Stop();

	public override void HitEffect(NPC npc, NPC.HitInfo hit) // The other computers are not told of a kill, only of the last hit.
	{
		if (npc.life <= 0)
			performer?.Stop();
	}

	public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
	{
		Run<NPC> run = Prepare(npc).Current;
		writer.Write((byte)stage);
		bits.WriteBit(run != null);
		if (run == null)
			return;
		writer.Write((byte)performer.Number);
		writer.Write7BitEncodedInt(Moves<NPC>.NumberOf(run.Move));
		writer.Write7BitEncodedInt(run.Age);
		writer.Write(run.Seed);
		writer.WriteVector2(run.Aim);
	}

	public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
	{
		const int nearlyOver = 15; // Updates. It ends by itself then, a little later than on the server.
		Performer<NPC> mine = Prepare(npc);
		stage = reader.ReadByte();
		if (!bits.ReadBit())
		{
			if (mine.Current is Run<NPC> old && old.Timing.Length - old.Age > nearlyOver)
				mine.Stop();
			return;
		}
		int number = reader.ReadByte(), type = reader.Read7BitEncodedInt(), age = reader.Read7BitEncodedInt(), seed = reader.ReadInt32();
		Vector2 aim = reader.ReadVector2();
		if (mine.Number == number && mine.Current != null || Moves<NPC>.Get(type) is not Move<NPC> move)
			return;
		if (mine.Number != number || age < move.TimingFor(npc).Length - nearlyOver)
			mine.Start(move, aim, seed, age, number);
	}
}
