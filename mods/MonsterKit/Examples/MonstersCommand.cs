using System;
using System.Linq;
using Microsoft.Xna.Framework;
using MonsterKit.Game;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace MonsterKit.Examples;

/// <summary><c>/monsters Swarmer 30</c> places example monsters above the player, or above every player from the server console.</summary>
public class MonstersCommand : ModCommand
{
	public override string Command => "monsters";
	public override CommandType Type => CommandType.World | CommandType.Console;
	public override string Usage => "/monsters <name> [count], or /monsters ai";
	public override string Description => Say("Description");

	private string Say(string key, params object[] values) => Mod.GetLocalization("Command." + key).Format(values);

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (caller.CommandType != CommandType.Console && Main.netMode == NetmodeID.Server && !ModContent.GetInstance<MonsterKitConfig>().PlayersMaySpawnMonsters)
			throw new UsageException(Say("NotAllowed"));

		if (args.FirstOrDefault() == "ai") // Shows which logic each monster uses now.
		{
			var now = Main.npc.Where(n => n.active && n.ModNPC is ICoordinatedMonster).GroupBy(n => (n.ModNPC.Name, n.GetGlobalNPC<CoordinatedNPC>().Strategy));
			caller.Reply(string.Join(", ", now.Select(g => $"{g.Count()} {g.Key.Name}: {g.Key.Strategy}").DefaultIfEmpty(Say("None"))));
			return;
		}

		var examples = Mod.GetContent<ExampleMonster>().ToArray();
		ExampleMonster chosen = examples.FirstOrDefault(m => m.Name.Equals(args.FirstOrDefault(), StringComparison.OrdinalIgnoreCase));
		int count = 1;
		if (chosen == null || (args.Length > 1 && !int.TryParse(args[1], out count)))
			throw new UsageException(Say("Names", Usage, string.Join(", ", examples.Select(m => m.Name))));

		Player[] players = caller.Player != null ? new[] { caller.Player } : Main.player.Where(p => p.active).ToArray();
		int spawned = 0;
		// Coordination.Count only changes at the next update, so count the new ones here.
		int room = ModContent.GetInstance<MonsterKitConfig>().MaxMonsters - Coordination.Count;
		for (int i = 0; players.Length > 0 && i < count && spawned < room; i++)
		{
			Vector2 position = players[i % players.Length].Center + new Vector2(Main.rand.Next(-400, 401), -Main.rand.Next(150, 350));
			if (NPC.NewNPC(new EntitySource_Misc("MonsterKit command"), (int)position.X, (int)position.Y, chosen.Type) < Main.maxNPCs)
				spawned++;
		}
		caller.Reply(Say("Spawned", spawned, chosen.Name));
	}
}
