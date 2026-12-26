using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace PerfKit.Fixes;

/// <summary>
/// Vanilla compresses every map section a player is missing in one server update: usually three when crossing
/// a section border, 9 to 15 ms in total. This compresses faster and spreads the sections over several updates.
/// </summary>
public class SectionSending : ModSystem
{
	// How far ahead, in updates, to look when choosing which section a moving player needs first.
	private const int LookAhead = 30;

	private static readonly FrameBudget Budget = new(milliseconds: 2);
	private static readonly List<Point> Missing = new();

	public override bool IsLoadingEnabled(Mod mod) => ModContent.GetInstance<PerfKitConfig>().SmoothSectionSending;

	public override void Load()
	{
		On_NetMessage.CompressTileBlock += CompressFaster;
		IL_Main.UpdateServer += SpreadSections;
	}

	// Same format and size as vanilla's Ionic.Zlib, so clients need no change.
	private static void CompressFaster(On_NetMessage.orig_CompressTileBlock orig, int xStart, int yStart, short width, short height, Stream stream)
	{
		using var scope = SpikeLog.Measure("map section compression");

		using var raw = new MemoryStream(32 * 1024);
		using var writer = new BinaryWriter(raw);
		writer.Write(xStart);
		writer.Write(yStart);
		writer.Write(width);
		writer.Write(height);
		NetMessage.CompressTileBlock_Inner(writer, xStart, yStart, width, height);
		writer.Flush();

		using var deflate = new DeflateStream(stream, CompressionLevel.Optimal, leaveOpen: true);
		deflate.Write(raw.GetBuffer(), 0, (int)raw.Length);
	}

	// Only the check that runs every update is changed. Teleports call CheckSection themselves and still send everything at once.
	private void SpreadSections(ILContext il)
	{
		var c = new ILCursor(il);
		if (!c.TryGotoNext(i => i.MatchCall<RemoteClient>(nameof(RemoteClient.CheckSection))))
		{
			Mod.Logger.Warn("Main.UpdateServer has changed; map sections are sent the vanilla way.");
			return;
		}

		c.Remove();
		c.EmitDelegate(SendMissingSections);
	}

	private static void SendMissingSections(int player, Vector2 position, int range)
	{
		RemoteClient client = Netplay.Clients[player];
		int centerX = Netplay.GetSectionX((int)(position.X / 16));
		int centerY = Netplay.GetSectionY((int)(position.Y / 16));

		Missing.Clear();
		for (int x = centerX - range; x <= centerX + range; x++)
		{
			for (int y = centerY - range; y <= centerY + range; y++)
			{
				if (x >= 0 && x < Main.maxSectionsX && y >= 0 && y < Main.maxSectionsY && !client.TileSections[x, y])
					Missing.Add(new Point(x, y));
			}
		}

		if (Missing.Count == 0)
			return;

		// The player must never stand in a section they do not have, whatever it costs.
		var center = new Point(centerX, centerY);
		if (Missing.Remove(center))
			Send(client, center);

		Vector2 target = position + Main.player[player].velocity * LookAhead;
		Missing.Sort((a, b) => DistanceSquared(a, target).CompareTo(DistanceSquared(b, target)));

		foreach (Point section in Missing)
		{
			// The rest is still marked as missing, so the next update continues here.
			if (!Budget.TryBegin())
				return;

			Send(client, section);
			Budget.End();
		}
	}

	private static void Send(RemoteClient client, Point section)
	{
		// Vanilla announces the number of sections first; the client uses it for its status text.
		NetMessage.SendData(MessageID.StatusTextSize, client.Id, -1, Lang.inter[44].ToNetworkText(), 1);
		client.StatusText2 = Language.GetTextValue("Net.IsReceivingTileData");
		client.StatusMax++;
		NetMessage.SendSection(client.Id, section.X, section.Y);
	}

	private static float DistanceSquared(Point section, Vector2 position)
	{
		var middle = new Vector2((section.X + 0.5f) * Main.sectionWidth, (section.Y + 0.5f) * Main.sectionHeight) * 16;
		return Vector2.DistanceSquared(middle, position);
	}
}
