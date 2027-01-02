using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace BiomeKit.Biomes;

/// <summary>Looks where the player of this computer is, once in an update, and tells the others when it has changed.</summary>
public sealed class BiomePlayer : ModPlayer
{
	private const int Pause = 20; // Updates between two messages.
	private const int Coarse = 24; // Of 255. Smaller changes of the strength are not told.

	private byte[] told = Array.Empty<byte>();
	private readonly List<int> before = new();
	private uint looked = uint.MaxValue, sent;

	public Reading Reading { get; } = new();

	/// <summary>Called by the game in the middle of looking for its own biomes, when those are already known.</summary>
	internal Reading Look()
	{
		if (looked == Main.GameUpdateCount || Main.netMode == NetmodeID.Server)
			return Reading;
		looked = Main.GameUpdateCount;
		before.Clear();
		for (int i = 0; i < Reading.Count; i++)
		{
			if (Reading[BiomeContent.Get<Biome>(i)] > 0)
				before.Add(i);
		}
		Reading.Update(that => Spot.Of(Player, that));
		for (int i = 0; i < Reading.Count; i++)
		{
			Biome biome = BiomeContent.Get<Biome>(i);
			bool was = before.Contains(i), isIn = Reading.In(biome);
			if (isIn && !was)
				biome.OnEnter(Player);
			else if (was && !isIn)
				biome.OnLeave(Player);
		}
		return Reading;
	}

	public override void PreUpdateBuffs()
	{
		if (Player.whoAmI != Main.myPlayer)
			return;
		Look();
		if (Main.netMode == NetmodeID.MultiplayerClient && Main.GameUpdateCount - sent >= Pause && Changes() is { Count: > 0 } changes)
		{
			sent = Main.GameUpdateCount;
			Packets.SendBiomes(Player.whoAmI, changes);
		}
	}

	private List<(int Biome, byte Strength)> Changes()
	{
		if (told.Length != Reading.Count)
			told = new byte[Reading.Count];
		List<(int, byte)> changes = null;
		for (int i = 0; i < told.Length; i++)
		{
			byte now = ToByte(Reading[BiomeContent.Get<Biome>(i)]);
			if (now == told[i] || now > 0 && told[i] > 0 && Math.Abs(now - told[i]) < Coarse)
				continue;
			told[i] = now;
			(changes ??= new()).Add((i, now));
		}
		return changes;
	}

	internal static byte ToByte(float strength) => strength <= 0 ? (byte)0 : (byte)Math.Clamp((int)MathF.Round(strength * 255), 1, 255);

	/// <summary>From the computer of that player, which is the only one that counts.</summary>
	internal void Hear(int biome, byte strength) => Reading.Set(biome, strength / 255f);

	public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
	{
		if (Main.netMode != NetmodeID.Server)
			return;
		var all = new List<(int, byte)>();
		foreach (Biome biome in Reading.All)
			all.Add((biome.Type, ToByte(Reading[biome])));
		if (all.Count > 0)
			Packets.SendBiomes(Player.whoAmI, all, toWho, fromWho);
	}

	public override void PlayerDisconnect() => Reading.Clear();
}
