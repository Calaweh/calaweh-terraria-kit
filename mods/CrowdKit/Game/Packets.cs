using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrowdKit.Core;
using PathKit.Core;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CrowdKit.Game;

/// <summary>Bands and deaths go to everybody; places only a few at a time, of those who are on the screen of a player.</summary>
internal static class Packets
{
	private enum Kinds : byte { Band, Places, Gone, Clear, Strikes }

	private const int MostInOne = 4000;
	private const float Wide = 75 * 16, High = 45 * 16; // Pixels around a player: a bit more than the screen.
	private const float MostReach = 200 * 16; // Pixels. Nobody hits further away.

	private static readonly List<int> found = new();
	private static readonly List<(int Walker, bool IsDead)> gone = new();
	private static readonly List<(int Walker, int Damage, float Push)> strikes = new();
	private static readonly int[] turns = new int[Main.maxPlayers + 1];

	/// <summary>All that was sent, for measuring.</summary>
	public static long Bytes { get; private set; }

	private static ModPacket Start(Kinds kind)
	{
		ModPacket packet = ModContent.GetInstance<CrowdKit>().GetPacket(1024);
		packet.Write((byte)kind);
		return packet;
	}

	private static void Send(ModPacket packet, int to = -1)
	{
		Bytes += packet.BaseStream.Length * (to >= 0 ? 1 : Main.player.Count(player => player.active));
		packet.Send(to);
	}

	public static void SendBand(Band band, int to = -1)
	{
		if (Main.netMode != NetmodeID.Server)
			return;
		ModPacket packet = Start(Kinds.Band);
		packet.Write((byte)band.Id);
		packet.Write(band.Kind);
		packet.Write((short)band.Goal.X);
		packet.Write((short)band.Goal.Y);
		Send(packet, to);
	}

	public static void SendPlaces(List<int> walkers, int to = -1)
	{
		if (Main.netMode != NetmodeID.Server || walkers.Count == 0)
			return;
		Herd herd = Crowds.Herd;
		for (int start = 0; start < walkers.Count; start += MostInOne)
		{
			ModPacket packet = Start(Kinds.Places);
			int count = Math.Min(MostInOne, walkers.Count - start);
			packet.Write((ushort)count);
			foreach (int walker in walkers.GetRange(start, count))
			{
				Band band = herd.BandOf(walker);
				(ushort x, ushort y) = Corrections.Write(herd.X[walker], herd.Y[walker]);
				packet.Write((ushort)walker);
				packet.Write((byte)band.Id);
				packet.Write(x);
				packet.Write(y);
				packet.Write((byte)Math.Clamp(herd.Life[walker] * 255L / Kind.Of(band.Kind).Life, 1, 255));
			}
			Send(packet, to);
		}
	}

	public static void SendClear() => Send(Start(Kinds.Clear));

	public static void SendAll(int to)
	{
		if (Crowds.Herd is not Herd herd || herd.Alive == 0)
			return;
		foreach (Band band in herd.Bands.Where(band => band.Alive > 0))
			SendBand(band, to);
		SendPlaces(Enumerable.Range(0, herd.End).Where(herd.IsAlive).ToList(), to);
	}

	/// <param name="isDead">False when it only becomes a real one.</param>
	public static void Gone(int walker, bool isDead)
	{
		if (Main.netMode == NetmodeID.Server)
			gone.Add((walker, isDead));
	}

	public static void Strike(int walker, int damage, float push) => strikes.Add((walker, damage, push));

