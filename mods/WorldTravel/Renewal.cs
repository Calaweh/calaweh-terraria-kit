using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Social;
using Terraria.UI;
using Terraria.Utilities;
using WorldTravel.Boats;
using WorldTravel.Worlds;

namespace WorldTravel;

/// <summary>
/// Makes a world of this mod anew: the saved one is deleted on the way there, after the game has saved the world that the player leaves.
/// The library then finds no file and generates the world. The main world is never touched.
/// </summary>
public class Renewal : ModSystem
{
	private static CustomWorld wanted;

	/// <summary>False when the library has changed. Then nothing is ever deleted.</summary>
	public static bool Works { get; private set; }

	public override void Load()
	{
		const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
		MethodInfo load = typeof(SubworldSystem).GetMethod("LoadWorld", any, Type.EmptyTypes);
		Works = load != null;
		if (Works)
			MonoModHooks.Add(load, DeleteFirst);
		else
			Mod.Logger.Warn("SubworldLibrary has changed: worlds cannot be made anew.");
	}

	public override void Unload() => (wanted, Works) = (null, false);

	/// <summary>The next time that somebody enters this world, it is a new one.</summary>
	public static void Request(CustomWorld world) => wanted = world;

	private static void DeleteFirst(Action original)
	{
		if (wanted != null && SubworldSystem.Current == wanted)
			Delete(SubworldSystem.CurrentPath);
		wanted = null; // Whoever goes somewhere else instead has changed their mind.
		original();
	}

	private static void Delete(string path)
	{
		bool isCloud = SocialAPI.Cloud != null && !path.StartsWith(Main.WorldPath);
		foreach (string file in new[] { path, System.IO.Path.ChangeExtension(path, ".twld") })
		{
			foreach (string name in new[] { file, file + ".bak" })
			{
				if (FileUtilities.Exists(name, isCloud))
					FileUtilities.Delete(name, isCloud);
			}
		}
	}
}

/// <summary>Without a name the world where the player is.</summary>
public class RenewCommand : ModCommand
{
	public override string Command => "renew";
	public override CommandType Type => CommandType.Chat;
	public override string Usage => "/renew [name]";

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string word = string.Join("", args);
		CustomWorld world = word == "" ? SubworldSystem.Current as CustomWorld : TravelCommand.Find(word);
		if (Main.netMode != NetmodeID.SinglePlayer)
			caller.Reply(Mod.GetLocalization("Renew.Alone").Value);
		else if (!Renewal.Works)
			caller.Reply(Mod.GetLocalization("Renew.Broken").Value);
		else if (world == null)
			caller.Reply(Mod.GetLocalization("Renew.Which").Format(string.Join(", ", Mod.GetContent<CustomWorld>().Select(known => $"{known.DisplayName} ({known.Name})"))));
		else
			RenewMenu.Open(world);
	}
}

/// <summary>Asks before anything is deleted.</summary>
[Autoload(Side = ModSide.Client)]
public class RenewMenu : ModSystem
{
	private static UserInterface window;

	public override void Load() => window = new UserInterface();
	public override void Unload() => window = null;

	public static void Open(CustomWorld world)
	{
		Mod mod = ModContent.GetInstance<WorldTravel>();
		string Text(string key) => mod.GetLocalization("Renew." + key).Value;
		HarborMenu.Close();
		Main.playerInventory = false; // Opening the inventory with Escape closes this window.
		window.SetState(ChoicePanel.Build(mod.GetLocalization("Renew.Question").WithFormatArgs(world.DisplayName.Value), new (string, Action)[]
		{
			(Text("No"), () => { }), // First, so that nobody deletes it by a quick click.
			(Text("Yes"), () =>
			{
				Renewal.Request(world);
				Sailor.SailTo(world);
			})
		}, Close, Text("Warning")));
		SoundEngine.PlaySound(SoundID.MenuOpen);
	}

	private static void Close()
	{
		window.SetState(null);
		SoundEngine.PlaySound(SoundID.MenuClose);
	}

	public override void UpdateUI(GameTime gameTime)
	{
		if (window?.CurrentState == null)
			return;
		if (Main.LocalPlayer.dead || Main.playerInventory)
			Close();
		else
			window.Update(gameTime);
	}

	public override void OnWorldUnload() => window?.SetState(null);

	public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
	{
		int mouse = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
		if (mouse < 0)
			return;
		layers.Insert(mouse, new LegacyGameInterfaceLayer("WorldTravel: Renew", () =>
		{
			if (window?.CurrentState != null)
				window.Draw(Main.spriteBatch, new GameTime());
			return true;
		}, InterfaceScaleType.UI));
	}
}
