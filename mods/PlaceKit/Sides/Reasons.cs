using PlaceKit.Places;
using Terraria.Localization;

namespace PlaceKit.Sides;

/// <summary>Something that makes two places like each other more or less, see <see cref="Life.Bonds"/>. A new one is one more class; call <c>Bonds.Change&lt;MyReason&gt;(one, other)</c> when it happens.</summary>
public abstract class Reason : PlaceContent
{
	/// <summary>How it is told: "they traded with us".</summary>
	public LocalizedText DisplayName => Text(nameof(DisplayName), PrettyPrintName);

	/// <summary>Points. The bond of two places goes from -100 to 100.</summary>
	public abstract int Change { get; }

	public override void SetStaticDefaults() => _ = DisplayName;
}

public class Traded : Reason
{
	public override int Change => 6;
}

public class PaidBack : Reason
{
	public override int Change => 3;
}

/// <summary>Said once a day while somebody owes money.</summary>
public class InDebt : Reason
{
	public override int Change => -2;
}

public class LostCaravan : Reason
{
	public override int Change => -2;
}

/// <summary>One of them has plenty of what the other one needs for days, and sends nothing.</summary>
public class LeftInNeed : Reason
{
	public override int Change => -4;
}

/// <summary>For each guard who came.</summary>
public class SentHelp : Reason
{
	public override int Change => 6;
}

public class SentNoHelp : Reason
{
	public override int Change => -8;
}

/// <summary>Once a day.</summary>
public class CommonEnemy : Reason
{
	public override int Change => 3;
}

/// <summary>The one who governs picks a quarrel, see <see cref="People.Trait.Quarrels"/>.</summary>
public class BorderQuarrel : Reason
{
	public override int Change => -7;
}

/// <summary>What is left after a war.</summary>
public class MadePeace : Reason
{
	public override int Change => 15;
}
