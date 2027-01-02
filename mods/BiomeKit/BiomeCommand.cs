using System.Linq;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace BiomeKit;

/// <summary>Says which biomes are around the player and how strong each is. With a name it says how that one is recognised here.</summary>
public class BiomeCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "biome";
	public override string Usage => "/biome [name | all]";
	public override string Description => Text("Description").Value;

	private static LocalizedText Text(string key) => Language.GetText("Mods.BiomeKit.Command." + key);

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		Player player = caller.Player;
		string name = string.Join(' ', args);
		Reading reading = player.Biomes();
		if (name == "")
		{
			caller.Reply(Text("Here").Format(List(reading)), Color.LightGreen);
			foreach (Hazard hazard in player.Hazards().All)
				caller.Reply(Text("Hazard").Format(hazard.DisplayName.Value, Percent(player.Hazards()[hazard]), Percent(hazard.ResistanceOf(player))), hazard.Color);
			return;
		}
		if (name == "all")
		{
			caller.Reply(string.Join(", ", BiomeContent.All<Biome>().Select(one => $"{one.DisplayName.Value} ({one.Key})")), Color.LightGray);
			return;
		}
		Biome biome = BiomeContent.All<Biome>().Cast<Biome>().FirstOrDefault(one => one.Key.EndsWith(name, System.StringComparison.OrdinalIgnoreCase) || one.DisplayName.Value.Equals(name, System.StringComparison.OrdinalIgnoreCase));
		if (biome == null)
			caller.Reply(Text("Unknown").Format(name), Color.LightGray);
		else
			caller.Reply(Text("Why").Format(biome.DisplayName.Value, Percent(reading[biome]), reading.Explain(biome, player)), Color.LightGreen);
	}

	private static string List(Reading reading) => string.Join(", ", reading.All.OrderByDescending(biome => reading[biome]).Select(biome => $"{biome.DisplayName.Value} {Percent(reading[biome])}"));

	private static string Percent(float strength) => strength.ToString("P0");
}
