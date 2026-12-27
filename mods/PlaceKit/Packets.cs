using System.IO;
using PlaceKit.Places;
using PlaceKit.Sides;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit;

/// <summary>Only changes are sent. Nothing is sent while nothing happens.</summary>
internal static class Packets
{
	private enum Kind : byte { Place, Removed, State, Data, Declare, Apologize, Pay }

	// From the server.

	public static void SendPlace(Place place, int to = -1)
	{
		if (Start(Kind.Place, place, NetmodeID.Server) is not ModPacket packet)
			return;
		TagIO.Write(place.Save(), packet);
		packet.Send(to);
	}

	public static void SendRemoved(Place place) => Start(Kind.Removed, place, NetmodeID.Server)?.Send();

	public static void SendState(Place place)
	{
		if (Start(Kind.State, place, NetmodeID.Server) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(place.State.Type);
		packet.Send();
	}

	public static void SendData(Place place, PlaceData data)
	{
		if (Start(Kind.Data, place, NetmodeID.Server) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(data.Number);
		var tag = new TagCompound();
		data.Save(tag);
		TagIO.Write(tag, packet);
		packet.Send();
	}

	public static void SendPay(Place place, Player player) => Start(Kind.Pay, place, NetmodeID.Server)?.Send(player.whoAmI);

	// From a player.

	public static void SendDeclare(Place place) => Start(Kind.Declare, place, NetmodeID.MultiplayerClient)?.Send();
	public static void SendApologize(Place place) => Start(Kind.Apologize, place, NetmodeID.MultiplayerClient)?.Send();

	/// <returns>Null when there is nobody to tell.</returns>
	private static ModPacket Start(Kind kind, Place place, int from)
	{
		if (Main.netMode != from)
			return null;
		ModPacket packet = ModContent.GetInstance<PlaceKit>().GetPacket();
		packet.Write((byte)kind);
		packet.Write7BitEncodedInt(place.Id);
		return packet;
	}

	public static void Receive(BinaryReader reader, int whoAmI)
	{
		var kind = (Kind)reader.ReadByte();
		int id = reader.Read7BitEncodedInt();
		Place place = Atlas.ById(id);
		bool isServer = Main.netMode == NetmodeID.Server;
		if (isServer != (kind is Kind.Declare or Kind.Apologize))
			return; // Players cannot send what only the server decides.
		switch (kind)
		{
			case Kind.Place:
				place = Place.Load(TagIO.Read(reader));
				place.Id = id;
				Atlas.Insert(place);
				break;
			case Kind.Removed when place != null:
				Atlas.TakeOut(place);
				break;
			case Kind.State:
				if (PlaceContent.Get<PlaceState>(reader.Read7BitEncodedInt()) is PlaceState state && place != null)
					Atlas.Change(place, state);
				break;
			case Kind.Data:
				PlaceData data = PlaceContent.Get<PlaceData>(reader.Read7BitEncodedInt());
				TagCompound tag = TagIO.Read(reader);
				if (data != null)
					place?.Get(data).Load(tag);
				break;
			case Kind.Declare when place != null:
				War.Declare(place, Main.player[whoAmI]);
				break;
			case Kind.Apologize when place != null:
				War.AcceptApology(place, Main.player[whoAmI]);
				break;
			case Kind.Pay:
				Main.LocalPlayer.BuyItem(War.Price);
				break;
		}
	}
}
