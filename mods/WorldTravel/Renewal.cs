using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WindowKit;
using Terraria.Social;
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
public class RenewMenu : ChoiceWindow
{
	private CustomWorld world;

	private string Text(string key) => Mod.GetLocalization("Renew." + key).Value;

	protected override string Question => Mod.GetLocalization("Renew.Question").Format(world.DisplayName.Value);
	protected override string Note => Text("Warning");

	public static void Open(CustomWorld world)
	{
		var menu = ModContent.GetInstance<RenewMenu>();
		menu.world = world;
		menu.Open();
	}

	protected override IReadOnlyList<(string Text, Action Do)> Choices() => new (string, Action)[]
	{
		(Text("No"), () => { }), // First, so that nobody deletes it by a quick click.
		(Text("Yes"), () =>
		{
			Renewal.Request(world);
			Sailor.SailTo(world);
		}),
	};
}
