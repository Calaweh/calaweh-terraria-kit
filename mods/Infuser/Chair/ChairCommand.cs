using System.Linq;
using ClassKit.Game;
using Infuser.Medicine;
using Infuser.Talents;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Chair;

/// <summary>To try things out: changes the chair on which the player sits, fills the bars, or forgets everything from the chair.</summary>
public class ChairCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "chair";
	public override string Usage => "/chair 1-3 | fill | reset";
	public override string Description => Mod.GetLocalization("Command.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = args.FirstOrDefault() ?? "";
		string answer = "Usage";
		BuildPlayer build = caller.Player.Build();
		if (int.TryParse(word, out int grade) && grade is >= 1 and <= ChairTile.HighestGrade)
		{
			answer = "SitDown";
			if (caller.Player.GetModPlayer<Sitter>().Seat is Point corner)
			{
				ChairTile.SetGrade(corner, grade);
				answer = "Done";
			}
		}
		else if (word == "fill")
		{
			foreach (Meter meter in build.Meters)
				build.Gauge(meter).Add(1);
			answer = "Done";
		}
		else if (word == "reset")
		{
			foreach (Perk perk in Drug.All.Select(drug => (Perk)drug.Meter).Concat(TalentRules.All.OfType<SeatTalent>()))
				build.Lock(perk);
			answer = "Done";
		}
		caller.Reply(Mod.GetLocalization("Command." + answer).Value, Color.LightGray);
	}
}
