using PlaceKit.Places;
using Terraria.Localization;

namespace PlaceKit.Law;

/// <summary>
/// Something that a player does and that makes a place like them more or less, see <see cref="Life.Favour"/>.
/// A new one is one more class; call <c>place.Get&lt;Favour&gt;().Do&lt;MyDeed&gt;(player)</c> when it happens. Nothing changes the number without a deed, so its history can always be told.
/// </summary>
public abstract class Deed : PlaceContent
{
	/// <summary>How it is told: "broke our buildings".</summary>
	public LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Points for doing it once. The number goes from -100 to 100.</summary>
	public abstract float Change { get; }

	/// <summary>No more points than this in one day, in either direction. 0 for no limit.</summary>
	public virtual int MostPerDay => 0;

	public override void SetStaticDefaults() => _ = DisplayName;
}

/// <summary>For whoever changes the number without saying why.</summary>
public class Unnamed : Deed
{
	public override float Change => 1;
}

/// <summary>Finished work that they were paid for.</summary>
public class GaveWork : Deed
{
	public override float Change => 1;
}

public class GaveGift : Deed
{
	public override float Change => 1;
}

public class PushedTooHard : Deed
{
	public override float Change => -2;
}

public class BroughtGoods : Deed
{
	public override float Change => 1;
}

public class StoleGoods : Deed
{
	public override float Change => -1;
}

public class GuardedCaravan : Deed
{
	public override float Change => 5;
}

public class BroughtPeace : Deed
{
	public override float Change => 10;
}

/// <summary>One part of a building. Natural ground and what the player has put there do not count.</summary>
public class BrokeBuilding : Deed
{
	public override float Change => -1f / PlaceKitConfig.Rules.PartsPerPoint;
}

/// <summary>Declared war on them.</summary>
public class AttackedUs : Deed
{
	public override float Change => -10;
}

public class Apologized : Deed
{
	public override float Change => 1;
}

/// <summary>Took what an official had for them.</summary>
public class TookPunishment : Deed
{
	public override float Change => 1;
}

public class FledPunishment : Deed
{
	public override float Change => -8;
}

/// <summary>Nothing new for a day: what was bad slowly fades.</summary>
public class TimePassed : Deed
{
	public override float Change => PlaceKitConfig.Rules.ForgivenPerDay;
}
