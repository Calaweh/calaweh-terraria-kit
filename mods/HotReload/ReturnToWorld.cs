using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace HotReload;

/// <summary>Goes back to the same world and place after the mods were loaded again, or to the world that tools/hot.py --start asks for. Single player only.</summary>
internal class ReturnToWorld : ModPlayer
{
	private static readonly TimeSpan Valid = TimeSpan.FromMinutes(10);
	private static Vector2? place;
	private static string subworld; // Where the place is, when it is not in the main world.

	private static string Note => Path.Combine(HotReload.Folder, "return.txt");

	public static void Remember()
	{
		Vector2 position = Main.LocalPlayer.position;
		File.WriteAllLines(Note, [Main.ActivePlayerFileData.Path, (Subworlds.Main ?? Main.ActiveWorldFileData).Path, position.X.ToString(CultureInfo.InvariantCulture), position.Y.ToString(CultureInfo.InvariantCulture), Subworlds.Current ?? ""]);
	}

	public static bool Try()
	{
		if (!File.Exists(Note))
			return false;
		string[] lines = File.ReadAllLines(Note);
		bool recent = DateTime.UtcNow - File.GetLastWriteTimeUtc(Note) < Valid;
		File.Delete(Note); // Before anything can go wrong, so that it is never tried twice.
		if (!recent || lines.Length < 2)
			return false;

		Main.LoadPlayers();
		Main.LoadWorlds();
		PlayerFileData player = Main.PlayerList.FirstOrDefault(p => IsSame(p.Path, lines[0]));
		WorldFileData world = Main.WorldList.FirstOrDefault(w => IsSame(w.Path, lines[1]) && w.IsValid);
		if (player == null || world == null)
			return false;
		place = lines.Length < 4 ? null : new Vector2(float.Parse(lines[2], CultureInfo.InvariantCulture), float.Parse(lines[3], CultureInfo.InvariantCulture));
		subworld = lines.Length < 5 || lines[4] == "" ? null : lines[4];
		Main.menuMultiplayer = Main.menuServer = false;
		Main.ServerSideCharacter = false;
		player.SetAsActive();
		world.SetAsActive();
		Main.menuMode = 10;
		WorldGen.playWorld();
		return true;
	}

	private static bool IsSame(string path, string other) => string.Equals(Path.GetFullPath(path), Path.GetFullPath(other), StringComparison.OrdinalIgnoreCase);

	public override void OnEnterWorld()
	{
		if (subworld != null)
			return; // It comes here again in the other world.
		if (place is Vector2 position && Main.netMode == NetmodeID.SinglePlayer)
		{
			Player.Teleport(position, -1);
			Player.fallStart = (int)(Player.position.Y / 16);
		}
		place = null;
	}

	/// <summary>Only now the main world really runs, and can be left again.</summary>
	public override void PostUpdate()
	{
		if (subworld == null || Player.whoAmI != Main.myPlayer || Main.gameMenu)
			return;
		string wanted = subworld;
		subworld = null;
		if (Main.netMode != NetmodeID.SinglePlayer || !Subworlds.Enter(wanted))
			place = null;
	}
}
