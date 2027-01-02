using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Layouts;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;
using PlaceKit.Realms;
using PlaceKit.Sides;
using PlaceKit.Orders;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace PlaceKit;

/// <summary>Only changes are sent. Nothing is sent while nothing happens.</summary>
internal static class Packets
{
	private enum Kind : byte { Place, Removed, State, Data, Declare, Apologize, Pay, Built, Ask, Said, Planted, UseFlag, TakeBack, GiveBack, Near, Far, Realms, Rob, Robbed, Moved }

	// From the server.

	/// <summary>What everybody knows of a place. The rest comes when they are near.</summary>
	public static void SendPlace(Place place, int to = -1)
	{
		if (Start(Kind.Place, place, NetmodeID.Server) is not ModPacket packet)
			return;
		place.WriteFar(packet);
		packet.Send(to);
	}

	public static void SendNear(Place place, int to)
	{
		if (Start(Kind.Near, place, NetmodeID.Server) is not ModPacket packet)
			return;
		TagIO.Write(place.SaveNear(), packet);
		packet.Send(to);
	}

	/// <summary>One of the things that everybody knows has changed.</summary>
	public static void SendFar(Place place, PlaceData data)
	{
		if (WorldGen.gen || Start(Kind.Far, place, NetmodeID.Server) is not ModPacket packet)
			return;
		var tag = new TagCompound();
		data.SendFar(tag);
		packet.Write7BitEncodedInt(data.Number);
		TagIO.Write(tag, packet);
		packet.Send();
	}

	public static void SendRealms()
	{
		if (Start(Kind.Realms, null, NetmodeID.Server) is not ModPacket packet)
			return;
		RealmAtlas.Write(packet);
		packet.Send();
	}

	public static void SendRemoved(Place place) => Start(Kind.Removed, place, NetmodeID.Server)?.Send();

