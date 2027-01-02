using System;
using Terraria;
using Terraria.ModLoader;

namespace BiomeKit.Looks;

/// <summary>A background above ground from pictures that the game already has.</summary>
[Autoload(false)]
internal sealed class SurfaceBackdrop(string name, int far, int middle, int near) : ModSurfaceBackgroundStyle
{
	public override string Name => name;

	public override void ModifyFarFades(float[] fades, float transitionSpeed)
	{
		for (int i = 0; i < fades.Length; i++)
			fades[i] = Math.Clamp(fades[i] + (i == Slot ? transitionSpeed : -transitionSpeed), 0, 1);
	}

	public override int ChooseFarTexture() => Ready(far);
	public override int ChooseMiddleTexture() => Ready(middle);
	public override int ChooseCloseTexture(ref float scale, ref double parallax, ref float a, ref float b) => Ready(near);

	/// <summary>The game only reads its pictures when somebody needs them.</summary>
	internal static int Ready(int picture)
	{
		if (picture >= 0 && !Main.dedServ)
			Main.instance.LoadBackground(picture);
		return picture;
	}
}

/// <summary>The same below ground.</summary>
[Autoload(false)]
internal sealed class UndergroundBackdrop(string name, int[] pictures) : ModUndergroundBackgroundStyle
{
	public override string Name => name;

	public override void FillTextureArray(int[] textureSlots)
	{
		for (int i = 0; i < textureSlots.Length && i < pictures.Length; i++)
			textureSlots[i] = SurfaceBackdrop.Ready(pictures[i]);
	}
}
