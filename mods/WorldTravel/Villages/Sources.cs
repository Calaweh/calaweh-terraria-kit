using PlaceKit.Life;

namespace WorldTravel.Villages;

// Where the raw goods of the villages come from. How much grows again is written here, once for each.

public class Sea : Renewing { }

public class Driftwood : Renewing { }

public class Reeds : Renewing { }

public class Fields : Renewing
{
	public override int PerDay => 260;
}

public class Hives : Renewing
{
	public override int PerDay => 40;
}

public class Herds : Renewing
{
	public override int PerDay => 40;
	public override int Days => 6;
}

/// <summary>Game, mushrooms and what spiders leave.</summary>
public class Wilds : Renewing
{
	public override int PerDay => 80;
	public override int Days => 5;
}
