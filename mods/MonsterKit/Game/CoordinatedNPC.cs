using System.IO;
using MonsterKit.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace MonsterKit.Game;

/// <summary>Holds the current order of one monster and sends it to the clients. Vanilla monsters never get one.</summary>
public class CoordinatedNPC : GlobalNPC
{
	/// <summary>Decided by the server only.</summary>
	public Order Order { get; private set; }

	/// <summary>Who this monster belongs to. Used by the server only, except for <see cref="Ready"/>.</summary>
	internal readonly Member Member = new();

	private MonsterTraits own, current;
	private Strategy currentStrategy, sent;

	/// <summary>The logic that the monster uses now.</summary>
	public Strategy Strategy => Member.Strategy;

	/// <summary>What the monster is made of now. Its own <see cref="ICoordinatedMonster.Traits"/> say what it is by itself.</summary>
	public MonsterTraits TraitsNow(NPC npc)
	{
		MonsterTraits traits = ((ICoordinatedMonster)npc.ModNPC).Traits;
		if (!ReferenceEquals(traits, own) || currentStrategy != Member.Strategy) // Only a change creates something new.
		{
			own = traits;
			currentStrategy = Member.Strategy;
			current = traits.With(currentStrategy);
		}
		return current;
	}

	/// <summary>In place for a joint attack.</summary>
	internal bool Ready
	{
		get => Member.Ready;
		set => Member.Ready = value;
	}

	/// <summary>Updates since the current order began.</summary>
	internal int OrderAge { get; private set; } = -1;

	public override bool InstancePerEntity => true;

	public override bool AppliesToEntity(NPC npc, bool lateInstantiation) => lateInstantiation && npc.ModNPC is ICoordinatedMonster;

	public override void SetDefaults(NPC npc)
	{
		// This is what a new monster has when its author chose nothing. Vanilla would then slow it down and pick targets too.
		if (npc.aiStyle == NPCAIStyleID.FaceClosestPlayer)
			npc.aiStyle = -1;
	}

	internal void Give(NPC npc, Order order)
	{
		if (order == Order && Strategy == sent)
			return;

		sent = Strategy;
		Change(order);
		npc.netUpdate = true;
	}

	private void Change(Order order)
	{
		if (order == Order)
			return;
		if (order.Role != Role.Windup && order.Role != Role.Strike)
			Ready = false;
		Order = order;
		OrderAge = -1; // PreAI makes it 0 in the first update.
	}

	public override bool PreAI(NPC npc)
	{
		OrderAge++;
		return true;
	}

	public override void PostAI(NPC npc)
	{
		if (TraitsNow(npc).Attack is not IAttack attack || Main.player[Order.Target] is not { active: true, dead: false } player)
			return;
		if (Order.Role == Role.Windup)
			attack.Windup(npc, player, OrderAge);
		else if (Order.Role == Role.Strike)
			attack.Strike(npc, player, OrderAge);
	}

	public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter writer)
	{
		// One byte each is enough: monsters go up to 200 and players up to 255.
		writer.Write((byte)Strategy);
		writer.Write((byte)Order.Role);
		writer.Write((byte)Order.Target);
		writer.Write((byte)Order.Place);
	}

	public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader reader)
	{
		Member.Strategy = (Strategy)reader.ReadByte();
		Change(new Order((Role)reader.ReadByte(), reader.ReadByte(), reader.ReadByte()));
	}
}
