using Godot;
using System;
using System.Collections.Generic;

namespace EchoesOfTheRift.Editor;

/// <summary>
/// Deterministic, tileable Android PBR texture generator used only during editor
/// import. It builds small reusable material-family maps, creates mip chains, and
/// compresses them to ASTC (ETC2 fallback) before they are embedded in derived scenes.
/// The original Blender/FBX sources remain immutable.
/// </summary>
public static class EotrProceduralPbrTextureFactory
{
    // LOD0 uses 512px close-field material maps, LOD1 uses 384px, and distant
    // LOD2 retains 256px maps. This spends bandwidth where the camera can resolve it.
    private static readonly Dictionary<string, ProceduralPbrTextureSet> Cache =
        new(StringComparer.Ordinal);

    public sealed record ProceduralPbrTextureSet(
        Texture2D Albedo,
        Texture2D Normal,
        Texture2D Orm,
        string Biome,
        string Family,
        string Compression);

    public static int CachedSetCount => Cache.Count;

    /// <summary>
    /// Releases factory-owned references at the end of editor/headless acceptance.
    /// Materials that still use a texture retain their own resource references.
    /// </summary>
    public static int ClearCachedTextureSets()
    {
        int released = Cache.Count;
        Cache.Clear();
        return released;
    }

    public static ProceduralPbrTextureSet Get(
        string biomeId, string surfaceFamily, int resolution = 512)
    {
        string biome = NormalizeBiome(biomeId);
        string family = NormalizeFamily(surfaceFamily);
        int targetResolution = NormalizeResolution(resolution);
        string key = biome + "/" + family + "/" + targetResolution;
        if (Cache.TryGetValue(key, out ProceduralPbrTextureSet? cached) &&
            GodotObject.IsInstanceValid(cached.Albedo) &&
            GodotObject.IsInstanceValid(cached.Normal) &&
            GodotObject.IsInstanceValid(cached.Orm))
            return cached;

        ProceduralPbrTextureSet generated = Generate(biome, family, targetResolution);
        Cache[key] = generated;
        GD.Print($"[EOTR][PBR_TEXTURES] Generated {biome}/{family}: " +
            $"{targetResolution}x{targetResolution}, ORM(AO=R/Roughness=G/Metallic=B), {generated.Compression}.");
        return generated;
    }

