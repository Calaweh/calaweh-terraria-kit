using System;
using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Events;
using PlaceKit.People;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Places;

/// <summary>Lets the host mark places by hand. Runs on the server.</summary>
public class PlaceCommand : ModCommand
{
	private const int Radius = 40, Largest = 400, MostPeople = 50;

	public override CommandType Type => CommandType.World;
	public override string Command => "place";
	public override string Usage => "/place add <name> [radius] [tags ...] | state <state> | people <count> | event [name] | remove | list";
	public override string Description => Mod.GetLocalization("Command.Description").Value;

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		void Reply(string key, params object[] values) => caller.Reply(Mod.GetLocalization("Command." + key).Format(values), Color.LightGray);

		Player player = caller.Player;
		string word = args.FirstOrDefault() ?? "";
		if (word == "list")
		{
			foreach (Place place in Atlas.All)
				caller.Reply($"{place.DisplayName}: {place.State.DisplayName}, {place.Area.Width} x {place.Area.Height}, {string.Join(" ", place.Tags)}");
			Reply("Count", Atlas.All.Count);
			return;
		}
		if (Main.netMode == NetmodeID.Server && !NetMessage.DoesPlayerSlotCountAsAHost(player.whoAmI))
		{
			caller.Reply(Mod.GetLocalization("OnlyHost").Value);
			return;
		}

		Place here = Atlas.At(player.Center);
		switch (word)
		{
			case "add" when args.Length > 1:
				bool hasRadius = args.Length > 2 && int.TryParse(args[2], out _);
				int radius = hasRadius ? Math.Clamp(int.Parse(args[2]), 1, Largest) : Radius;
				Point center = player.Center.ToTileCoordinates();
				var added = new Place($"player/{Guid.NewGuid():N}")
				{
					Name = args[1],
					Area = new Rectangle(center.X - radius, center.Y - radius, radius * 2, radius * 2),
					Tags = args.Skip(hasRadius ? 3 : 2).ToHashSet(),
				};
				Atlas.Add(added);
				Reply("Added", added.DisplayName);
				break;
			case "remove" when here != null:
				Atlas.Remove(here);
				Reply("Removed", here.DisplayName);
				break;
			case "state" when here != null && args.Length > 1:
				if (PlaceContent.All<PlaceState>().FirstOrDefault(state => state.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase)) is not PlaceState chosen)
				{
					Reply("States", string.Join(", ", PlaceContent.All<PlaceState>().Select(state => state.Name)));
					break;
				}
				Atlas.SetState(here, chosen);
				Reply("State", here.DisplayName, chosen.DisplayName);
				break;
			case "people" when here != null && args.Length > 1 && int.TryParse(args[1], out int count):
				var people = here.Get<Population>();
				for (int i = 0; i < count && people.All.Count < MostPeople; i++)
					people.Add((Job)Main.rand.Next(PlaceContent.All<Job>().ToArray()));
				Reply("People", people.All.Count, here.DisplayName);
				break;
			case "event" when here != null:
				Happening happening = here.Get<Happening>();
				if (args.Length == 1)
					happening.Stop();
				else if (PlaceContent.All<PlaceEvent>().FirstOrDefault(what => what.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase)) is not PlaceEvent wanted || !happening.Start(wanted))
					Reply("Events", string.Join(", ", PlaceContent.All<PlaceEvent>().Where(what => ((PlaceEvent)what).Fits(here)).Select(what => what.Name)));
				break;
			case "remove" or "state" or "people" or "event" when here == null:
				Reply("Nowhere");
				break;
			default:
				caller.Reply(Usage);
				break;
		}
	}
}
