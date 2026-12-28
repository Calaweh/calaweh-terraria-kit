using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader.Config;

namespace PlaceKit;

/// <summary>The name that a setting had in an older version. <see cref="Factor"/> is for a new unit, such as 60 when hours became minutes.</summary>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class FormerSettingAttribute(string name) : Attribute
{
	public string Name => name;
	public double Factor { get; init; } = 1;
}

/// <summary>
/// The rules of a mod, which the server decides. Old files go on working: renamed settings are found again, and numbers out of range become the nearest one that is allowed.
/// </summary>
public abstract class Settings : ModConfig
{
	[JsonExtensionData(WriteData = false)]
	private IDictionary<string, JToken> unknown;

	public override ConfigScope Mode => ConfigScope.ServerSide;

	[OnDeserialized]
	internal void Repair(StreamingContext context)
	{
		foreach (FieldInfo field in GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
		{
			foreach (FormerSettingAttribute former in field.GetCustomAttributes<FormerSettingAttribute>())
			{
				if (unknown != null && unknown.TryGetValue(former.Name, out JToken value))
					field.SetValue(this, former.Factor == 1 ? value.ToObject(field.FieldType) : Convert.ChangeType((double)value * former.Factor, field.FieldType));
			}
			if (field.GetCustomAttribute<RangeAttribute>() is { Min: IComparable least, Max: IComparable most } && field.GetValue(this) is IComparable now && now.GetType() == least.GetType())
				field.SetValue(this, now.CompareTo(least) < 0 ? least : now.CompareTo(most) > 0 ? most : now);
		}
		unknown = null;
	}

	public override bool AcceptClientChanges(ModConfig pendingConfig, int whoAmI, ref NetworkText message)
	{
		if (NetMessage.DoesPlayerSlotCountAsAHost(whoAmI))
			return true;
		message = NetworkText.FromKey("Mods.PlaceKit.OnlyHost");
		return false;
	}
}
