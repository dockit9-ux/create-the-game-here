from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


def test_campaign_epilogue_stage_uses_original_form_boss_and_citadel_fbx_assets():
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    assert 'res://art/bosses/EOTR_Boss_boss_rift_sovereign.fbx' in stage
    assert 'res://art/regions_aaa/hollow_citadel/EOTR_HollowCitadel_AAA_Environment_LOD2.fbx' in stage
    assert 'res://art/characters/EOTR_Hero_{suffix}.fbx' in stage
    for form in ("RiftAwakening", "WildheartAscension", "AstralAscendant", "RiftSovereign"):
        assert form in stage
    assert "new CampaignEndingCinematicStage" in hud
    assert "cinematicStage.Configure(outcome.Route, GameState.Instance.ActiveForm)" in hud


def test_campaign_epilogue_models_release_temporary_packed_scene_wrappers():
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    start = stage.index("private static Node3D? AddOriginalModel(")
    end = stage.index("private static string PlayBestClip(", start)
    method = stage[start:end]
    assert "ResourceLoader.Load<PackedScene>(" in method
    assert "instance = packed?.Instantiate()" in method
    assert "packed?.Dispose()" in method
    assert method.index("instance = packed?.Instantiate()") < method.index("packed?.Dispose()")
    assert "instance?.QueueFree()" in method


def test_campaign_epilogue_uses_mobile_subviewport_own_world_and_bounded_lighting_fx():
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    assert "new SubViewportContainer" in stage
    assert "Stretch = true" in stage
    assert "StretchShrink = 2" in stage
    assert "OwnWorld3D = true" in stage
    assert "SubViewport.UpdateMode.Always" in stage
    assert "ShadowEnabled = false" in stage
    assert "Amount = 36" in stage
    assert "new Aabb(" in stage
    assert "CampaignEpilogueMotes" in stage
    assert "CampaignRiftConvergenceRing" in stage
    assert "CampaignRouteGroundSigil" in stage
    assert "EpilogueObsidianStageFloor" in stage
    assert "CampaignRouteCoreLight" in stage


def test_three_permanent_campaign_routes_have_distinct_original_rig_stage_energy_palettes():
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    assert "CampaignEndingRoute.Restoration => new Color(.28f, .92f, .57f)" in stage
    assert "CampaignEndingRoute.Containment => new Color(.72f, .34f, 1f)" in stage
    assert "_ => new Color(.34f, .68f, 1f)" in stage
    assert "RouteAccent" in stage
    assert "IsStageReady = HasOriginalHeroRig && HasOriginalBossRig" in stage
    assert "HasOriginalCitadelBackdrop" in stage


def test_campaign_ending_overlay_keeps_story_save_contract_and_reveals_the_3d_stage():
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    start = hud.index("private void ShowCampaignEnding(")
    end = hud.index("private void DismissCampaignEnding()", start)
    ending = hud[start:end]
    assert "outcome.HasAllFiveDecisions" in ending
    assert "CampaignEndingRoute.Unresolved" in ending
    assert "cinematicStage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect)" in ending
    assert "layer.AddChild(cinematicStage)" in ending
    assert "BgColor = new Color(.012f, .026f, .058f, .84f)" in ending
    assert 'TweenProperty(cinematicStage, new NodePath("modulate:a"), 1f, 1.35f)' in ending
    dismiss = hud[end:hud.index("private void OnBossReady", end)]
    assert 'SetPersistentFlag("campaign.ending.presented")' in dismiss
    assert "GetTree().Paused = _campaignEndingWasPaused" in dismiss


def test_runtime_campaign_epilogue_acceptance_checks_real_imported_models_and_route_stage():
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "TestCampaignEndingCinematicStage()" in runner
    assert "HasOriginalHeroRig" in runner
    assert "HasOriginalBossRig" in runner
    assert "HasOriginalCitadelBackdrop" in runner
    assert "CampaignEndingRoute.Restoration" in runner
    assert "stage.ParticleBudget == 36" in runner
    assert "CampaignEpilogueMotes" in runner
    assert "all_three_mobile_route_stages" in runner

def test_campaign_epilogue_recap_uses_the_exact_five_saved_choices_in_bilingual_chapter_order():
    catalog = read("godot/Scripts/Core/CampaignConsequenceCatalog.cs")
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert "GetDecisionRecapLines(" in catalog
    assert "NarrativeChoiceCatalog.Choices" in catalog
    assert "TryResolveOption(" in catalog
    assert "choice.NameEn" in catalog and "choice.NameAr" in catalog
    assert "option.LabelEn" in catalog and "option.LabelAr" in catalog
    assert "QuestService.Instance.StoryChoices" in hud
    assert "YOUR FIVE DECISIONS" in hud and "قراراتك الخمسة" in hud
    assert "string.Join(\"  •  \", decisionRecap)" in hud
    assert "restorationRecap.Count == 5" in runner
    assert "containmentRecap.Count == 5" in runner
    assert "partialRecap.Count == 4" in runner
    assert "actualFiveChoicesAreRecapped" in runner


def test_campaign_ending_layout_uses_compact_mobile_dimensions_when_viewport_height_is_limited():
    hud = read("godot/Scripts/UI/GameplayHud.cs")
    start = hud.index("private void ShowCampaignEnding(")
    end = hud.index("private void DismissCampaignEnding()", start)
    ending = hud[start:end]
    assert "bool compact = viewport.Y < 620f" in ending
    assert "Math.Min(680f, viewport.Y * .9f)" in ending
    assert "compact ? 8 : 16" in ending
    assert "compact ? 16 : 28" in ending
    assert "compact ? 12 : 14" in ending

def test_epilogue_selects_a_three_route_original_score_and_restores_previous_music_state():
    audio = read("godot/Scripts/Systems/AudioManager.cs")
    stage = read("godot/Scripts/UI/CampaignEndingCinematicStage.cs")
    runner = read("godot/Scripts/Tests/TestRunner.cs")
    assert '"ending_restoration", "ending_balance", "ending_containment"' in audio
    assert "EndingMotifDegrees" in audio
    assert "EndingMotifAccents" in audio
    assert "EndingGateMasks" in audio
    assert "EndingTempo = [76, 82, 88]" in audio
    assert "public void BeginCampaignEnding(CampaignEndingRoute route)" in audio
    assert "public void EndCampaignEnding()" in audio
    assert "ResolveEndingCueId" in audio
    assert "ScoreState.Ending => EndingTempo[GetEndingRouteIndex(_endingRoute)]" in audio
    assert "BeginCampaignEnding(Route)" in stage
    assert "audio.EndCampaignEnding()" in stage
    assert "_stateBeforeEnding" in audio
    assert "endingScoreReady" in runner
    assert 'endingAudio.CurrentMusicState == "ending"' in runner
    assert 'AudioManager.GetEndingMusicTempo(CampaignEndingRoute.Restoration) == 76' in runner

