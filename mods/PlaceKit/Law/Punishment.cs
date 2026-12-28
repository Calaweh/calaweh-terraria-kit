using System.Collections.Generic;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.Localization;

namespace PlaceKit.Law;

/// <summary>
/// What an official does to a player who has misbehaved, such as taking a fine. A <see cref="Job"/> lists what its people may do, and the heaviest one is chosen.
/// Only where the world is calculated.
/// </summary>
public abstract class Punishment : PlaceContent
{
	public LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>0 for not now. The highest one is taken.</summary>
	public virtual float Weight(Place place, Player player, Persona official) => 1;

	/// <summary>How many officials go, when there are so many.</summary>
	public virtual int People => 1;

	/// <summary>In pixels: from here it can be done.</summary>
	public virtual float Reach => 56;

	/// <summary>Points of <see cref="Life.Favour"/> that the player gets back when it is done.</summary>
	public virtual int Settles => 20;

	/// <summary>Every update while the leader is near enough. Impossible: it did not work, and nothing is settled.</summary>
	public abstract Progress Work(Duty duty, Worker worker, Player player);

	/// <summary>A line in the chat of the player.</summary>
	/// <param name="values">Texts, or keys of the language files.</param>
	protected static void Tell(Player player, string key, params string[] values) => Packets.Tell(player, key, values);

	/// <summary>Gives the player a buff. In multiplayer their own computer has to do it.</summary>
	/// <param name="time">In updates.</param>
	protected static void Hinder(Player player, int buff, int time)
	{
		if (Main.netMode == NetmodeID.Server)
			NetMessage.SendData(MessageID.AddPlayerBuff, player.whoAmI, -1, null, player.whoAmI, buff, time);
		else
			player.AddBuff(buff, time);
	}

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>
/// How a group of officials gets to a player, and where each of them stands. On foot is built in; a mod can add others,
/// for example one that lets the heart of a village bring them, or one that keeps a formation.
/// </summary>
public abstract class Approach : PlaceContent
{
	/// <summary>0 for not possible now. The highest one is taken.</summary>
	public abstract float Weight(Place place, Player player, int count);

	/// <summary>They have just been sent.</summary>
	public virtual void OnBegin(Place place, Player player, IReadOnlyList<Persona> group) { }

	/// <summary>Every update for each of them, until the leader is near enough. Brings them closer.</summary>
	public abstract void Lead(Duty duty, Worker worker, Player player);
}

/// <summary>Walks to the player. The others stay beside the leader, on both sides.</summary>
public class OnFoot : Approach
{
	private const int Far = 40, Apart = 3; // Tiles.

	public override float Weight(Place place, Player player, int count) => place.DistanceTo(player.Center) <= Far ? 1 : 0;

	public override void Lead(Duty duty, Worker worker, Player player)
	{
		int side = duty.Index % 2 == 0 ? 1 : -1, away = (duty.Index + 1) / 2 * Apart * side;
		Microsoft.Xna.Framework.Point feet = player.Bottom.ToTileCoordinates(), there = new(feet.X + away, feet.Y - 1);
		worker.GoTo(Resident.GroundAt(there) ?? feet, duty.Index == 0 ? 14 : 40);
	}
}
