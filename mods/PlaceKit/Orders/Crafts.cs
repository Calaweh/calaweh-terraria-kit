using System;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace PlaceKit.Orders;

/// <summary>What is made of what. Everything comes from the recipes and items of the game and of all mods.</summary>
public sealed class Crafts : ModSystem
{
	private const int Deepest = 4;

	private static Dictionary<int, List<Recipe>> recipes;
	private static Dictionary<(int, int), int> tiles;
	private static Dictionary<int, int> walls;

	/// <summary>The item that puts this block or furniture into the world, or 0.</summary>
	public static int ItemOfTile(int type, int style)
	{
		if (tiles == null)
			FindItems();
		return tiles.TryGetValue((type, style), out int item) || tiles.TryGetValue((type, 0), out item) || tiles.TryGetValue((type, -1), out item) ? item : 0;
	}

	public static int ItemOfWall(int type)
	{
		if (walls == null)
			FindItems();
		return walls.GetValueOrDefault(type);
	}

	private static void FindItems()
	{
		(tiles, walls) = (new(), new());
		foreach ((int type, Item item) in ContentSamples.ItemsByType.OrderBy(pair => pair.Key))
		{
			if (ItemID.Sets.Deprecated[type])
				continue;
			if (item.createTile >= TileID.Dirt)
				tiles.TryAdd((item.createTile, item.placeStyle), item.tileWand >= 0 ? item.tileWand : type); // A wand is a tool. What it uses up is the material, such as wood for leaves.
			if (item.createWall > 0)
				walls.TryAdd(item.createWall, type);
		}
	}

	/// <summary>Whether one can be used instead of the other, such as two kinds of wood.</summary>
	public static bool AreAlike(int one, int other) => one == other || RecipeGroup.recipeGroups.TryGetValue(RecipeGroupID.Wood, out RecipeGroup wood) && wood.ValidItems.Contains(one) && wood.ValidItems.Contains(other);

	/// <summary>Finds out what has to be used up to get some of this item. Nothing is taken yet.</summary>
	/// <param name="stock">How many there are of each item.</param>
	/// <returns>The items to take, or null when something is missing.</returns>
	public static Dictionary<int, int> Plan(int type, int count, IReadOnlyDictionary<int, int> stock)
	{
		var left = new Dictionary<int, int>(stock);
		if (!Use(type, count, left, new HashSet<int>(), 0))
			return null;
		var used = new Dictionary<int, int>();
		foreach ((int item, int before) in stock)
		{
			if (before > left[item])
				used[item] = before - left[item];
		}
		return used;
	}

	private static bool Use(int type, int count, Dictionary<int, int> left, HashSet<int> making, int depth, Recipe recipeOfThis = null)
	{
		foreach (int other in left.Keys.Where(other => other == type || AreAlike(other, type) || IsAccepted(recipeOfThis, type, other)).OrderBy(other => other != type).ToList())
		{
			int less = Math.Min(count, left[other]);
			left[other] -= less;
			count -= less;
		}
		if (count == 0)
			return true;
		if (depth >= Deepest || !making.Add(type))
			return false;
		recipes ??= Main.recipe.Take(Recipe.numRecipes).Where(recipe => !recipe.Disabled && recipe.Conditions.Count == 0 && !recipe.createItem.IsAir).GroupBy(recipe => recipe.createItem.type).ToDictionary(group => group.Key, group => group.ToList());
		foreach (Recipe recipe in recipes.GetValueOrDefault(type) ?? new())
		{
			var attempt = new Dictionary<int, int>(left);
			int times = (count + recipe.createItem.stack - 1) / recipe.createItem.stack;
			if (!recipe.requiredItem.All(item => Use(item.type, item.stack * times, attempt, making, depth + 1, recipe)))
				continue;
			foreach ((int item, int now) in attempt)
				left[item] = now;
			making.Remove(type);
			return true;
		}
		making.Remove(type);
		return false;
	}

	private static bool IsAccepted(Recipe recipe, int wanted, int offered)
		=> recipe != null && recipe.acceptedGroups.Any(id => RecipeGroup.recipeGroups.TryGetValue(id, out RecipeGroup group) && group.ValidItems.Contains(wanted) && group.ValidItems.Contains(offered));

	public override void Unload() => (recipes, tiles, walls) = (null, null, null);
}
