namespace PlaceKit.Places;

/// <summary>Says which place is meant, also when it lies in another map.</summary>
/// <param name="Key"><see cref="Place.Key"/>.</param>
/// <param name="Map">Name of the map, or empty for the main world. See <see cref="Atlas.Map"/>.</param>
public readonly record struct Address(string Key, string Map = "")
{
	private const char Separator = '@';

	/// <summary>Null when it lies in another map.</summary>
	public Place Place => Map == Atlas.Map ? Atlas.Find(Key) : null;

	/// <summary>For saving. <see cref="Parse"/> reads it again.</summary>
	public override string ToString() => Map == "" ? Key : Key + Separator + Map;

	public static Address Parse(string text)
	{
		int at = text.LastIndexOf(Separator);
		return at < 0 ? new Address(text) : new Address(text[..at], text[(at + 1)..]);
	}
}