	/// <summary>Once per update.</summary>
	public static void Update(Herd herd)
	{
		if (Main.netMode == NetmodeID.MultiplayerClient && strikes.Count > 0)
		{
			ModPacket packet = Start(Kinds.Strikes);
			packet.Write((ushort)strikes.Count);
			foreach ((int walker, int damage, float push) in strikes)
			{
				packet.Write((ushort)walker);
				packet.Write7BitEncodedInt(damage);
				packet.Write((sbyte)Math.Clamp(push * 10, -100, 100));
			}
			packet.Send();
			strikes.Clear();
		}
		if (Main.netMode != NetmodeID.Server)
			return;
		if (gone.Count > 0)
		{
			ModPacket packet = Start(Kinds.Gone);
			packet.Write((ushort)gone.Count);
			foreach ((int walker, bool isDead) in gone)
				packet.Write((ushort)(walker << 1 | (isDead ? 1 : 0)));
			Send(packet);
			gone.Clear();
		}
		if (herd.Now % Corrections.Every != 0)
			return;
		foreach (Player player in Main.ActivePlayers)
		{
			herd.Find(player.Center.X - Wide, player.Center.Y - High, player.Center.X + Wide, player.Center.Y + High, found);
			if (found.Count == 0)
				continue;
			found.Sort(); // So that everybody has a turn.
			int start = found.BinarySearch(turns[player.whoAmI] + 1);
			start = (start < 0 ? ~start : start) % found.Count;
			var some = Enumerable.Range(0, Math.Min(Corrections.AtOnce, found.Count)).Select(i => found[(start + i) % found.Count]).ToList();
			turns[player.whoAmI] = some[^1];
			SendPlaces(some, player.whoAmI);
		}
	}

	public static void Receive(BinaryReader reader, int from)
	{
		var kind = (Kinds)reader.ReadByte();
		bool isServer = Main.netMode == NetmodeID.Server;
		if (isServer != (kind == Kinds.Strikes))
			return;
		Herd herd = Crowds.GetHerd();
		switch (kind)
		{
			case Kinds.Band:
				(int id, int type, var goal) = (reader.ReadByte(), reader.ReadInt32(), new Spot(reader.ReadInt16(), reader.ReadInt16()));
				if (herd.BandById(id) is Band known && known.Kind == type && known.Alive > 0)
					known.GoTo(goal);
				else if (Kind.Of(type) is Kind what)
					herd.AddBand(type, what.Body, what.Speed, goal, id);
				break;
			case Kinds.Places:
				for (int i = reader.ReadUInt16(); i > 0; i--)
				{
					(int walker, int bandId) = (reader.ReadUInt16(), reader.ReadByte());
					(float x, float y) = Corrections.Read((reader.ReadUInt16(), reader.ReadUInt16()));
					int life = reader.ReadByte();
					if (herd.BandById(bandId) is Band band)
						herd.Correct(walker, band, x, y, Math.Max(1, life * Kind.Of(band.Kind).Life / 255));
				}
				break;
			case Kinds.Gone:
				for (int i = reader.ReadUInt16(); i > 0; i--)
				{
					int number = reader.ReadUInt16(), walker = number >> 1;
					if (!herd.IsAlive(walker))
						continue;
					if ((number & 1) != 0)
						Drawing.Die(herd.BandOf(walker).Kind, new(herd.X[walker], herd.Y[walker]));
					herd.Remove(walker);
				}
				break;
			case Kinds.Clear:
				herd.Clear();
				break;
			case Kinds.Strikes:
				Player player = Main.player[from];
				for (int i = reader.ReadUInt16(); i > 0; i--)
				{
					(int walker, int damage, float push) = (reader.ReadUInt16(), reader.Read7BitEncodedInt(), reader.ReadSByte() / 10f);
					if (damage > 0 && herd.IsAlive(walker) && Math.Abs(herd.X[walker] - player.Center.X) < MostReach && Math.Abs(herd.Y[walker] - player.Center.Y) < MostReach)
						Crowds.Strike(walker, damage, push, player);
				}
				break;
		}
	}
}

/// <summary>Somebody who comes later sees the same crowd.</summary>
internal sealed class Newcomer : ModPlayer
{
	public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
	{
		if (newPlayer && Main.netMode == NetmodeID.Server && toWho >= 0 && Player.whoAmI == toWho)
			Packets.SendAll(toWho);
	}
}
