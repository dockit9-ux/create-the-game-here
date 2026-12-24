using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Editor;

namespace EchoesOfTheRift.World;

/// <summary>
/// Builds mobile-sized, persistent pocket interiors for the authored Cave,
/// Dungeon and Secret POIs. They use real static collision, region-specific
/// tiled PBR surfaces, multiple chambers, a return portal and a recoverable
/// treasure cache. Interior roots are child scenes of the active WorldBuilder;
/// their world transforms are deterministic so the offline position save works.
/// </summary>
public static class RegionalInteriorComposer
{
    private const string InteriorGroup = "regional_interiors";
    private const string LocationMeta = "regional_interior_location_id";
    private const string InteriorShaderPath = "res://shaders/eotr_interior_surface_mobile.gdshader";

    private static Shader? _surfaceShader;
    private static readonly Dictionary<string, Texture2D> BakedInteriorLightMapCache =
        new(StringComparer.Ordinal);

    public static int CachedBakedInteriorLightMapCount => BakedInteriorLightMapCache.Count;

    private static readonly Color[] RegionAccents =
    [
        new Color(.27f, .94f, .54f),
        new Color(1f, .34f, .10f),
        new Color(.36f, .75f, 1f),
        new Color(.34f, .92f, .62f),
        new Color(.74f, .34f, 1f)
    ];

    public static bool TryCompose(
        Node3D regionRoot,
        RegionDefinition region,
        out int createdCount,
        out string failure)
    {
        createdCount = 0;
        failure = "";

        if (regionRoot is null || !GodotObject.IsInstanceValid(regionRoot) ||
            !regionRoot.IsInsideTree())
        {
            failure = "Regional interiors require an active region root.";
            return false;
        }

        if (!RegionalInteriorCatalog.Validate(out string[] issues))
        {
            failure = "Regional interior catalogue is incomplete: " +
                string.Join("; ", issues);
            return false;
        }

        _surfaceShader ??= GD.Load<Shader>(InteriorShaderPath);
        if (_surfaceShader is null)
        {
            failure = "The Android interior PBR surface shader is missing.";
            return false;
        }

        RegionalInteriorDefinition[] definitions =
            RegionalInteriorCatalog.ForRegion(region.Id).ToArray();
        if (definitions.Length < 2)
        {
            failure = $"Region '{region.Id}' has fewer than two enterable interiors.";
            return false;
        }

        var createdRoots = new List<Node3D>(definitions.Length);
        foreach (RegionalInteriorDefinition definition in definitions)
        {
            MapLocationDefinition? location = GameCatalog.MapLocations.FirstOrDefault(item =>
                item.Id == definition.LocationId && item.RegionId == definition.RegionId);
            if (location is null)
                return Fail(
                    $"Interior '{definition.Id}' has no authored exterior map location.",
                    createdRoots, out createdCount, out failure);

            var interior = new Node3D
            {
                Name = "Interior_" + definition.LocationId.Replace('.', '_'),
                Position = definition.Origin
            };
            interior.AddToGroup(InteriorGroup);
            interior.SetMeta(LocationMeta, definition.LocationId);
            regionRoot.AddChild(interior);
            createdRoots.Add(interior);

            if (!BuildInteriorGeometry(interior, definition))
                return Fail(
                    $"Interior '{definition.Id}' could not build its static architecture.",
                    createdRoots, out createdCount, out failure);

            BuildReturnPortal(interior, regionRoot, location, definition);
            BuildInteriorTreasure(interior, definition);

            var navigationBuilder = new RegionalNavigationBuilder
            {
                Name = "InteriorNavigation_" + definition.LocationId.Replace('.', '_')
            };
            navigationBuilder.AddToGroup("regional_interior_navigation_builders");
            navigationBuilder.Configure(interior, definition.RegionId);
            interior.AddChild(navigationBuilder);

            if (!interior.IsInsideTree() ||
                interior.GetNodeOrNull<StaticBody3D>("ArchitectureCollision") is null ||
                interior.GetNodeOrNull<WorldInteractable>("InteriorReturnPortal") is null)
                return Fail(
                    $"Interior '{definition.Id}' did not register its floor, collision and return portal.",
                    createdRoots, out createdCount, out failure);

            createdCount++;
        }

        GD.Print(
            $"[EOTR][INTERIORS] Region '{region.Id}' composed {createdCount} " +
            "enterable cave, dungeon and secret interiors with mobile PBR and static collision.");
        return true;
    }

    /// <summary>Clear only the process-local shader handle after all owning scenes are gone.</summary>
    public static void ClearRuntimeShaderCache()
    {
        _surfaceShader = null;
        BakedInteriorLightMapCache.Clear();
    }

    public static Node3D? FindInterior(Node3D regionRoot, string locationId)
    {
        foreach (Node child in regionRoot.GetChildren())
        {
            if (child is Node3D interior &&
                interior.IsInGroup(InteriorGroup) &&
                interior.HasMeta(LocationMeta) &&
                string.Equals(
                    interior.GetMeta(LocationMeta).AsString(),
                    locationId,
                    StringComparison.Ordinal))
                return interior;
        }

        return null;
    }

