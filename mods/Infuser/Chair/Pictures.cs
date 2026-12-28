using System.Collections.Generic;
using Infuser.Medicine;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Infuser.Chair;

/// <summary>The pictures of the chair in the colours of a drug. In the files, medicine has the colours (255, 0, 40 * n) and the same at 55 %.</summary>
public class Pictures : ModSystem
{
	private const int Step = 40, Red = 255;
	private const float Dim = 0.55f;

	private static readonly Dictionary<(string Name, int Grade, Drug Drug), Texture2D> made = new();

	/// <summary>Only while drawing. The first call for a drug takes a few milliseconds.</summary>
	public static Texture2D Get(string name, int grade, Drug drug)
	{
		if (!made.TryGetValue((name, grade, drug), out Texture2D picture))
			made[(name, grade, drug)] = picture = Make(ModContent.Request<Texture2D>($"Infuser/Art/{name}{grade}", AssetRequestMode.ImmediateLoad).Value, drug.Colors);
		return picture;
	}

	private static Texture2D Make(Texture2D file, Color[] colors)
	{
		var pixels = new Color[file.Width * file.Height];
		file.GetData(pixels);
		for (int i = 0; i < pixels.Length; i++)
		{
			Color pixel = pixels[i];
			if (pixel.G != 0 || pixel.A != 255)
				continue;
			for (int n = 0; n < colors.Length; n++)
			{
				if (pixel.R == Red && pixel.B == Step * n)
					pixels[i] = colors[n];
				else if (pixel.R == (int)(Red * Dim) && pixel.B == (int)(Step * n * Dim))
					pixels[i] = new Color((int)(colors[n].R * Dim), (int)(colors[n].G * Dim), (int)(colors[n].B * Dim));
			}
		}
		var picture = new Texture2D(Main.graphics.GraphicsDevice, file.Width, file.Height);
		picture.SetData(pixels);
		return picture;
	}

	internal static void Forget()
	{
		Texture2D[] old = new Texture2D[made.Count];
		made.Values.CopyTo(old, 0);
		made.Clear();
		if (old.Length > 0)
			Main.QueueMainThreadAction(() =>
			{
				foreach (Texture2D picture in old)
					picture.Dispose();
			});
	}

	public override void OnWorldUnload() => Forget();

	public override void Unload() => Forget();
}
