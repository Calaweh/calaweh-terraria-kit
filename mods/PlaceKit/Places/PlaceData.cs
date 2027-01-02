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

	/// <summary>It is about land or buildings. Then nothing is done for people without a village, see <see cref="Bands.Band"/>.</summary>
	public virtual bool NeedsGround => false;

	private TagCompound newer; // Saved by a newer version of the mod.

	internal TagCompound Write(bool toPlayers = false)
	{
		if (newer != null && !toPlayers)
			return newer;
		var tag = new TagCompound();
		if (toPlayers)
			Send(tag);
		else
			Save(tag);
		return Stamp(tag);
	}

	internal void Read(TagCompound tag)
	{
		if (Renew(tag))
			Load(tag);
		else
			newer = tag;
	}

	/// <summary>What is written into the world file and sent to players. Leave it empty when there is nothing to remember.</summary>
	public virtual void Save(TagCompound tag) { }

	/// <summary>Replaces everything with what <see cref="Save"/> wrote. For what older versions wrote see <see cref="PlaceContent.Upgrade"/>.</summary>
	public virtual void Load(TagCompound tag) { }

	/// <summary>What players are told: usually the same. Leave it empty when only the server needs it.</summary>
	public virtual void Send(TagCompound tag) => Save(tag);

	/// <summary>What everybody is told, however far away they are. Only a few bytes, or the first message to a player gets large.</summary>
	public virtual void SendFar(TagCompound tag) { }

	/// <summary>Replaces what <see cref="SendFar"/> wrote.</summary>
	public virtual void LoadFar(TagCompound tag) { }

	/// <summary>Once per second, only where the world is calculated: in single player or on the server.</summary>
	public virtual void UpdateSecond() { }

	/// <summary>Tells the players who are near about a change.</summary>
	public void Sync() => Packets.SendData(Place, this);

	/// <summary>Tells everybody what <see cref="SendFar"/> writes now.</summary>
	public void SyncFar() => Packets.SendFar(Place, this);

	internal PlaceData For(Place place)
	{
		var data = (PlaceData)Activator.CreateInstance(GetType());
		data.Place = place;
		data.Number = Type;
		return data;
	}
}
