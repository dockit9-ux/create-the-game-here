import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class RegionalStoryGateTests(unittest.TestCase):
    def test_void_vault_gate_is_a_separate_persistent_story_prop(self):
        composer = read("godot/Scripts/World/RegionalStoryGateComposer.cs")
        builder = read("godot/Scripts/World/WorldBuilder.cs")
        self.assertIn('"door.citadel.void_vault_seal"', composer)
        self.assertIn('"item.vault_seal_key"', composer)
        self.assertIn("RegionalStoryGateComposer.Attach(this, _region.Id)", builder)
        pipeline = read("godot/addons/eotr_art_pipeline/EotrArtPipelinePlugin.cs")
        self.assertIn("RegionalStoryGateComposer.FrameAssetPath", pipeline)
        self.assertIn("RegionalStoryGateComposer.LeafAssetPath", pipeline)
        importer = read("godot/addons/eotr_art_pipeline/EotrScenePostImportPlugin.cs")
        self.assertIn("ApplyStoryGateAssetProfile(scene, profile)", importer)
        self.assertIn("ApplyOriginalEnvironmentShaders(", importer)
        self.assertIn("mobilePbrSurfaceCount", importer)
        self.assertIn("classifyWindFoliage: false", importer)
        self.assertIn("bool isWindFoliage = classifyWindFoliage &&", importer)
        self.assertIn("eotr_story_gate_original_geometry", importer)
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        self.assertIn("world.item_acquired.item.vault_seal_key", catalog)
        self.assertIn("world.door_opened.door.citadel.void_vault_seal", catalog)
        self.assertIn("الأرشيف الرمادي يحفظ مفتاح ختم القبو", catalog)
        self.assertIn("RegionalStoryGateComposer.HasOriginalArtAssets", read("godot/Scripts/World/RegionSceneCatalog.cs"))
        self.assertIn("VoidVaultGateFrame.fbx", read("godot/tools/validate_project.py"))
        self.assertIn("VoidVaultGateLeaf.fbx", read("godot/tools/validate_project.py"))
        self.assertNotIn("new BoxMesh", builder)
        self.assertNotIn("new BoxMesh", composer)
        self.assertNotIn("new TorusMesh", composer)
        self.assertIn("GD.Load<PackedScene>(FrameAssetPath)", composer)
        self.assertIn("GD.Load<PackedScene>(LeafAssetPath)", composer)
        self.assertIn("AddPortalFrameColliders(assembly)", composer)
        self.assertIn("VoidVaultFrame_LeftJambCollider", composer)
        self.assertIn("VoidVaultFrame_RightJambCollider", composer)
        self.assertIn("VoidVaultFrame_LintelCollider", composer)
        self.assertIn("HasOriginalArtAssets", composer)
        self.assertIn("framePacked?.Dispose()", composer)
        self.assertIn("leafPacked?.Dispose()", composer)
        self.assertIn("frameNode = framePacked.Instantiate()", composer)
        self.assertIn("leafNode = leafPacked.Instantiate()", composer)
        self.assertIn("framePacked.Dispose()", composer)
        self.assertIn("leafPacked.Dispose()", composer)
        self.assertIn("frameNode.QueueFree()", composer)
        self.assertIn("leafNode.QueueFree()", composer)


    def test_void_vault_gate_is_exported_as_original_blender_pbr_frame_and_hinged_leaf(self):
        generator = read("godot/art/source/generate_regional_interiors.py")
        workflow = read(".github/workflows/blender-region-expansion.yml")
        for token in (
            "build_void_vault_gate_art",
            '"VoidVaultGateFrame"',
            '"VoidVaultGateLeaf"',
            'file_name = f"EOTR_HollowCitadel_AAA_{asset_id}.fbx"',
            '"origin": "left_hinge"',
            '"story_gate_assets": gate_records',
            "eotr_story_gate_original_geometry",
        ):
            self.assertIn(token, generator)
        self.assertIn('manifest["story_gate_assets"]', workflow)
        self.assertIn('Path("godot/art/props")', workflow)
        self.assertIn("EOTR_HollowCitadel_AAA_VoidVaultGateFrame.fbx", read(".github/workflows/godot-source-validation.yml"))
        self.assertIn("EOTR_HollowCitadel_AAA_VoidVaultGateLeaf.fbx", read(".github/workflows/godot-source-validation.yml"))

    def test_archive_cache_rewards_the_required_key_and_vault_gate_requires_it(self):
        cache = read("godot/Scripts/World/RegionalInteriorTreasureCacheComposer.cs")
        gate = read("godot/Scripts/World/RegionalStoryGateComposer.cs")
        interactable = read("godot/Scripts/World/WorldInteractable.cs")
        catalog = read("godot/Scripts/Core/GameCatalog.cs")
        self.assertIn('"item.vault_seal_key"', cache)
        self.assertIn('"item.vault_seal_key"', gate)
        self.assertIn('InventoryKind.KeyItem, 1, 0, 0', catalog)
        self.assertIn("GetLockedDoorPrompt(english)", interactable)
        quest_service = read("godot/Scripts/Systems/QuestService.cs")
        self.assertIn("world.item_acquired.", quest_service)
        self.assertIn("world.door_opened.", quest_service)
        self.assertNotIn("world.resource_gathered.region.", quest_service)
        self.assertIn("Kind is InteractableKind.Chest or InteractableKind.LockedDoor", interactable)
        self.assertIn("SetDoorSolidCollisionEnabled(false)", interactable)
        self.assertIn('"world.item_acquired." + bonusId', interactable)
        self.assertIn('"world.door_opened." + Identifier', interactable)

    def test_runtime_gate_acceptance_covers_missing_key_unlock_and_saved_restore(self):
        runner = read("godot/Scripts/Tests/TestRunner.cs")
        for token in (
            "vaultStartsSealed",
            "gateUsesOriginalBlenderAssets",
            "authoredFrameMobilePbrSurfaces",
            "authoredLeafMobilePbrSurfaces",
            "portalFrameCollision",
            "portalFrameColliderCount",
            "archiveChestGrantsSealKey",
            "archiveKeyCacheOpened",
            "archiveKeyWasClaimed",
            "citadel.obtain_seal_key",
            "gateOpensWithStoryKey",
            "vaultDoorStateSaved",
            "vaultDoorRestoreIsOpen",
            "citadelQuestCompletesOnlyAfterDoorOpens",
            "legacyVaultQuestAccepted",
            "legacyVaultBackfillUsesOnlyUnambiguousSavedEvidence",
            "legacyVaultQuestCompletesAfterRegionResourceEvidence",
            "world.door_opened.door.citadel.void_vault_seal",
            "ashen_archive_key_opens_the_original_blender_pbr_gate_and_legacy_backfill_preserves_region_resource_provenance",
        ):
            self.assertIn(token, runner)


if __name__ == "__main__":
    unittest.main()