	/// <summary>Only to those who know the people. Others hear it when they come near.</summary>
	public static void SendMoved(Place band)
	{
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			if (Main.netMode != NetmodeID.Server || !Atlas.Knows(i, band) || Start(Kind.Moved, band, NetmodeID.Server) is not ModPacket packet)
				continue;
			packet.Write7BitEncodedInt(band.Area.X);
			packet.Write7BitEncodedInt(band.Area.Y);
			packet.Send(i);
		}
	}

	public static void SendState(Place place)
	{
		if (Start(Kind.State, place, NetmodeID.Server) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(place.State.Type);
		packet.Send();
	}

	public static void SendData(Place place, PlaceData data)
	{
		if (Main.netMode != NetmodeID.Server)
			return;
		byte[] content = null;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			if (!Atlas.Knows(i, place) || Start(Kind.Data, place, NetmodeID.Server) is not ModPacket packet)
				continue;
			if (content == null)
			{
				using var memory = new MemoryStream();
				TagIO.Write(data.Write(toPlayers: true), new BinaryWriter(memory));
				content = memory.ToArray();
			}
			packet.Write7BitEncodedInt(data.Number);
			packet.Write(content);
			packet.Send(i);
		}
	}

	public static void SendPay(Place place, Player player) => Start(Kind.Pay, place, NetmodeID.Server)?.Send(player.whoAmI);

	/// <summary>The answer to a question. Money that goes back comes with it.</summary>
	private static void SendSaid(Place place, NetworkText text, int back, int to)
	{
		if (Start(Kind.Said, place, NetmodeID.Server) is not ModPacket packet)
			return;
		text.Serialize(packet);
		packet.Write7BitEncodedInt(back);
		packet.Send(to);
	}

	/// <summary>A line in the chat for everybody near.</summary>
	/// <param name="more">Texts or keys of the language files. The name of the place is {0}.</param>
	public static void Tell(Place place, string key, params string[] more)
	{
		if (WorldGen.gen)
			return;
		foreach (Player player in Main.ActivePlayers)
		{
			if (place.DistanceTo(player.Center) < Events.Happening.Near)
				Tell(player, key, more.Prepend(place.Name).ToArray());
		}
	}

	public static void Tell(Player player, string key, params string[] values)
	{
		if (Main.netMode == NetmodeID.SinglePlayer && Main.dedServ)
			return; // Only in tests.
		NetworkText text = NetworkText.FromKey(key, values.Select(value => (object)(Language.Exists(value) ? NetworkText.FromKey(value) : NetworkText.FromLiteral(value))).ToArray());
		if (Main.netMode == NetmodeID.Server)
			Terraria.Chat.ChatHelper.SendChatMessageToClient(text, Color.LightGoldenrodYellow, player.whoAmI);
		else
			Main.NewText(text.ToString(), Color.LightGoldenrodYellow);
	}

	// From a player.

	/// <summary>A player has put a tile there.</summary>
	public static void SendBuilt(int x, int y)
	{
		if (Atlas.Nearest(new Vector2(x, y) * 16, distance: 20) is not Place place || Start(Kind.Built, place, NetmodeID.MultiplayerClient) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(x);
		packet.Write7BitEncodedInt(y);
		packet.Send();
	}

	public static void SendAsk(Talk talk, Topic topic, int price)
	{
		if (Start(Kind.Ask, talk.Place, NetmodeID.MultiplayerClient) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(talk.Persona.Id);
		packet.Write7BitEncodedInt(topic.Type);
		packet.Write7BitEncodedInt(price);
		packet.Send();
	}

	private static void Serve(Place place, Player player, int persona, int number, int price)
	{
		if (PlaceContent.Get<Topic>(number) is not ServerTopic topic || place.Get<Population>().ById(persona) is not Persona who || place.Get<Population>().BodyOf(who)?.ModNPC is not Resident body)
			return;
		// Whoever stands at a point to speak through is as good as near.
		NPC voice = player.TalkNPC is { ModNPC: Voices.Voice } other && Conversation.SpeakerOf(other) == body ? other : null;
		if (player.dead || player.Distance((voice ?? body.NPC).Center) > 600 || price < 0)
			return;
		var talk = new Talk(player, body, 1) { Through = voice?.Bottom.ToTileCoordinates() };
		if (!topic.Fits(talk) || price < topic.PriceFor(talk) * 9 / 10) // The other computer may know the prices a moment later.
		{
			SendSaid(place, NetworkText.FromKey("Mods.PlaceKit.Hired.Busy"), price, player.whoAmI);
			return;
		}
		NetworkText said = topic.Serve(talk, price, out bool works);
		SendSaid(place, said, works ? 0 : price, player.whoAmI);
	}

	/// <summary>A player has put a flag there, perhaps where no place is yet.</summary>
	public static void SendPlanted(int x, int y)
	{
		if (Start(Kind.Planted, null, NetmodeID.MultiplayerClient) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(x);
		packet.Write7BitEncodedInt(y);
		packet.Send();
	}

	public static void SendUseFlag(Place place) => Start(Kind.UseFlag, place, NetmodeID.MultiplayerClient)?.Send();

	/// <summary>Asks a player for what they picked up. Their computer answers with what they still have.</summary>
	public static void SendTakeBack(Place place, Player player, IReadOnlyDictionary<int, int> items) => SendItems(Kind.TakeBack, place, NetmodeID.Server, items, player.whoAmI);

	private static void SendItems(Kind kind, Place place, int from, IReadOnlyDictionary<int, int> items, int to = -1)
	{
		if (Start(kind, place, from) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(items.Count);
		foreach ((int item, int count) in items)
		{
			packet.Write7BitEncodedInt(item);
			packet.Write7BitEncodedInt(count);
		}
		packet.Send(to);
	}

	private static Dictionary<int, int> ReadItems(BinaryReader reader)
	{
		const int most = 1000;
		var items = new Dictionary<int, int>();
		int count = reader.Read7BitEncodedInt();
		for (int i = 0; i < count && i < most; i++)
			items[reader.Read7BitEncodedInt()] = reader.Read7BitEncodedInt();
		return items;
	}

	/// <summary>Somebody takes money from a player. Their computer answers with what was there.</summary>
	public static void SendRob(Place place, Player player, int copper)
	{
		if (Start(Kind.Rob, place, NetmodeID.Server) is not ModPacket packet)
			return;
		packet.Write7BitEncodedInt(copper);
		packet.Send(player.whoAmI);
	}

	private static bool IsAtFlag(Place place, Player player) => place.SpotsOf(Layout.Spot).Any(flag => player.Distance(flag.World) < 500);

	public static void SendDeclare(Place place) => Start(Kind.Declare, place, NetmodeID.MultiplayerClient)?.Send();
	public static void SendApologize(Place place) => Start(Kind.Apologize, place, NetmodeID.MultiplayerClient)?.Send();

	/// <returns>Null when there is nobody to tell.</returns>
	private static ModPacket Start(Kind kind, Place place, int from)
	{
		if (Main.netMode != from)
			return null;
		ModPacket packet = ModContent.GetInstance<PlaceKit>().GetPacket();
		packet.Write((byte)kind);
		packet.Write7BitEncodedInt(place?.Id ?? 0);
		return packet;
	}

	public static void Receive(BinaryReader reader, int whoAmI)
	{
		var kind = (Kind)reader.ReadByte();
		int id = reader.Read7BitEncodedInt();
		Place place = Atlas.ById(id);
		bool isServer = Main.netMode == NetmodeID.Server;
		if (isServer != (kind is Kind.Declare or Kind.Apologize or Kind.Built or Kind.Ask or Kind.Planted or Kind.UseFlag or Kind.GiveBack or Kind.Robbed))
			return; // Players cannot send what only the server decides.
		switch (kind)
		{
			case Kind.Place:
				place = Place.ReadFar(reader);
				place.Id = id;
				Atlas.Insert(place);
				break;
			case Kind.Near:
				TagCompound rest = TagIO.Read(reader);
				place?.LoadNear(rest);
				break;
			case Kind.Removed when place != null:
				Atlas.TakeOut(place);
				break;
			case Kind.State:
				if (PlaceContent.Get<PlaceState>(reader.Read7BitEncodedInt()) is PlaceState state && place != null)
					Atlas.Change(place, state);
				break;
			case Kind.Moved:
				var corner = new Point(reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
				place?.MoveTo(corner);
				break;
			case Kind.Data:
				PlaceData data = PlaceContent.Get<PlaceData>(reader.Read7BitEncodedInt());
				TagCompound tag = TagIO.Read(reader);
				if (data != null)
					place?.Get(data).Read(tag);
				break;
			case Kind.Far:
				PlaceData far = PlaceContent.Get<PlaceData>(reader.Read7BitEncodedInt());
				TagCompound known = TagIO.Read(reader);
				if (far != null)
					place?.Get(far).LoadFar(known);
				break;
			case Kind.Realms:
				RealmAtlas.Read(reader);
				break;
			case Kind.Declare when place != null:
				War.Declare(place, Main.player[whoAmI]);
				break;
			case Kind.Apologize when place != null:
				War.AcceptApology(place, Main.player[whoAmI]);
				break;
			case Kind.Built when place != null:
				(int x, int y) = (reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
				if (WorldGen.InWorld(x, y, 10) && Main.player[whoAmI].Distance(new Vector2(x, y) * 16) < 2000)
					Ground.Note(x, y);
				break;
			case Kind.Ask when place != null:
				Serve(place, Main.player[whoAmI], reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
				break;
			case Kind.Planted:
				(int left, int top) = (reader.Read7BitEncodedInt(), reader.Read7BitEncodedInt());
				if (WorldGen.InWorld(left, top, 10) && Main.player[whoAmI].Distance(new Vector2(left, top) * 16) < 2000)
					FlagCare.Plant(left, top, Main.player[whoAmI].name);
				break;
			case Kind.UseFlag when place != null:
				if (IsAtFlag(place, Main.player[whoAmI]))
					place.Get<Layout>().Use(Main.player[whoAmI]);
				break;
			case Kind.TakeBack:
				Dictionary<int, int> wanted = ReadItems(reader);
				if (place != null)
					SendItems(Kind.GiveBack, place, NetmodeID.MultiplayerClient, Loot.TakeFrom(Main.LocalPlayer, wanted));
				break;
			case Kind.GiveBack:
				Dictionary<int, int> given = ReadItems(reader);
				place?.Get<Layout>().Receive(Main.player[whoAmI], given);
				break;
			case Kind.Rob:
				int taken = Coins.Take(Main.LocalPlayer.inventory, Main.InventoryAmmoSlotsStart, reader.Read7BitEncodedInt());
				if (place != null && Start(Kind.Robbed, place, NetmodeID.MultiplayerClient) is ModPacket answer)
				{
					answer.Write7BitEncodedInt(taken);
					answer.Send();
				}
				break;
			case Kind.Robbed:
				int money = reader.Read7BitEncodedInt();
				Law.Takings.Answer(Main.player[whoAmI], money);
				break;
			case Kind.Said:
				NetworkText said = NetworkText.Deserialize(reader);
				ServerTopic.PayBack(reader.Read7BitEncodedInt());
				if (Main.LocalPlayer.talkNPC >= 0)
					Main.npcChatText = said.ToString();
				break;
			case Kind.Pay:
				Main.LocalPlayer.BuyItem(War.Price);
				break;
		}
	}
}
