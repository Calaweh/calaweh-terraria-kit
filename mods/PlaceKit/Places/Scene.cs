using System.Linq;
using Terraria;
using Terraria.ModLoader;

namespace PlaceKit.Places;

/// <summary>
/// The music and the background of some places. There is none until a mod writes a class for it, and then only while a player is inside.
/// Music of the game is in <see cref="Terraria.ID.MusicID"/>. Bosses and invasions keep their own.
/// </summary>
public abstract class Scene : PlaceContent
{
	/// <summary>Asked in every update of a player who is in a place. So it can depend on the time or on the state of the place.</summary>
	public abstract bool Fits(Place place, Player player);

	/// <summary>When several fit, the largest is used.</summary>
	public virtual int Weight => 0;

	/// <summary>-1 leaves the music as it is.</summary>
	public virtual int Music => -1;

	/// <summary>Null leaves it as it is. To use one of the game, return its slots in the ChooseTexture methods of the style.</summary>
	public virtual ModSurfaceBackgroundStyle Surface => null;

	/// <inheritdoc cref="Surface"/>
	public virtual ModUndergroundBackgroundStyle Underground => null;

	/// <summary>What this player sees and hears now, or null. The smallest place comes first, then the ones around it.</summary>
	public static Scene Around(Player player)
	{
		if (All<Scene>().Count == 0 || player.GetModPlayer<PlacePlayer>().Here is not Place here)
			return null;
		return Best(here, player) ?? Atlas.All.Where(place => place != here && place.Area.Contains(player.Center.ToTileCoordinates())).OrderBy(place => place.Area.Width * place.Area.Height).Select(place => Best(place, player)).FirstOrDefault(scene => scene != null);
	}

	private static Scene Best(Place place, Player player)
	{
		Scene best = null;
		foreach (PlaceContent one in All<Scene>())
		{
			if (one is Scene scene && scene.Weight > (best?.Weight ?? int.MinValue) && scene.Fits(place, player))
				best = scene;
		}
		return best;
	}
}

/// <summary>Gives the <see cref="Scene"/> to the game, which returns to its own as soon as nobody asks for another.</summary>
public class SceneOfPlace : ModSceneEffect
{
	private static Scene Now => Main.gameMenu ? null : Scene.Around(Main.LocalPlayer);

	public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
	public override int Music => Now?.Music ?? -1;
	public override ModSurfaceBackgroundStyle SurfaceBackgroundStyle => Now?.Surface;
	public override ModUndergroundBackgroundStyle UndergroundBackgroundStyle => Now?.Underground;

	public override bool IsSceneEffectActive(Player player) => Scene.Around(player) != null;
}