    private static bool BuildInteriorGeometry(
        Node3D root,
        RegionalInteriorDefinition definition)
    {
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet stoneTextures =
            EotrProceduralPbrTextureFactory.Get(definition.RegionId, "stone", 256);
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet crystalTextures =
            EotrProceduralPbrTextureFactory.Get(definition.RegionId, "crystal", 256);
        Color accent = ResolveAccent(definition.RegionId);
        Vector3 interiorWorldOrigin = root.GlobalPosition;

        var architectureCollision = new StaticBody3D
        {
            Name = "ArchitectureCollision",
            CollisionLayer = 1,
            CollisionMask = 1
        };
        root.AddChild(architectureCollision);

        // Every fixed chamber gets a small, region-tinted static illumination map.
        // The maps are generated once, cached by room bounds, and sampled in the
        // mobile surface shader using interior-local world coordinates.
        for (int chamber = 0; chamber < definition.ChamberCount; chamber++)
        {
            float centerZ = -chamber * 17f;
            Vector4 chamberBounds = new(-7f, centerZ - 6f, 1f / 14f, 1f / 12f);
            Texture2D bakedMap = GetBakedInteriorLightMap(
                definition.RegionId, centerZ, chamberBounds, accent);
            ShaderMaterial stone = CreateSurfaceMaterial(
                stoneTextures, new Color(.73f, .76f, .78f), 2.6f,
                bakedMap, interiorWorldOrigin, chamberBounds, .78f);
            ShaderMaterial darkStone = CreateSurfaceMaterial(
                stoneTextures, new Color(.36f, .40f, .43f), 3.4f,
                bakedMap, interiorWorldOrigin, chamberBounds, .86f);
            ShaderMaterial crystal = CreateSurfaceMaterial(
                crystalTextures, accent.Lightened(.52f), 1.9f,
                bakedMap, interiorWorldOrigin, chamberBounds, .54f);
            ShaderMaterial trim = CreateSurfaceMaterial(
                stoneTextures, accent.Darkened(.24f), 1.8f,
                bakedMap, interiorWorldOrigin, chamberBounds, .82f,
                accent, .12f);

            BuildChamberShell(
                root, architectureCollision, definition, chamber, centerZ,
                stone, darkStone);
            BuildChamberDecoration(
                root, definition, chamber, centerZ, crystal, trim, accent);
        }

        for (int corridor = 0; corridor < definition.ChamberCount - 1; corridor++)
        {
            float centerZ = -corridor * 17f - 8.5f;
            Vector4 corridorBounds = new(-2.4f, centerZ - 2.5f, 1f / 4.8f, 1f / 5f);
            Texture2D bakedMap = GetBakedInteriorLightMap(
                definition.RegionId, centerZ, corridorBounds, accent);
            ShaderMaterial passageStone = CreateSurfaceMaterial(
                stoneTextures, new Color(.70f, .73f, .76f), 2.8f,
                bakedMap, interiorWorldOrigin, corridorBounds, .80f);
            ShaderMaterial passageDark = CreateSurfaceMaterial(
                stoneTextures, new Color(.33f, .37f, .41f), 3.5f,
                bakedMap, interiorWorldOrigin, corridorBounds, .88f);

            AddArchitectureBox(
                root, architectureCollision,
                "PassageFloor_" + corridor,
                new Vector3(0f, -.32f, centerZ),
                new Vector3(4.8f, .64f, 5f),
                passageStone);
            AddArchitectureBox(
                root, architectureCollision,
                "PassageCeiling_" + corridor,
                new Vector3(0f, 6.25f, centerZ),
                new Vector3(4.8f, .5f, 5f),
                passageDark);
            foreach (int side in new[] { -1, 1 })
            {
                AddArchitectureBox(
                    root, architectureCollision,
                    $"PassageWall_{corridor}_{side}",
                    new Vector3(side * 2.35f, 2.95f, centerZ),
                    new Vector3(.62f, 5.9f, 5f),
                    passageDark);
            }
        }

        if (architectureCollision.GetChildCount() < 20)
            return false;

        int bakedMaterials = root.GetChildren().OfType<MeshInstance3D>()
            .Select(mesh => mesh.MaterialOverride)
            .OfType<ShaderMaterial>()
            .Count(material =>
                material.Shader?.ResourcePath == InteriorShaderPath &&
                material.GetShaderParameter("use_baked_lightmap").As<bool>() &&
                material.GetShaderParameter("baked_lightmap_texture").As<Texture2D>() is not null);
        if (bakedMaterials < definition.ChamberCount * 12)
        {
            GD.PushError(
                $"[EOTR][INTERIOR_BAKE] {definition.Id}: only {bakedMaterials} surfaces use static interior lightmaps.");
            return false;
        }

        root.SetMeta("eotr_baked_lightmap_material_count", bakedMaterials);
        root.SetMeta("eotr_baked_lightmap_region", definition.RegionId);
        GD.Print(
            $"[EOTR][INTERIOR_BAKE] {definition.Id}: bakedTextures={CachedBakedInteriorLightMapCount}; " +
            $"staticPbrSurfaces={bakedMaterials}; accent={accent.ToHtml()}.");
        return true;
    }

