using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ModLoader;

namespace ClassKit.Game;

/// <summary>Everything that a menu will do later: show, choose, remove, put first. <c>/build fill</c> fills the meters, for trying them out.</summary>
public class BuildCommand : ModCommand
{
	public override string Command => "build";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/build [add|remove|first <name>] [fill]";
	public override string Description => Mod.GetLocalization("Build.Description").Value;

	private string Text(string key, params object[] values) => Mod.GetLocalization("Build." + key).Format(values);

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		BuildPlayer build = caller.Player.Build();
		switch (args.FirstOrDefault()?.ToLowerInvariant())
		{
			case null:
				Show(caller, build);
				break;
			case "fill":
				foreach (Meter meter in build.Meters)
					build.Gauge(meter).Add(1);
				break;
			case "add":
				Answer(caller, build.Choose, args);
				break;
			case "remove":
				Answer(caller, build.Remove, args);
				break;
			case "first":
				Answer(caller, build.MoveToFront, args);
				break;
			default:
				throw new UsageException(Usage);
		}
	}

	private void Answer(CommandCaller caller, Func<Perk, ChoiceResult> change, string[] args)
	{
		string name = string.Join(" ", args.Skip(1));
		Perk perk = Perks.All.FirstOrDefault(p => name.Equals(p.Name, StringComparison.OrdinalIgnoreCase) || name.Equals(p.FullName, StringComparison.OrdinalIgnoreCase) || name == p.DisplayName.Value);
		caller.Reply(perk == null ? Text("Unknown", name) : Text(change(perk).ToString(), perk.DisplayName.Value));
	}

	private void Show(CommandCaller caller, BuildPlayer build)
	{
		if (Perks.All.Count == 0)
		{
			caller.Reply(Text("Empty"));
			return;
		}
		caller.Reply(Text("Active", List(build.Active.Select(pair => $"{pair.Perk.DisplayName} {pair.Strength:P0}"))));
		caller.Reply(Text("Meters", List(build.Meters.Select(meter => $"{meter.DisplayName} {build.Gauge(meter).Fill:P0}"))));
		caller.Reply(Text("Levels", List(Perks.Classes.Select(c => $"{c.DisplayName} {build.Level(c)}"))));
		caller.Reply(Text("Available", List(Perks.All.Where(perk => perk is not Bond && build.IsUnlocked(perk)).Select(perk => perk.Name))));
	}

	private static string List(IEnumerable<string> parts) => string.Join(", ", parts.DefaultIfEmpty("-"));
}