    private static ProceduralPbrTextureSet Generate(string biome, string family, int resolution)
    {
        Image albedoImage = Image.CreateEmpty(resolution, resolution, false, Image.Format.Rgba8);
        Image normalImage = Image.CreateEmpty(resolution, resolution, false, Image.Format.Rgba8);
        Image ormImage = Image.CreateEmpty(resolution, resolution, false, Image.Format.Rgba8);
        try
        {
        var heights = new float[resolution * resolution];
        int seed = StableSeed(biome, family);

        GetSurfaceProfile(family, out float aoBase, out float roughnessBase,
            out float metallicBase, out float heightAmplitude);

        // First pass: deterministic periodic height/detail field. Integer lattice
        // periods make the texture tileable at every edge without visible seams.
        for (int y = 0; y < resolution; y++)
        {
            float v = y / (float)resolution;
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (float)resolution;
                float broad = SurfaceNoise(u, v, family, seed);
                heights[y * resolution + x] = (broad - .5f) * heightAmplitude;
            }
        }

        // Second pass: neutral albedo detail, tangent-space normals, and packed ORM.
        int ultraFineFrequency = Math.Max(96, resolution / 2);
        float normalSlopeScale = 15f * 256f / resolution;
        for (int y = 0; y < resolution; y++)
        {
            int row = y * resolution;
            float v = y / (float)resolution;
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (float)resolution;
                float broad = SurfaceNoise(u, v, family, seed);
                float fine = ValueNoise(u, v, 48, 48, seed + 71);
                float micro = ValueNoise(u, v, 96, 96, seed + 173);
                float ultraFine = ValueNoise(
                    u, v, ultraFineFrequency, ultraFineFrequency, seed + 227);
                float grain = family == "bark"
                    ? ValueNoise(u, v, 12, 64, seed + 251)
                    : family == "metal"
                        ? ValueNoise(u, v, 8, 40, seed + 317)
                        : fine;

                float weave = .5f + .5f *
                    MathF.Sin(u * resolution * .82f) *
                    MathF.Sin(v * resolution * .82f);
                float pattern = family switch
                {
                    "stone" => .66f * broad + .18f * fine + .10f * micro + .06f * ultraFine,
                    "terrain" => .52f * broad + .24f * fine + .15f * micro + .09f * ultraFine,
                    "bark" => .64f * grain + .19f * broad + .11f * micro + .06f * ultraFine,
                    "foliage" => .47f * broad + .26f * fine + .18f * micro + .09f * ultraFine,
                    "metal" => .72f * grain + .20f * micro + .08f * ultraFine,
                    "crystal" => .48f * broad + .31f * fine + .15f * micro + .06f * ultraFine,
                    "skin" => .58f * broad + .25f * fine + .12f * micro + .05f * ultraFine,
                    "cloth" => .43f * broad + .20f * fine + .14f * micro +
                        .10f * ultraFine + .13f * weave,
                    _ => .59f * broad + .23f * fine + .12f * micro + .06f * ultraFine
                };

                float albedo = Mathf.Clamp(.82f + (pattern - .5f) * .52f, .52f, 1.16f);
                float vein = 1f - Mathf.Abs(broad * 2f - 1f);
                if (family == "stone" || family == "crystal")
                    albedo *= 1f - vein * (family == "crystal" ? .11f : .045f);
                if (family == "bark")
                    albedo *= .88f + grain * .21f;
                if (family == "skin")
                    albedo *= .94f + (broad - .5f) * .11f + (micro - .5f) * .045f;
                if (family == "cloth")
                    albedo *= .91f + weave * .13f;

                albedoImage.SetPixel(x, y, new Color(
                    Mathf.Clamp(albedo * (1f + (fine - .5f) * .055f), 0f, 1f),
                    Mathf.Clamp(albedo * (1f + (micro - .5f) * .045f), 0f, 1f),
                    Mathf.Clamp(albedo * (1f - (fine - .5f) * .035f) +
                        (ultraFine - .5f) * .012f, 0f, 1f),
                    1f));

                int left = (x + resolution - 1) % resolution;
                int right = (x + 1) % resolution;
                int up = (y + resolution - 1) % resolution;
                int down = (y + 1) % resolution;
                float dx = heights[row + right] - heights[row + left];
                float dy = heights[down * resolution + x] - heights[up * resolution + x];
                Vector3 tangentNormal = new Vector3(
                    -dx * normalSlopeScale, -dy * normalSlopeScale, 1f).Normalized();
                normalImage.SetPixel(x, y, new Color(
                    tangentNormal.X * .5f + .5f,
                    tangentNormal.Y * .5f + .5f,
                    tangentNormal.Z * .5f + .5f,
                    1f));

                float cavity = Mathf.Clamp(aoBase - Mathf.Max(0f, .5f - broad) * .24f -
                    MathF.Abs(dx + dy) * .75f, .55f, 1f);
                float roughness = Mathf.Clamp(roughnessBase + (fine - .5f) * .16f +
                    (micro - .5f) * .04f + (ultraFine - .5f) * .018f, .06f, 1f);
                float metallic = Mathf.Clamp(metallicBase + (grain - .5f) * .035f, 0f, 1f);
                ormImage.SetPixel(x, y, new Color(cavity, roughness, metallic, 1f));
            }
        }

        string compression = "uncompressed fallback";
        compression = GenerateMipmapsAndCompress(albedoImage, Image.CompressProfile.Compressed);
        string normalCompression = GenerateMipmapsAndCompress(
            normalImage, Image.CompressProfile.MaxQuality, normalMap: true);
        string ormCompression = GenerateMipmapsAndCompress(
            ormImage, Image.CompressProfile.Compressed);

