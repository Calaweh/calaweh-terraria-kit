using System.Linq;
using BiomeKit.Biomes;
using BiomeKit.Hazards;
using BiomeKit.Lands;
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

	internal static LocalizedText Text(string key) => Language.GetText("Mods.BiomeKit.Command." + key);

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

/// <summary>Says where biomes have got their land. Only who calculates the world knows it.</summary>
public class LandCommand : ModCommand
{
	public override CommandType Type => CommandType.World;
	public override string Command => "biomes";
	public override string Description => BiomeCommand.Text("LandDescription").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		foreach (Claim claim in Grounds.Claims)
			caller.Reply(BiomeCommand.Text("Land").Format(NameOf(claim.Owner), claim.Area.Left, claim.Area.Right, claim.Area.Top, claim.Area.Bottom), Color.LightGreen);
		foreach (Biome biome in BiomeContent.All<Biome>().Cast<Biome>())
		{
			if (Growths.Of(biome) is { Count: > 0 } growth)
				caller.Reply(BiomeCommand.Text("Grown").Format(biome.DisplayName.Value, growth.Count, biome.Spread.Most), Color.LightGreen);
		}
		foreach ((string key, string reason) in Grounds.Missing)
			caller.Reply(BiomeCommand.Text("Missing").Format(NameOf(key), reason), Color.Orange);
		if (Grounds.Claims.Count + Grounds.Missing.Count == 0)
			caller.Reply(BiomeCommand.Text("NoLand").Value, Color.LightGray);
	}

	private static string NameOf(string key) => BiomeContent.Find<Biome>(key)?.DisplayName.Value ?? key;
}
