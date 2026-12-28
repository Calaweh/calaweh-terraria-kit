using System.Linq;
using PlaceKit.Life;
using PlaceKit.People;
using PlaceKit.Places;

namespace WorldTravel.Lands;

/// <summary>People who do what their land is good for bring home more.</summary>
public class Focus : GlobalPlace
{
	private const float More = 1.5f;

	public override float Yield(Place place, Persona who, Product product) => LandVillage.All.Any(land => place.Is(land.Tag) && land.Focus.Contains(who.Job)) ? More : 1;
}
