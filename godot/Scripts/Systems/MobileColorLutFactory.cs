using Godot;
using EchoesOfTheRift.Core;

namespace EchoesOfTheRift.Systems;

/// <summary>
/// Creates a small region-specific 3D color lookup texture for Environment
/// post-tonemap grading. A 16^3 RGB LUT uses only 12 KiB of texel payload.
/// This is a technical baseline grade; final art-directed LUT review remains required.
/// </summary>
public static class MobileColorLutFactory
{
    private const int LutSize = 16;

    public static ImageTexture3D CreateForRegion(string regionId)
    {
        (Color tint, float saturation, float contrast) = GetGrade(regionId);
        var slices = new Godot.Collections.Array<Image>();

        for (int blueIndex = 0; blueIndex < LutSize; blueIndex++)
        {
            var image = Image.CreateEmpty(LutSize, LutSize, false, Image.Format.Rgb8);
            float blue = blueIndex / (float)(LutSize - 1);

            for (int greenIndex = 0; greenIndex < LutSize; greenIndex++)
            {
                float green = greenIndex / (float)(LutSize - 1);

                for (int redIndex = 0; redIndex < LutSize; redIndex++)
                {
                    float red = redIndex / (float)(LutSize - 1);
                    float luminance = red * .2126f + green * .7152f + blue * .0722f;

                    float gradedRed = ApplyChannel(red, luminance, saturation, contrast, tint.R);
                    float gradedGreen = ApplyChannel(green, luminance, saturation, contrast, tint.G);
                    float gradedBlue = ApplyChannel(blue, luminance, saturation, contrast, tint.B);

                    image.SetPixel(redIndex, greenIndex,
                        new Color(gradedRed, gradedGreen, gradedBlue, 1f));
                }
            }

            slices.Add(image);
        }

        var lut = new ImageTexture3D();
        Error result = lut.Create(
            Image.Format.Rgb8, LutSize, LutSize, LutSize, false, slices);
        if (result != Error.Ok)
            throw new InvalidOperationException(
                $"Could not create the Android mobile color LUT for '{regionId}': {result}.");

        lut.ResourceName = $"EOTR_{GameCatalog.NormalizeRegionId(regionId)}_MobileLUT_16";
        return lut;
    }

    private static float ApplyChannel(
        float channel,
        float luminance,
        float saturation,
        float contrast,
        float tint)
    {
        float saturated = luminance + (channel - luminance) * saturation;
        float contrasted = (saturated - .5f) * contrast + .5f;
        return Math.Clamp(contrasted * tint, 0f, 1f);
    }

    private static (Color tint, float saturation, float contrast) GetGrade(string regionId) =>
        GameCatalog.NormalizeRegionId(regionId) switch
        {
            "verdant_reach" => (new Color(1.015f, 1.025f, .985f), 1.035f, 1.025f),
            "ember_scar" => (new Color(1.045f, .985f, .91f), 1.045f, 1.035f),
            "frostveil" => (new Color(.945f, .99f, 1.055f), .955f, 1.02f),
            "drowned_mire" => (new Color(.955f, 1.035f, .955f), .965f, 1.025f),
            "hollow_citadel" => (new Color(.94f, .945f, 1.065f), 1.0f, 1.045f),
            _ => (Colors.White, 1.0f, 1.0f)
        };
}