        // Store the already-compressed ASTC/ETC2 payload in a portable texture
        // resource. ImageTexture.CreateFromImage is for CPU-readable pixels and
        // would expand these maps back to RGBA in VRAM. PortableCompressedTexture2D
        // retains the original GPU block format, mip chain and bytes in the scene.
        Texture2D albedoTexture = CreateRuntimeTexture(
            albedoImage, compression, $"EOTR_{biome}_{family}_Albedo", normalMap: false);
        Texture2D normalTexture = CreateRuntimeTexture(
            normalImage, normalCompression, $"EOTR_{biome}_{family}_Normal", normalMap: true);
        Texture2D ormTexture = CreateRuntimeTexture(
            ormImage, ormCompression, $"EOTR_{biome}_{family}_ORM", normalMap: false);

        if (normalCompression != compression || ormCompression != compression)
            compression = $"mixed ({compression}; normal={normalCompression}; orm={ormCompression})";

        return new ProceduralPbrTextureSet(
            albedoTexture, normalTexture, ormTexture, biome, family, compression);
        }
        finally
        {
            // Image is RefCounted. Dispose the three temporary CPU-side images
            // explicitly after their texture payloads have been copied so their
            // managed finalizers cannot race Godot's imported-resource teardown.
            albedoImage.Dispose();
            normalImage.Dispose();
            ormImage.Dispose();
        }
    }

    private static Texture2D CreateRuntimeTexture(
        Image image, string compression, string resourceName, bool normalMap)
    {
        if (compression.StartsWith("ASTC", StringComparison.Ordinal))
        {
            var texture = new PortableCompressedTexture2D { KeepCompressedBuffer = true };
            texture.CreateFromImage(
                image, PortableCompressedTexture2D.CompressionMode.Astc, normalMap);
            texture.ResourceName = resourceName + "_ASTC";
            if (texture.GetCompressionMode() != PortableCompressedTexture2D.CompressionMode.Astc)
                throw new InvalidOperationException($"{resourceName} failed to retain ASTC compression.");
            return texture;
        }

        if (compression.StartsWith("ETC2", StringComparison.Ordinal))
        {
            var texture = new PortableCompressedTexture2D { KeepCompressedBuffer = true };
            texture.CreateFromImage(
                image, PortableCompressedTexture2D.CompressionMode.Etc2, normalMap);
            texture.ResourceName = resourceName + "_ETC2";
            if (texture.GetCompressionMode() != PortableCompressedTexture2D.CompressionMode.Etc2)
                throw new InvalidOperationException($"{resourceName} failed to retain ETC2 compression.");
            return texture;
        }

        if (image.IsCompressed())
            throw new InvalidOperationException(
                $"{resourceName} was compressed but its format was not identified as ASTC or ETC2.");

        ImageTexture rgbaFallback = ImageTexture.CreateFromImage(image);
        rgbaFallback.ResourceName = resourceName + "_RGBA_Fallback";
        return rgbaFallback;
    }

    private static string GenerateMipmapsAndCompress(
        Image image,
        Image.CompressProfile profile,
        bool normalMap = false)
    {
        Error mipmaps = image.GenerateMipmaps();
        if (mipmaps != Error.Ok)
            GD.PushWarning($"[EOTR][PBR_TEXTURES] Mipmap generation failed: {mipmaps}.");

        // ASTC 6x6 for color/ORM balance; ASTC 4x4 for tangent normals.
        Error compressed = image.CompressFromChannels(
            Image.CompressMode.Astc, Image.UsedChannels.Rgba, profile);
        if (compressed == Error.Ok)
            return normalMap ? "ASTC-4x4 normal" :
                profile == Image.CompressProfile.Compressed ? "ASTC-6x6" : "ASTC-4x4";

        // ETC2 is the required GLES/Vulkan-compatible fallback for Android GPUs.
        Error fallback = image.CompressFromChannels(
            Image.CompressMode.Etc2, Image.UsedChannels.Rgba);
        if (fallback == Error.Ok)
            return "ETC2 fallback";

        GD.PushWarning($"[EOTR][PBR_TEXTURES] ASTC/ETC2 compression unavailable ({compressed}/{fallback}); retaining mipmapped RGBA.");
        return "RGBA fallback";
    }

    private static float SurfaceNoise(float u, float v, string family, int seed)
    {
        if (family == "bark")
        {
            return .62f * ValueNoise(u, v, 5, 24, seed) +
                .26f * ValueNoise(u, v, 11, 48, seed + 11) +
                .12f * ValueNoise(u, v, 23, 96, seed + 29);
        }

        if (family == "metal")
        {
            return .66f * ValueNoise(u, v, 7, 35, seed) +
                .34f * ValueNoise(u, v, 29, 101, seed + 41);
        }

        if (family == "crystal")
        {
            return .54f * ValueNoise(u, v, 7, 7, seed) +
                .29f * ValueNoise(u, v, 21, 21, seed + 53) +
                .17f * ValueNoise(u, v, 47, 47, seed + 97);
        }

        if (family == "skin")
        {
            return .62f * ValueNoise(u, v, 5, 5, seed) +
                .25f * ValueNoise(u, v, 28, 28, seed + 61) +
                .13f * ValueNoise(u, v, 84, 84, seed + 109);
        }

        if (family == "cloth")
        {
            return .46f * ValueNoise(u, v, 8, 64, seed) +
                .31f * ValueNoise(u, v, 22, 144, seed + 83) +
                .23f * ValueNoise(u, v, 58, 224, seed + 137);
        }

        return .56f * ValueNoise(u, v, 4, 4, seed) +
            .27f * ValueNoise(u, v, 12, 12, seed + 17) +
            .17f * ValueNoise(u, v, 32, 32, seed + 43);
    }

    private static float ValueNoise(float u, float v, int frequencyX, int frequencyY, int seed)
    {
        float x = u * frequencyX;
        float y = v * frequencyY;
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        int x1 = (x0 + 1) % frequencyX;
        int y1 = (y0 + 1) % frequencyY;
        float fx = x - x0;
        float fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        float a = Hash(x0, y0, seed);
        float b = Hash(x1, y0, seed);
        float c = Hash(x0, y1, seed);
        float d = Hash(x1, y1, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint value = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            value = (value ^ (value >> 13)) * 1274126177;
            value ^= value >> 16;
            return (value & 0x00FFFFFFu) / 16777215f;
        }
    }

    private static int StableSeed(string biome, string family)
    {
        unchecked
        {
            int value = 0x2D2816;
            foreach (char character in biome + "/" + family)
                value = value * 31 + character;
            return value;
        }
    }

    private static void GetSurfaceProfile(string family,
        out float ao, out float roughness, out float metallic, out float height)
    {
        (ao, roughness, metallic, height) = family switch
        {
            "terrain" => (.83f, .91f, .01f, .15f),
            "stone" => (.86f, .84f, .015f, .19f),
            "bark" => (.79f, .93f, .005f, .22f),
            "foliage" => (.77f, .82f, 0f, .10f),
            "metal" => (.93f, .34f, .78f, .035f),
            "crystal" => (.89f, .22f, .17f, .12f),
            "skin" => (.91f, .72f, .015f, .035f),
            "cloth" => (.85f, .88f, .01f, .075f),
            _ => (.84f, .82f, .02f, .15f)
        };
    }

    private static int NormalizeResolution(int requested) =>
        requested switch
        {
            <= 256 => 256,
            <= 384 => 384,
            _ => 512
        };

    private static string NormalizeBiome(string value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "ember_scar" or "frostveil" or "drowned_mire" or "hollow_citadel" => value.Trim().ToLowerInvariant(),
            _ => "verdant_reach"
        };

    private static string NormalizeFamily(string value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "terrain" or "stone" or "bark" or "foliage" or "metal" or "crystal" or
                "skin" or "cloth" => value.Trim().ToLowerInvariant(),
            _ => "stone"
        };
}
