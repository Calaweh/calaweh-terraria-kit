using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.ModLoader;
using Terraria.UI;

namespace MonsterProbe;

/// <summary>Goes to a boat, right-clicks it, picks the island, and sails home again. Started with -probeboat X,Y (a floor tile of the pier).</summary>
public static class BoatProbe
{
	private enum Step { GoToBoat, OpenMenu, ChooseIsland, OnIsland, OpenIslandMenu, ChooseHome, BackHome, Done }

	private const int Timeout = 45 * 60, Look = 3 * 60;

	private static Step step;
	private static int since, arrivedAt;
	private static Vector2 pier, departure;
	private static string home;

	public static bool Enabled { get; private set; }
	public static bool Done => step == Step.Done;

	public static void Install(string position)
	{
		int[] tile = position.Split(',').Select(int.Parse).ToArray();
		pier = new Vector2(tile[0] * 16, tile[1] * 16 - 48);
		Enabled = true;
	}

	/// <summary>Returns lines for the result file.</summary>
	public static IEnumerable<string> Update(int ticks, long now)
	{
		Player player = Main.LocalPlayer;
		int waited = ticks - since;
		string line = null;
		switch (step)
		{
			case Step.GoToBoat:
				home = Main.worldName;
				player.UnityTeleport(pier);
				Next();
				break;
			case Step.OpenMenu when waited > Look:
				ClientProbe.TakePicture("boat");
				departure = player.position;
				line = $"boat {now} menu {RightClickBoat()}";
				Next();
				break;
			case Step.ChooseIsland when waited > 60:
				if (waited == 61)
					ClientProbe.TakePicture("menu");
				else if (waited > 90)
				{
					line = $"boat {now} choose {Choose(0)}";
					Next();
				}
				break;
			case Step.OnIsland:
				if (Arrived(Main.worldName != home))
				{
					line = string.Create(CultureInfo.InvariantCulture, $"boat {now} island {Vector2.Distance(player.position, new Vector2(Main.spawnTileX, Main.spawnTileY) * 16):F0} {Main.maxTilesX}");
					ClientProbe.TakePicture("island");
					Next();
				}
				break;
			case Step.OpenIslandMenu when waited > 30:
				line = $"boat {now} menu2 {RightClickBoat()}";
				Next();
				break;
			case Step.ChooseHome when waited > 60:
				if (waited == 61)
					ClientProbe.TakePicture("menu2");
				else if (waited > 90)
				{
					line = $"boat {now} choose2 {Choose(0)}";
					Next();
				}
				break;
			case Step.BackHome:
				if (Arrived(Main.worldName == home && waited > 60))
				{
					line = string.Create(CultureInfo.InvariantCulture, $"boat {now} home {Vector2.Distance(player.position, departure):F0} {Main.maxTilesX}");
					ClientProbe.TakePicture("home");
					Next();
				}
				break;
		}
		if (line == null && step != Step.Done && waited > Timeout)
		{
			line = $"boat {now} timeout {step}";
			step = Step.Done;
		}
		if (line != null)
			yield return line;

		void Next()
		{
			step++;
			since = ticks;
			arrivedAt = 0;
		}

		// Looks around for a moment before going on.
		bool Arrived(bool there)
		{
			if (there && arrivedAt == 0)
				arrivedAt = ticks;
			return there && ticks - arrivedAt > Look;
		}
	}

	/// <summary>1 when a boat was in reach and its menu opened.</summary>
	private static int RightClickBoat()
	{
		int type = ModContent.Find<ModTile>("WorldTravel/BoatTile").Type;
		Point center = Main.LocalPlayer.Center.ToTileCoordinates();
		for (int x = center.X - 14; x <= center.X + 14; x++)
		{
			for (int y = center.Y - 8; y <= center.Y + 8; y++)
			{
				if (Main.tile[x, y].HasTile && Main.tile[x, y].TileType == type)
				{
					TileLoader.RightClick(x + 2, y + 1);
					return Window()?.CurrentState != null ? 1 : 0;
				}
			}
		}
		return 0;
	}

	private static UserInterface Window()
	{
		System.Type menu = ModLoader.GetMod("WorldTravel").Code.GetType("WorldTravel.Boats.HarborMenu", true);
		return (UserInterface)menu.GetField("Interface", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy)?.GetValue(ModContent.GetContent<ModType>().First(content => content.GetType() == menu));
	}

	/// <summary>Clicks a button as the mouse would. Returns its text.</summary>
	private static string Choose(int index)
	{
		UIElement panel = Window()?.CurrentState?.Children.First();
		UITextPanel<string>[] buttons = panel?.Children.OfType<UITextPanel<string>>().ToArray() ?? Array.Empty<UITextPanel<string>>();
		if (index >= buttons.Length)
			return "nothing";

		string text = buttons[index].Text;
		buttons[index].LeftClick(new UIMouseEvent(buttons[index], buttons[index].GetDimensions().Center()));
		return text.Replace(' ', '_');
	}
}
