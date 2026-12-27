using Terraria.Localization;

namespace PlaceKit.Places;

/// <summary>What is going on at a place. There is one object for all places. Residents and events only look at these properties.</summary>
public abstract class PlaceState : PlaceContent
{
	public virtual LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>People hide or defend themselves.</summary>
	public virtual bool IsDangerous => false;

	/// <summary>People do what they always do at this time of the day.</summary>
	public virtual bool IsNormal => false;

	/// <summary>Seconds until <see cref="Next"/> begins. 0 stays until somebody changes it.</summary>
	public virtual int Seconds => 0;

	public virtual PlaceState Next => Terraria.ModLoader.ModContent.GetInstance<Calm>();

	public override void SetStaticDefaults() => _ = DisplayName; // Puts the text into the language files.
}

public class Calm : PlaceState
{
	public override bool IsNormal => true;
}

/// <summary>Something is wrong, but nobody was hurt yet.</summary>
public class Alert : PlaceState
{
	public override bool IsDangerous => true;
	public override int Seconds => 30;
}

public class Attacked : PlaceState
{
	public override bool IsDangerous => true;
}

/// <summary>Somebody else is in charge.</summary>
public class Occupied : PlaceState { }

public class Rebuilding : PlaceState
{
	public override int Seconds => 12 * 60; // Half a day.
}