    // This is a deterministic, procedurally synthesized static interior light
    // field stored as a real 128x128 Texture2D and sampled by the mobile PBR
    // shader. It provides a lightweight baked-style approximation with authored
    // light lobes and static occlusion. It is intentionally NOT represented as
    // Godot LightmapGIData and does not claim an editor LightmapGI/UV2 bake.
    private static Texture2D GetBakedInteriorLightMap(
        string regionId,
        float centerZ,
        Vector4 bounds,
        Color accent)
    {
        string key = $"{GameCatalog.NormalizeRegionId(regionId)}|" +
            $"{bounds.X:F2}|{bounds.Y:F2}|{bounds.Z:F4}|{bounds.W:F4}";
        if (BakedInteriorLightMapCache.TryGetValue(key, out Texture2D? cached) &&
            cached is not null && GodotObject.IsInstanceValid(cached))
            return cached;

        const int resolution = 128;
        Image image = Image.CreateEmpty(
            resolution, resolution, false, Image.Format.Rgba8);
        float minX = bounds.X;
        float minZ = bounds.Y;
        float width = 1f / bounds.Z;
        float depth = 1f / bounds.W;
        float maxX = minX + width;
        float maxZ = minZ + depth;

        for (int y = 0; y < resolution; y++)
        {
            float localZ = minZ + ((y + .5f) / resolution) * depth;
            for (int x = 0; x < resolution; x++)
            {
                float localX = minX + ((x + .5f) / resolution) * width;
                float edgeX = MathF.Min(localX - minX, maxX - localX);
                float edgeZ = MathF.Min(localZ - minZ, maxZ - localZ);
                float cornerOcclusion = Mathf.Clamp(
                    MathF.Min(edgeX, edgeZ) / 1.9f, .40f, 1f);

                float ceilingKey = .30f * MathF.Exp(
                    -((localX * localX) + (localZ - centerZ) * (localZ - centerZ)) / 42f);
                float pendantKey = .24f * MathF.Exp(
                    -((localX * localX) +
                      (localZ - centerZ - 1.45f) * (localZ - centerZ - 1.45f)) / 12f);
                float westSconce = .30f * MathF.Exp(
                    -((localX + 5.0f) * (localX + 5.0f) +
                      (localZ - centerZ - 2.1f) * (localZ - centerZ - 2.1f)) / 10.5f);
                float eastSconce = .30f * MathF.Exp(
                    -((localX - 5.0f) * (localX - 5.0f) +
                      (localZ - centerZ + 2.1f) * (localZ - centerZ + 2.1f)) / 10.5f);
                float floorSigil = .16f * MathF.Exp(
                    -((localX * localX) +
                      (localZ - centerZ + 1.6f) * (localZ - centerZ + 1.6f)) / 6.5f);

                float pillarShadowNorthWest = MathF.Exp(
                    -((localX + 5.9f) * (localX + 5.9f) +
                      (localZ - centerZ - 4.7f) * (localZ - centerZ - 4.7f)) / 1.5f);
                float pillarShadowNorthEast = MathF.Exp(
                    -((localX - 5.9f) * (localX - 5.9f) +
                      (localZ - centerZ - 4.7f) * (localZ - centerZ - 4.7f)) / 1.5f);
                float pillarShadowSouthWest = MathF.Exp(
                    -((localX + 5.9f) * (localX + 5.9f) +
                      (localZ - centerZ + 4.7f) * (localZ - centerZ + 4.7f)) / 1.5f);
                float pillarShadowSouthEast = MathF.Exp(
                    -((localX - 5.9f) * (localX - 5.9f) +
                      (localZ - centerZ + 4.7f) * (localZ - centerZ + 4.7f)) / 1.5f);
                float pillarOcclusion = Mathf.Clamp(
                    1f - .12f * (pillarShadowNorthWest + pillarShadowNorthEast +
                        pillarShadowSouthWest + pillarShadowSouthEast), .60f, 1f);

                float luminance = (.46f + ceilingKey + pendantKey +
                    westSconce + eastSconce + floorSigil) *
                    cornerOcclusion * pillarOcclusion;
                float accentBounce = (westSconce + eastSconce +
                    pendantKey + floorSigil) * .24f;
                Color baked = new(
                    Mathf.Clamp(luminance + accent.R * accentBounce, .22f, 1.24f),
                    Mathf.Clamp(luminance + accent.G * accentBounce, .22f, 1.24f),
                    Mathf.Clamp(luminance + accent.B * accentBounce, .22f, 1.24f),
                    1f);
                image.SetPixel(x, y, baked);
            }
        }

        var texture = ImageTexture.CreateFromImage(image);
        texture.ResourceName = $"EOTR_{GameCatalog.NormalizeRegionId(regionId)}_Interior_BakedLightMap_{key.GetHashCode():X8}";
        BakedInteriorLightMapCache[key] = texture;
        return texture;
    }

