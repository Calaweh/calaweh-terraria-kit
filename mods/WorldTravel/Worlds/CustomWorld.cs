using PlaceKit.Places;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;

namespace WorldTravel.Worlds;

/// <summary>
/// The parent of all worlds of our own. The game decides by height alone where space and the underworld are; here each world decides itself.
/// These are rules, not terrain: a change also works in worlds that already exist.
/// </summary>
public abstract class CustomWorld : Subworld
{
	private const int CameraEdge = 41; // Rows at the top that nobody can see.

	/// <summary>Little gravity, a black sky and harpies at the top.</summary>
	public virtual bool HasSpace => false;

	/// <summary>Water dries up, and the monsters, music and background of hell in the lowest 200 rows.</summary>
	public virtual bool HasUnderworld => false;

	/// <summary>1 is normal, for players and monsters. Works everywhere in this world.</summary>
	public virtual float Gravity => 1;

	/// <summary>Everything counts as a cave from top to bottom: no sky, daylight or rain, and only cave monsters.</summary>
	public virtual bool AllUnderground => false;

	/// <summary>The people of the main world move into empty houses here, and the travelling merchant comes.</summary>
	public virtual bool HasTownNPCs => false;

	/// <summary>Whether one of the people of the main world may be here. Only they are asked about, never monsters or people of this world.</summary>
	public virtual bool Welcomes(NPC guest) => HasTownNPCs;

	/// <summary>Water flows, plants grow, and day and night pass.</summary>
	public override bool NormalUpdates => true;

	public override void OnEnter() => SubworldSystem.hideUnderworld = !HasUnderworld;

	public override void OnLoad()
	{
		if (!AllUnderground)
			return;
		Main.worldSurface = CameraEdge - 1;
		Main.rockLayer = CameraEdge;
	}
}

/// <summary>Tells PlaceKit which map this is, so that places in different maps can know each other.</summary>
public class MapName : ModSystem
{
	public override void ClearWorld() => Atlas.Map = SubworldSystem.Current?.FullName ?? "";
}
