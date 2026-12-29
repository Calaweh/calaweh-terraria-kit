using System.Linq;
using Microsoft.Xna.Framework;
using PlaceKit.Places;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceProbe;

public class Hidden : GlobalPlace
{
	public static bool Hides;
	public override bool IsOnMap(Place place) => !Hides;
}

/// <summary>Two scenes for the same village, of which the heavier one is only there at times.</summary>
public class QuietScene : Scene
{
	public static bool IsUsed;
	public override int Music => MusicID.TownDay;
	public override bool Fits(Place place, Player player) => IsUsed && place.Key == "test/hamlet";
}

public class LoudScene : QuietScene
{
	public static bool IsLoud;
	public override int Weight => 1;
	public override int Music => MusicID.Jungle;
	public override bool Fits(Place place, Player player) => IsLoud && base.Fits(place, player);
}

/// <summary>Places on the map, and their music.</summary>
public partial class Recorder
{
	private void CheckMap(Place place)
	{
		Point seen = place.Area.Center;
		Say("GA8", "a place is on the map before anybody has seen it", !PlaceMap.IsShown(place, (_, _) => false));
		Say("GA8", "a place that was seen is not on the map", PlaceMap.IsShown(place, (x, y) => (x, y) == (seen.X, seen.Y)));
		Hidden.Hides = true;
		Say("GA8", "a place cannot be left out", !PlaceMap.IsShown(place, (_, _) => true));
		Hidden.Hides = false;
		Say("GA8", "the name is wrong: " + PlaceMap.TextOf(place), PlaceMap.TextOf(place).StartsWith(place.DisplayName) && place.DisplayName.Length > 0);

		Player player = Main.player[Two];
		Vector2 before = player.Center;
		var effect = ModContent.GetInstance<SceneOfPlace>();
		int MusicAt(Vector2 where)
		{
			player.Center = where;
			player.GetModPlayer<PlacePlayer>().PostUpdate();
			return effect.IsSceneEffectActive(player) ? Scene.Around(player).Music : -1;
		}
		Vector2 outside = Atlas.All.Aggregate(place.Center, (where, one) => new Vector2(where.X, System.Math.Min(where.Y, one.Area.Top * 16 - 800)));
		int none = MusicAt(place.Center);
		QuietScene.IsUsed = true;
		int quiet = MusicAt(place.Center);
		LoudScene.IsLoud = true;
		int loud = MusicAt(place.Center);
		int away = MusicAt(outside);
		QuietScene.IsUsed = LoudScene.IsLoud = false;
		Say("GA7", $"the music of a place is wrong: {none}, {quiet}, {loud}, outside {away}", none == -1 && quiet == MusicID.TownDay && loud == MusicID.Jungle && away == -1);
		Say("GA7", "it is stronger than a boss", effect.Priority < SceneEffectPriority.BossLow);
		MusicAt(before);
	}
}