    private static void BuildChamberShell(
        Node3D root,
        StaticBody3D collisionRoot,
        RegionalInteriorDefinition definition,
        int chamber,
        float centerZ,
        Material stone,
        Material darkStone)
    {
        AddArchitectureBox(
            root, collisionRoot, "ChamberFloor_" + chamber,
            new Vector3(0f, -.32f, centerZ),
            new Vector3(14f, .64f, 12f), stone);
        AddArchitectureBox(
            root, collisionRoot, "ChamberCeiling_" + chamber,
            new Vector3(0f, 6.3f, centerZ),
            new Vector3(14f, .6f, 12f), darkStone);

        foreach (int side in new[] { -1, 1 })
        {
            AddArchitectureBox(
                root, collisionRoot, $"ChamberSideWall_{chamber}_{side}",
                new Vector3(side * 6.65f, 2.95f, centerZ),
                new Vector3(.7f, 5.9f, 12f), darkStone);
        }

        bool openFront = chamber == 0 || chamber > 0;
        bool openBack = chamber < definition.ChamberCount - 1;
        BuildCrossWall(
            root, collisionRoot,
            "ChamberFrontWall_" + chamber,
            centerZ + 5.65f,
            openFront,
            darkStone);
        BuildCrossWall(
            root, collisionRoot,
            "ChamberBackWall_" + chamber,
            centerZ - 5.65f,
            openBack,
            darkStone);
    }

    private static void BuildCrossWall(
        Node3D root,
        StaticBody3D collisionRoot,
        string prefix,
        float z,
        bool doorway,
        Material material)
    {
        if (!doorway)
        {
            AddArchitectureBox(
                root, collisionRoot, prefix,
                new Vector3(0f, 2.95f, z),
                new Vector3(14f, 5.9f, .7f),
                material);
            return;
        }

        foreach (int side in new[] { -1, 1 })
        {
            AddArchitectureBox(
                root, collisionRoot, prefix + "_" + side,
                new Vector3(side * 4.95f, 2.95f, z),
                new Vector3(4.1f, 5.9f, .7f),
                material);
        }

        AddArchitectureBox(
            root, collisionRoot, prefix + "_Lintel",
            new Vector3(0f, 5.15f, z),
            new Vector3(5.8f, 1.5f, .7f),
            material);
    }

    private static void BuildChamberDecoration(
        Node3D root,
        RegionalInteriorDefinition definition,
        int chamber,
        float centerZ,
        ShaderMaterial crystalMaterial,
        ShaderMaterial trimMaterial,
        Color accent)
    {
        foreach (int xSide in new[] { -1, 1 })
        {
            foreach (int zSide in new[] { -1, 1 })
            {
                var pillar = new MeshInstance3D
                {
                    Name = $"CarvedPillar_{chamber}_{xSide}_{zSide}",
                    Mesh = new CylinderMesh
                    {
                        TopRadius = .38f,
                        BottomRadius = .58f,
                        Height = 5.5f,
                        RadialSegments = 12,
                        Rings = 2
                    },
                    MaterialOverride = trimMaterial,
                    Position = new Vector3(
                        xSide * 5.9f, 2.75f, centerZ + zSide * 4.7f)
                };
                root.AddChild(pillar);
            }
        }

        // Layered ribs and inlaid rings create a distinct silhouette in each
        // chamber while keeping the geometry to a small number of mobile draws.
        var rib = new MeshInstance3D
        {
            Name = "CarvedCeilingRib_" + chamber,
            Mesh = new TorusMesh
            {
                InnerRadius = 5.6f,
                OuterRadius = 5.92f,
                Rings = 8,
                RingSegments = 36
            },
            MaterialOverride = darken(trimMaterial),
            Position = new Vector3(0f, 4.95f, centerZ),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f),
            Scale = new Vector3(1f, .84f, .22f)
        };
        root.AddChild(rib);

        for (int cluster = 0; cluster < 3; cluster++)
        {
            int side = cluster % 2 == 0 ? -1 : 1;
            float localZ = centerZ + (cluster - 1) * 3.2f;
            var shard = new MeshInstance3D
            {
                Name = $"RiftCrystal_{chamber}_{cluster}",
                Mesh = new CylinderMesh
                {
                    TopRadius = .025f,
                    BottomRadius = .36f + cluster * .07f,
                    Height = 1.8f + cluster * .42f,
                    RadialSegments = 6,
                    Rings = 3
                },
                MaterialOverride = crystalMaterial,
                Position = new Vector3(side * (5.2f - cluster * .18f), 1.1f, localZ),
                Rotation = new Vector3(0f, cluster * .73f, side * .11f)
            };
            root.AddChild(shard);
        }

