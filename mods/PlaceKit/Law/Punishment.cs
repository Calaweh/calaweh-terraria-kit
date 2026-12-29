using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Hearts;
using PlaceKit.Life;
using PlaceKit.Orders;
using PlaceKit.People;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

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

	/// <summary>How many ordinary guards go with them: more, the worse the player has behaved. At least half of the guards stay at home.</summary>
	public virtual int Guards(Place place, Player player)
		=> Math.Clamp(1 + (PlaceKitConfig.Rules.PunishAt - place.Get<Favour>().Of(player)) / 8, 0, 4);

	/// <summary>Where the others stand while one carries it out.</summary>
	public virtual Formation Formation => ModContent.GetInstance<Surround>();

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
/// How a group gets to a player. On foot and by the heart of a village are built in; a mod can add others.
/// Where each of them stands then is a <see cref="Law.Formation"/>.
/// </summary>
public abstract class Approach : PlaceContent
{
	/// <summary>0 for not possible now. The highest one is taken.</summary>
	public abstract float Weight(Place place, Player player, int count);

	/// <summary>They need not be near: they have no bodies on the way, and <see cref="OnBegin"/> puts them where they arrive.</summary>
	public virtual bool Summons => false;

	/// <summary>In updates, from the beginning until they move or do anything.</summary>
	public virtual int Waits => 0;

	/// <summary>They have just been sent.</summary>
	public virtual void OnBegin(Place place, Player player, IReadOnlyList<Persona> group) { }

	/// <summary>Every update for each of them, until the leader is near enough. Brings them closer.</summary>
	public abstract void Lead(Duty duty, Worker worker, Player player);

	/// <summary>The usual <see cref="Lead"/>: on foot, each to their place in the <see cref="Law.Formation"/> of the punishment.</summary>
	protected static void Walk(Duty duty, Worker worker, Player player)
		=> worker.GoTo((duty.Punishment?.Formation ?? ModContent.GetInstance<Surround>()).Stand(duty, worker, player), duty.Index == 0 ? 14 : 40);
}

/// <summary>Walks to the player.</summary>
public class OnFoot : Approach
{
	internal const int Far = 40; // Tiles.

	public override float Weight(Place place, Player player, int count) => place.DistanceTo(player.Center) <= Far ? 1 : 0;

	public override void Lead(Duty duty, Worker worker, Player player) => Walk(duty, worker, player);
}

/// <summary>Where each one of a group stands around a player.</summary>
public abstract class Formation : PlaceContent
{
	/// <summary>The ground on which the one with this <see cref="Duty.Index"/> stands.</summary>
	public abstract Point Stand(Duty duty, Worker worker, Player player);
}

/// <summary>The leader goes straight to the player. The others stand on both sides of them, the first one behind their back.</summary>
public class Surround : Formation
{
	private const int Apart = 3; // Tiles.

	public override Point Stand(Duty duty, Worker worker, Player player)
	{
		Point feet = player.Bottom.ToTileCoordinates();
		if (duty.Index == 0)
			return Resident.GroundAt(new Point(feet.X, feet.Y - 1)) ?? feet;
		var people = duty.Place.Get<Population>();
		Duty leader = duty.Place.Get<Board>().All.OfType<Duty>().FirstOrDefault(one => one.Index == 0 && one.Player == duty.Player);
		NPC first = leader != null && people.ById(leader.For) is Persona who ? people.BodyOf(who) : null;
		int side = first != null && first.Center.X < player.Center.X ? -1 : 1; // Where the leader comes from.
		int away = (duty.Index % 2 == 1 ? -side : side) * Apart * ((duty.Index + 1) / 2);
		return Resident.GroundAt(new Point(feet.X + away, feet.Y - 1)) ?? feet;
	}
}

/// <summary>
/// The heart of a village brings them to a player who is too far to be walked to. They stand a moment before they do anything.
/// Not without a heart, and not during a boss fight.
/// </summary>
public class HeartCall : Approach
{
	/// <summary>In tiles from the place.</summary>
	public const int Range = 600;

	public override int Waits => 180;

	private const int Nearest = 10, Farthest = 18; // Tiles beside the player.

	public override bool Summons => true;

	public override float Weight(Place place, Player player, int count)
		=> place.Get<Heart>().IsStanding && place.DistanceTo(player.Center) is > OnFoot.Far and <= Range && !Main.CurrentFrameFlags.AnyActiveBossNPC ? 2 : 0;

	public override void OnBegin(Place place, Player player, IReadOnlyList<Persona> group)
	{
		var people = place.Get<Population>();
		Point feet = player.Bottom.ToTileCoordinates();
		for (int i = 0; i < group.Count; i++)
		{
			Point spot = SpotBeside(feet, i % 2 == 0 ? 1 : -1, i / 2);
			if (people.BodyOf(group[i]) is NPC body)
				((Resident)body.ModNPC).MoveTo(spot);
			else
				Resident.Appear(place, group[i], spot);
			if (people.BodyOf(group[i]) is NPC there)
				there.netUpdate = true;
		}
		Packets.Tell(player, "Mods.PlaceKit.Law.Called", place.Name);
	}

	/// <summary>Ground with room to stand, some tiles away, or where the player stands when there is none.</summary>
	private static Point SpotBeside(Point feet, int side, int further)
	{
		foreach (int way in new[] { side, -side })
		{
			for (int away = Nearest + 2 * further; away <= Farthest + 2 * further; away++)
			{
				if (Resident.GroundAt(new Point(feet.X + way * away, feet.Y - 1)) is Point ground && Worker.CanStand(ground.X, ground.Y))
					return ground;
			}
		}
		return feet;
	}

	public override void Lead(Duty duty, Worker worker, Player player)
	{
		if (duty.Walked <= Waits)
			worker.Body.GoTo(null);
		else
			Walk(duty, worker, player);
	}
}
