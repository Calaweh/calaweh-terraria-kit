using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace WindowKit.Words;

/// <summary>Lets somebody nearby say examples, to see all kinds of <see cref="Accent"/> in the window of the game. Only on the computer of who asks.</summary>
public class WordPreview : ModCommand
{
	public const int Lines = 5;

	private static int next;
	private static bool isKnown;

	public override CommandType Type => CommandType.Chat;
	public override string Command => "words";
	public override string Usage => "/words [number] | known";
	public override string Description => Text("Description").Value;

	private static LocalizedText Text(string key) => Language.GetText("Mods.WindowKit.Words." + key);

	/// <param name="number">From 1.</param>
	public static string Example(int number, bool isKnown)
	{
		var secret = ModContent.GetInstance<Secret>();
		return Text("Line" + number).Format(secret.Mark(Text("When").Value, isKnown), secret.Mark(Text("Who").Value, isKnown));
	}

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		Player player = caller.Player;
		var reach = new Rectangle((int)player.Center.X - Player.tileRangeX * 16, (int)player.Center.Y - Player.tileRangeY * 16, Player.tileRangeX * 32, Player.tileRangeY * 32);
		if (Main.npc.Where(npc => npc.active && npc.CanBeTalkedTo && npc.Hitbox.Intersects(reach)).MinBy(npc => npc.Distance(player.Center)) is not NPC speaker)
		{
			caller.Reply(Text("Nobody").Value, Color.LightGray);
			return;
		}
		if (args.FirstOrDefault() == "known")
			(isKnown, next) = (!isKnown, Lines - 1);
		else if (int.TryParse(args.FirstOrDefault(), out int number) && number is >= 1 and <= Lines)
			next = number - 1;
		player.SetTalkNPC(speaker.whoAmI);
		Main.npcChatText = Example(next + 1, isKnown);
		next = (next + 1) % Lines;
	}
}