        var floorSigil = new MeshInstance3D
        {
            Name = "InteriorFloorSigil_" + chamber,
            Mesh = new TorusMesh
            {
                InnerRadius = 1.8f,
                OuterRadius = 1.92f,
                Rings = 8,
                RingSegments = 32
            },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, .035f, centerZ - 1.6f),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        };
        root.AddChild(floorSigil);

        root.AddChild(new OmniLight3D
        {
            Name = "InteriorAccentLight_" + chamber,
            Position = new Vector3(0f, 4.15f, centerZ),
            LightColor = accent,
            LightEnergy = .28f,
            OmniRange = 9.5f,
            ShadowEnabled = false
        });

        if (chamber == definition.ChamberCount - 1)
        {
            var altar = new MeshInstance3D
            {
                Name = "RiftRelicAltar",
                Mesh = new CylinderMesh
                {
                    TopRadius = .95f,
                    BottomRadius = 1.35f,
                    Height = 1.25f,
                    RadialSegments = 12,
                    Rings = 2
                },
                MaterialOverride = trimMaterial,
                Position = new Vector3(0f, .63f, centerZ - 3.4f)
            };
            root.AddChild(altar);

            var relic = new MeshInstance3D
            {
                Name = "RiftRelicCrystal",
                Mesh = new CylinderMesh
                {
                    TopRadius = .025f,
                    BottomRadius = .58f,
                    Height = 2.6f,
                    RadialSegments = 7,
                    Rings = 3
                },
                MaterialOverride = crystalMaterial,
                Position = new Vector3(0f, 2.5f, centerZ - 3.4f)
            };
            root.AddChild(relic);
        }

        BuildWallRelief(root, chamber, centerZ, crystalMaterial, trimMaterial);
        BuildWallSconce(root, chamber, -1, centerZ, crystalMaterial, trimMaterial, accent);
        BuildWallSconce(root, chamber, 1, centerZ, crystalMaterial, trimMaterial, accent);
        BuildCeilingPendant(root, chamber, centerZ, crystalMaterial, trimMaterial, accent);
        BuildFloorCompass(root, chamber, centerZ, trimMaterial, accent);
        BuildRunePedestal(root, definition, chamber, centerZ, accent);
    }

    private static void BuildWallRelief(
        Node3D root,
        int chamber,
        float centerZ,
        ShaderMaterial crystalMaterial,
        ShaderMaterial trimMaterial)
    {
        ShaderMaterial recessMaterial = darken(trimMaterial);
        foreach (int side in new[] { -1, 1 })
        {
            root.AddChild(new MeshInstance3D
            {
                Name = $"WallRelief_Backplate_{chamber}_{side}",
                Mesh = new BoxMesh { Size = new Vector3(.18f, 2.35f, 1.48f) },
                MaterialOverride = recessMaterial,
                Position = new Vector3(side * 6.17f, 3.0f, centerZ)
            });

            foreach (int edge in new[] { -1, 1 })
            {
                root.AddChild(new MeshInstance3D
                {
                    Name = $"WallRelief_VerticalFrame_{chamber}_{side}_{edge}",
                    Mesh = new BoxMesh { Size = new Vector3(.14f, 2.58f, .095f) },
                    MaterialOverride = trimMaterial,
                    Position = new Vector3(side * 6.04f, 3.0f, centerZ + edge * .70f)
                });
            }

            foreach (int edge in new[] { -1, 1 })
            {
                root.AddChild(new MeshInstance3D
                {
                    Name = $"WallRelief_HorizontalFrame_{chamber}_{side}_{edge}",
                    Mesh = new BoxMesh { Size = new Vector3(.14f, .095f, 1.48f) },
                    MaterialOverride = trimMaterial,
                    Position = new Vector3(side * 6.04f, 3.0f + edge * 1.24f, centerZ)
                });
            }

            root.AddChild(new MeshInstance3D
            {
                Name = $"WallRelief_EmblemRing_{chamber}_{side}",
                Mesh = new TorusMesh
                {
                    InnerRadius = .34f,
                    OuterRadius = .41f,
                    Rings = 6,
                    RingSegments = 24
                },
                MaterialOverride = trimMaterial,
                Position = new Vector3(side * 5.94f, 3.12f, centerZ),
                Rotation = new Vector3(0f, Mathf.Pi * .5f, 0f)
            });

            root.AddChild(new MeshInstance3D
            {
                Name = $"WallRelief_CrystalSeal_{chamber}_{side}",
                Mesh = new CylinderMesh
                {
                    TopRadius = .035f,
                    BottomRadius = .24f,
                    Height = .105f,
                    RadialSegments = 7,
                    Rings = 2
                },
                MaterialOverride = crystalMaterial,
                Position = new Vector3(side * 5.91f, 3.12f, centerZ),
                Rotation = new Vector3(0f, 0f, Mathf.Pi * .5f)
            });
        }
    }

    private static void BuildWallSconce(
        Node3D root,
        int chamber,
        int side,
        float centerZ,
        ShaderMaterial crystalMaterial,
        ShaderMaterial trimMaterial,
        Color accent)
    {
        // Mirror the two static-bake light lobes: left/+Z and right/-Z.
        float sconceZ = centerZ - side * 2.1f;
        root.AddChild(new MeshInstance3D
        {
            Name = $"WallSconce_Bracket_{chamber}_{side}",
            Mesh = new BoxMesh { Size = new Vector3(.38f, .16f, .42f) },
            MaterialOverride = trimMaterial,
            Position = new Vector3(side * 6.02f, 4.18f, sconceZ)
        });
        root.AddChild(new MeshInstance3D
        {
            Name = $"WallSconce_Crystal_{chamber}_{side}",
            Mesh = new CylinderMesh
            {
                TopRadius = .025f,
                BottomRadius = .17f,
                Height = .66f,
                RadialSegments = 6,
                Rings = 3
            },
            MaterialOverride = crystalMaterial,
            Position = new Vector3(side * 5.82f, 4.52f, sconceZ),
            Rotation = new Vector3(0f, 0f, side * .10f)
        });
        root.AddChild(new OmniLight3D
        {
            Name = $"WallSconce_Light_{chamber}_{side}",
            Position = new Vector3(side * 5.52f, 4.45f, sconceZ),
            LightColor = accent.Lightened(.24f),
            LightEnergy = .16f,
            OmniRange = 5.2f,
            ShadowEnabled = false
        });
    }

    private static void BuildCeilingPendant(
        Node3D root,
        int chamber,
        float centerZ,
        ShaderMaterial crystalMaterial,
        ShaderMaterial trimMaterial,
        Color accent)
    {
        float pendantZ = centerZ + 1.45f;
        root.AddChild(new MeshInstance3D
        {
            Name = "CeilingPendant_Chain_" + chamber,
            Mesh = new CylinderMesh
            {
                TopRadius = .025f,
                BottomRadius = .025f,
                Height = .86f,
                RadialSegments = 8,
                Rings = 1
            },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, 5.74f, pendantZ)
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "CeilingPendant_Ring_" + chamber,
            Mesh = new TorusMesh
            {
                InnerRadius = .28f,
                OuterRadius = .34f,
                Rings = 6,
                RingSegments = 24
            },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, 5.25f, pendantZ),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "CeilingPendant_Crystal_" + chamber,
            Mesh = new CylinderMesh
            {
                TopRadius = .018f,
                BottomRadius = .22f,
                Height = .78f,
                RadialSegments = 7,
                Rings = 3
            },
            MaterialOverride = crystalMaterial,
            Position = new Vector3(0f, 4.76f, pendantZ)
        });
        root.AddChild(new OmniLight3D
        {
            Name = "CeilingPendant_Light_" + chamber,
            Position = new Vector3(0f, 4.32f, pendantZ),
            LightColor = accent.Lightened(.34f),
            LightEnergy = .18f,
            OmniRange = 6.2f,
            ShadowEnabled = false
        });
    }

    private static void BuildFloorCompass(
        Node3D root,
        int chamber,
        float centerZ,
        ShaderMaterial trimMaterial,
        Color accent)
    {
        float compassZ = centerZ + 1.55f;
        root.AddChild(new MeshInstance3D
        {
            Name = "FloorCompass_Ring_" + chamber,
            Mesh = new TorusMesh
            {
                InnerRadius = 1.12f,
                OuterRadius = 1.18f,
                Rings = 6,
                RingSegments = 32
            },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, .046f, compassZ),
            Rotation = new Vector3(Mathf.Pi * .5f, 0f, 0f)
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "FloorCompass_EastWest_" + chamber,
            Mesh = new BoxMesh { Size = new Vector3(2.75f, .035f, .045f) },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, .045f, compassZ)
        });
        root.AddChild(new MeshInstance3D
        {
            Name = "FloorCompass_NorthSouth_" + chamber,
            Mesh = new BoxMesh { Size = new Vector3(.045f, .035f, 2.75f) },
            MaterialOverride = trimMaterial,
            Position = new Vector3(0f, .045f, compassZ)
        });

        for (int cardinal = 0; cardinal < 4; cardinal++)
        {
            float angle = cardinal * Mathf.Pi * .5f;
            var marker = new MeshInstance3D
            {
                Name = $"FloorCompass_Marker_{chamber}_{cardinal}",
                Mesh = new CylinderMesh
                {
                    TopRadius = .035f,
                    BottomRadius = .13f,
                    Height = .07f,
                    RadialSegments = 6,
                    Rings = 1
                },
                MaterialOverride = trimMaterial,
                Position = new Vector3(
                    Mathf.Cos(angle) * 1.42f, .075f,
                    compassZ + Mathf.Sin(angle) * 1.42f)
            };
            root.AddChild(marker);
        }

        root.SetMeta("eotr_floor_compass_accent", accent);
    }

    private static void BuildRunePedestal(
        Node3D root,
        RegionalInteriorDefinition definition,
        int chamber,
        float centerZ,
        Color accent)
    {
        int runeCount = Math.Clamp(definition.ChamberCount, 2, 4);
        string puzzleId = "rune." + definition.LocationId;
        var pedestal = new WorldInteractable
        {
            Name = "RunePedestal_" + (chamber + 1),
            Kind = WorldInteractable.InteractableKind.RunePedestal,
            Position = new Vector3(-4.35f, 0f, centerZ + 1.1f),
            CollisionLayer = WorldInteractionLayers.Interactable,
            CollisionMask = 0
        };
        pedestal.ConfigureRunePedestal(puzzleId, chamber, runeCount);
        pedestal.AddChild(new CollisionShape3D
        {
            Name = "RuneInteractionShape",
            Position = Vector3.Up * 1.05f,
            Shape = new CylinderShape3D { Radius = 1.05f, Height = 2.2f }
        });

        pedestal.AddChild(new MeshInstance3D
        {
            Name = "RunePedestalBase",
            Mesh = new CylinderMesh
            {
                TopRadius = .72f,
                BottomRadius = .92f,
                Height = .48f,
                RadialSegments = 10,
                Rings = 2
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(.16f, .18f, .22f),
                Metallic = .72f,
                Roughness = .3f
            },
            Position = new Vector3(0f, .24f, 0f)
        });

        var runeMaterial = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = accent.Lightened(.24f),
            EmissionEnabled = true,
            Emission = accent,
            EmissionEnergyMultiplier = .72f,
            Metallic = .24f,
            Roughness = .26f
        };
        pedestal.AddChild(new MeshInstance3D
        {
            Name = "RuneGlow",
            Mesh = new TorusMesh
            {
                InnerRadius = .42f,
                OuterRadius = .52f,
                Rings = 8,
                RingSegments = 28
            },
            MaterialOverride = runeMaterial,
            Position = new Vector3(0f, .78f, 0f)
        });
        pedestal.AddChild(new MeshInstance3D
        {
            Name = "RuneGlyph",
            Mesh = new CylinderMesh
            {
                TopRadius = .035f,
                BottomRadius = .25f,
                Height = 1.05f,
                RadialSegments = 5,
                Rings = 3
            },
            MaterialOverride = runeMaterial,
            Position = new Vector3(0f, 1.35f, 0f),
            Rotation = new Vector3(0f, chamber * .61f, .12f)
        });
        root.AddChild(pedestal);
    }

    private static ShaderMaterial CreateSurfaceMaterial(
        EotrProceduralPbrTextureFactory.ProceduralPbrTextureSet textures,
        Color tint,
        float uvScale,
        Texture2D bakedLightMap,
        Vector3 interiorWorldOrigin,
        Vector4 bakedLightBounds,
        float bakedStrength,
        Color? emission = null,
        float emissionStrength = 0f)
    {
        var material = new ShaderMaterial
        {
            Shader = _surfaceShader,
            ResourceName = $"EOTR_Interior_{textures.Biome}_{textures.Family}_PBR_StaticBake"
        };
        material.SetShaderParameter("albedo_texture", textures.Albedo);
        material.SetShaderParameter("normal_texture", textures.Normal);
        material.SetShaderParameter("orm_texture", textures.Orm);
        material.SetShaderParameter("base_tint", tint);
        material.SetShaderParameter("uv_scale", uvScale);
        material.SetShaderParameter("normal_strength", .72f);
        material.SetShaderParameter("emission_color", emission ?? Colors.Black);
        material.SetShaderParameter("emission_strength", emissionStrength);
        material.SetShaderParameter("baked_lightmap_texture", bakedLightMap);
        material.SetShaderParameter("baked_interior_world_origin", interiorWorldOrigin);
        material.SetShaderParameter("baked_light_bounds", bakedLightBounds);
        material.SetShaderParameter("baked_light_strength", bakedStrength);
        material.SetShaderParameter("use_baked_lightmap", true);
        return material;
    }

    private static void AddArchitectureBox(
        Node3D visualRoot,
        StaticBody3D collisionRoot,
        string nodeName,
        Vector3 position,
        Vector3 size,
        Material material)
    {
        visualRoot.AddChild(new MeshInstance3D
        {
            Name = nodeName,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            Position = position
        });

        collisionRoot.AddChild(new CollisionShape3D
        {
            Name = nodeName + "_Collision",
            Shape = new BoxShape3D { Size = size },
            Position = position
        });
    }

    private static void BuildReturnPortal(
        Node3D interior,
        Node3D regionRoot,
        MapLocationDefinition location,
        RegionalInteriorDefinition definition)
    {
        var exit = new WorldInteractable
        {
            Name = "InteriorReturnPortal",
            Kind = WorldInteractable.InteractableKind.InteriorExit,
            Identifier = definition.LocationId,
            TeleportDestination = regionRoot.ToGlobal(
                location.TravelPosition + definition.ExteriorEntranceOffset),
            Position = definition.ExitPortalPosition,
            CollisionLayer = WorldInteractionLayers.Interactable,
            CollisionMask = 0
        };
        exit.AddChild(new CollisionShape3D
        {
            Name = "InteriorReturnInteractionShape",
            Position = new Vector3(0f, 1.55f, 0f),
            Shape = new BoxShape3D { Size = new Vector3(3.0f, 3.2f, 1.4f) }
        });

        var visual = new RegionGatePortalVisual
        {
            Name = "InteriorReturnVisual"
        };
        visual.Configure(definition.RegionId);
        exit.AddChild(visual);
        interior.AddChild(exit);
    }

    private static void BuildInteriorTreasure(
        Node3D interior,
        RegionalInteriorDefinition definition)
    {
        (string itemId, int quantity) = definition.RegionId switch
        {
            "verdant_reach" => ("item.healing_herb", 4),
            "ember_scar" => ("item.ember_core", 2),
            "frostveil" => ("item.frost_essence", 2),
            "drowned_mire" => ("item.rift_shard", 3),
            _ => ("item.rift_shard", 4)
        };

        float lastRoomZ = -(definition.ChamberCount - 1) * 17f;
        var cache = new WorldInteractable
        {
            Name = "InteriorRelicCache",
            Kind = WorldInteractable.InteractableKind.Chest,
            Identifier = "cache." + definition.LocationId,
            Position = new Vector3(4.1f, 0f, lastRoomZ - 2.1f),
            CollisionLayer = WorldInteractionLayers.Interactable,
            CollisionMask = 0,
            CurrencyReward = 75 + definition.ChamberCount * 18,
            RequiredRunePuzzleId = "rune." + definition.LocationId,
            RequiredRuneCount = Math.Clamp(definition.ChamberCount, 2, 4)
        };
        cache.ConfigureTreasureCache(
            "cache." + definition.LocationId,
            itemId,
            quantity,
            75 + definition.ChamberCount * 18,
            bonusItemId: "item.rift_shard",
            bonusItemCount: definition.Kind == MapLocationKind.Secret ? 2 : 1);
        cache.AddChild(new CollisionShape3D
        {
            Name = "InteriorCacheInteractionShape",
            Position = new Vector3(0f, .7f, 0f),
            Shape = new BoxShape3D { Size = new Vector3(1.65f, 1.5f, 1.35f) }
        });
        cache.AddChild(new MeshInstance3D
        {
            Name = "InteriorCacheChestVisual",
            Mesh = new BoxMesh { Size = new Vector3(1.35f, .72f, 1.05f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(.25f, .14f, .075f),
                Metallic = .58f,
                Roughness = .36f
            },
            Position = new Vector3(0f, .62f, 0f)
        });
        cache.AddChild(new MeshInstance3D
        {
            Name = "InteriorCacheRiftInlay",
            Mesh = new TorusMesh
            {
                InnerRadius = .28f,
                OuterRadius = .36f,
                Rings = 8,
                RingSegments = 20
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = ResolveAccent(definition.RegionId),
                EmissionEnabled = true,
                Emission = ResolveAccent(definition.RegionId),
                EmissionEnergyMultiplier = 1.4f
            },
            Position = new Vector3(0f, 1.04f, -.04f)
        });
        interior.AddChild(cache);
    }

    private static ShaderMaterial darken(ShaderMaterial source)
    {
        // ShaderMaterial.Duplicate() does not reliably preserve every runtime
        // shader-parameter override in all import/runtime paths. Explicitly copy
        // the full interior material contract so carved ribs keep their static
        // baked lightmap and all PBR texture bindings.
        var copy = source.Duplicate() as ShaderMaterial ?? source;
        string[] parameters =
        [
            "albedo_texture",
            "normal_texture",
            "orm_texture",
            "base_tint",
            "uv_scale",
            "normal_strength",
            "emission_color",
            "emission_strength",
            "baked_lightmap_texture",
            "baked_interior_world_origin",
            "baked_light_bounds",
            "baked_light_strength",
            "use_baked_lightmap"
        ];
        foreach (string parameter in parameters)
            copy.SetShaderParameter(parameter, source.GetShaderParameter(parameter));

        copy.SetShaderParameter("base_tint", new Color(.62f, .66f, .72f));
        return copy;
    }

    private static Color ResolveAccent(string regionId)
    {
        int index = Array.FindIndex(GameCatalog.Regions.ToArray(),
            region => region.Id == GameCatalog.NormalizeRegionId(regionId));
        return index >= 0 && index < RegionAccents.Length
            ? RegionAccents[index]
            : Colors.Cyan;
    }

    private static bool Fail(
        string reason,
        IEnumerable<Node3D> createdRoots,
        out int createdCount,
        out string failure)
    {
        foreach (Node3D root in createdRoots)
            if (GodotObject.IsInstanceValid(root) && !root.IsQueuedForDeletion())
                root.QueueFree();

        createdCount = 0;
        failure = reason;
        GD.PushError("[EOTR][INTERIORS] Composition rejected: " + reason);
        return false;
    }
}
