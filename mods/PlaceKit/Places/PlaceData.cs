using System;
using Terraria.ModLoader.IO;

namespace PlaceKit.Places;

/// <summary>
/// Something more that every place knows. A place makes one object of each class when it is asked for it with <see cref="Place.Get"/>.
/// It is saved with the world and known to all players. The layers above places are built with this too.
/// </summary>
public abstract class PlaceData : PlaceContent
{
	public Place Place { get; private set; }

	/// <summary><see cref="PlaceContent.Type"/> of the object that was registered. The objects of the places are copies.</summary>
	internal int Number { get; private set; }

	/// <summary>What is written into the world file and sent to players. Leave it empty when there is nothing to remember.</summary>
	public virtual void Save(TagCompound tag) { }

	/// <summary>Replaces everything with what <see cref="Save"/> wrote.</summary>
	public virtual void Load(TagCompound tag) { }

	/// <summary>What players are told: usually the same. Leave it empty when only the server needs it.</summary>
	public virtual void Send(TagCompound tag) => Save(tag);

	/// <summary>Once per second, only where the world is calculated: in single player or on the server.</summary>
	public virtual void UpdateSecond() { }

	/// <summary>Tells the players about a change.</summary>
	public void Sync() => Packets.SendData(Place, this);

	internal PlaceData For(Place place)
	{
		var data = (PlaceData)Activator.CreateInstance(GetType());
		data.Place = place;
		data.Number = Type;
		return data;
	}
}
