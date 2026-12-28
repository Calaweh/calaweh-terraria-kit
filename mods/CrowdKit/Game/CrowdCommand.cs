using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace CrowdKit.Game;

/// <summary>A crowd comes from both sides. Only for the host. Runs on the server.</summary>
public class CrowdCommand : ModCommand
{
	private const int Nearest = 60, Farthest = 260; // Tiles.

	public override CommandType Type => CommandType.World;
	public override string Command => "crowd";
	public override string Usage => "/crowd <count> [name of the monster] | clear";
	public override string Description => Mod.GetLocalization("Command.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		Player player = caller.Player;
		if (Main.netMode == NetmodeID.Server && !NetMessage.DoesPlayerSlotCountAsAHost(player.whoAmI))
		{
			caller.Reply(Mod.GetLocalization("OnlyHost").Value);
			return;
		}
		if (args.FirstOrDefault() == "clear")
		{
			Crowds.Clear();
			return;
		}
		if (args.Length == 0 || !int.TryParse(args[0], out int count) || count < 1)
		{
			caller.Reply($"{Usage}   ({Crowds.Count})");
			return;
		}
		int type = args.Length == 1 ? NPCID.GoblinPeon : Find(string.Concat(args.Skip(1)));
		if (Kind.Of(type) == null)
		{
			caller.Reply(Mod.GetLocalization("Command.Unknown").Value);
			return;
		}
		int before = Crowds.Count;
		Point middle = player.Center.ToTileCoordinates();
		Crowds.Hunt(type, Enumerable.Range(0, Math.Min(count, Crowds.Most)).Select(i => new Point(middle.X + (i % 2 * 2 - 1) * Main.rand.Next(Nearest, Farthest), middle.Y - 30)), player);
		caller.Reply(Mod.GetLocalization("Command.Here").Format(Crowds.Count - before, Lang.GetNPCNameValue(type)));
	}

	private static int Find(string name)
	{
		if (NPCID.Search.TryGetId(name, out int id))
			return id;
		return ContentSamples.NpcsByNetId.Keys.FirstOrDefault(type => type > 0 && Lang.GetNPCNameValue(type).Replace(" ", "").Equals(name, StringComparison.OrdinalIgnoreCase));
	}
}
