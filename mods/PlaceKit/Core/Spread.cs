using System;
using System.Collections.Generic;
using System.Linq;

namespace PlaceKit.Core;

/// <summary>Somewhere a settlement could be.</summary>
/// <param name="Kind">For example the kind of land.</param>
/// <param name="Score">From 0 to 1: how good it is to build there.</param>
public readonly record struct Site<T>(T What, int Middle, string Kind, float Score);

/// <summary>Chooses sites so that they are spread evenly over the whole width, and no kind of land is left out.</summary>
public static class Spread
{
	private const float OfNewKind = 1.5f; // More than the best score, so that a new kind always comes before a better place.

	/// <param name="left">Columns between which they are spread.</param>
	/// <param name="count">So many equal pieces, and one site in each when there is any.</param>
	/// <param name="room">Never closer than this, and never closer than half of a piece.</param>
	/// <param name="before">The kinds of all sites that were chosen elsewhere in the same world. Others come first.</param>
	public static List<Site<T>> Choose<T>(IReadOnlyCollection<Site<T>> sites, int left, int right, int count, int room = 0, IReadOnlyCollection<string> before = null)
	{
		float step = (right - left) / (float)count;
		int apart = Math.Max(room, (int)(step / 2));
		var chosen = new List<Site<T>>();
		var good = sites.Where(site => site.Score > 0 && site.Middle >= left && site.Middle < right).ToList();
		int PieceOf(Site<T> site) => (int)((site.Middle - left) / step);
		bool IsFree(Site<T> site) => chosen.All(other => Math.Abs(other.Middle - site.Middle) >= apart && PieceOf(other) != PieceOf(site));
		int CountOf(string kind) => chosen.Count(other => other.Kind == kind) + (before?.Count(other => other == kind) ?? 0);
		// Close to the middle of its piece, so that the neighbours find a place too.
		float Fits(Site<T> site) => site.Score - Math.Abs((site.Middle - left) / step - PieceOf(site) - 0.5f) + OfNewKind / (1 + CountOf(site.Kind));

		// The kinds of which there are few choices take theirs first.
		foreach (var kind in good.GroupBy(site => site.Kind).Where(kind => CountOf(kind.Key) == 0).OrderBy(kind => kind.Count()))
		{
			var free = kind.Where(IsFree).ToList();
			if (free.Count > 0)
				chosen.Add(free.MaxBy(Fits));
		}
		foreach (var piece in good.GroupBy(PieceOf).OrderBy(piece => piece.Count()).ToList())
		{
			var free = piece.Where(IsFree).ToList();
			if (free.Count > 0)
				chosen.Add(free.MaxBy(Fits));
		}
		return chosen.OrderBy(site => site.Middle).ToList();
	}
}
