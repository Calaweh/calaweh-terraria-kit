using Terraria;

namespace PlaceKit.Places;

/// <summary>Hears what happens at all places. There is one object for all of them.</summary>
public abstract class GlobalPlace : PlaceContent
{
	/// <summary>On all computers, also for every place when a world is loaded.</summary>
	public virtual void OnAdded(Place place) { }

	/// <inheritdoc cref="OnAdded"/>
	public virtual void OnRemoved(Place place) { }

	/// <summary>On all computers.</summary>
	public virtual void OnStateChanged(Place place, PlaceState before) { }

	/// <summary>On all computers, when a player comes in. Places inside each other count as different ones.</summary>
	public virtual void OnEntered(Place place, Player player) { }

	/// <inheritdoc cref="OnEntered"/>
	public virtual void OnLeft(Place place, Player player) { }

	/// <summary>A place has got its first storehouse. Whoever made the place can put something into it.</summary>
	public virtual void OnFirstStorehouse(Place place, Orders.Storehouse store) { }

	/// <summary>Draws something behind a resident of any place, such as what they push. Only on computers with a screen.</summary>
	public virtual void DrawBehind(People.Resident who, Microsoft.Xna.Framework.Graphics.SpriteBatch batch, Microsoft.Xna.Framework.Vector2 screen) { }

	/// <summary>How much more somebody makes than usual, for example because the land is good for it. 1 is normal.</summary>
	public virtual float Yield(Place place, People.Persona who, Life.Product product) => 1;

	/// <summary>On all computers, when something begins or ends in the whole world. Also told when a world is loaded in the middle of it.</summary>
	public virtual void OnWorldEvent(Place place, Events.WorldEvent what, bool begins) { }

	/// <summary>How much more or less a player pays the people here for their work. 1 is normal. Must be the same on all computers.</summary>
	public virtual float Price(Place place, Player player) => 1;

	/// <summary>Whether players who have seen it find it on their map. One no is enough.</summary>
	public virtual bool IsOnMap(Place place) => true;

	/// <summary>Its picture on the map, or null for a flag. The first answer is used.</summary>
	public virtual ReLogic.Content.Asset<Microsoft.Xna.Framework.Graphics.Texture2D> MapIcon(Place place) => null;

	/// <summary>Once per second, only where the world is calculated.</summary>
	public virtual void UpdateSecond(Place place) { }
}

/// <summary>A place that code puts into a world, for example into one that another part of the mod built.</summary>
public abstract class WorldPlace : PlaceContent
{
	/// <summary>Asked when a world has been loaded and does not have this place yet.</summary>
	/// <returns>Null when this world does not get it.</returns>
	public abstract Place Create();

	/// <summary>Start of the key for <see cref="Create"/>.</summary>
	protected string Key => FullName;
}
