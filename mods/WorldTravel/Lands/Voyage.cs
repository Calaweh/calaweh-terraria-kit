using System.IO;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WorldTravel.Boats;

namespace WorldTravel.Lands;

/// <summary>The piers at both ends of the wide lands. A boat there sails on to the next map, and arrives at the pier on its near side.</summary>
public class Voyage : ModSystem
{
	private Point left, right; // Where somebody stands on the pier. (0, 0) when there is none.

	/// <param name="side">-1 for the left end of this map, 1 for the right one.</param>
	public static Point? PierOn(int side)
	{
		var voyage = ModContent.GetInstance<Voyage>();
		Point pier = side < 0 ? voyage.left : voyage.right;
		return pier == Point.Zero ? null : pier;
	}

	/// <summary>The side of the map to which a boat here sails, or 0 where it is no boat of a pier.</summary>
	public static int SideOf(Point boat)
	{
		const int near = 40;
		foreach (int side in new[] { -1, 1 })
		{
			if (SubworldSystem.Current is WideLands && PierOn(side) is Point pier && pier.ToVector2().Distance(boat.ToVector2()) < near)
				return side;
		}
		return 0;
	}

	internal void Build()
	{
		left = Harbor.TryBuild(-1, out Point one) ? one : Point.Zero;
		right = Harbor.TryBuild(1, out Point other) ? other : Point.Zero;
		Mod.Logger.Info($"Lands: piers at {left} and {right}");
	}

	public override void ClearWorld() => (left, right) = (Point.Zero, Point.Zero);

	public override void SaveWorldData(TagCompound tag)
	{
		if (left != Point.Zero || right != Point.Zero)
			(tag["left"], tag["right"]) = (left.ToVector2(), right.ToVector2());
	}

	public override void LoadWorldData(TagCompound tag)
	{
		if (tag.ContainsKey("left"))
			(left, right) = (tag.Get<Vector2>("left").ToPoint(), tag.Get<Vector2>("right").ToPoint());
	}

	public override void NetSend(BinaryWriter writer)
	{
		foreach (int number in new[] { left.X, left.Y, right.X, right.Y })
			writer.Write((short)number);
	}

	public override void NetReceive(BinaryReader reader)
	{
		left = new(reader.ReadInt16(), reader.ReadInt16());
		right = new(reader.ReadInt16(), reader.ReadInt16());
	}
}
