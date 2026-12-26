from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def test_original_adaptive_score_has_state_specific_authored_lead_motifs():
    audio = (ROOT / "godot/Scripts/Systems/AudioManager.cs").read_text(encoding="utf-8")
    for motif in (
        "MenuMotif", "OpeningMotif", "ExploreMotif", "DialogueMotif",
        "CombatMotif", "BossMotif", "TransformationMotif",
        "EndingSealMotif", "EndingNamesMotif", "EndingRiftMotif",
    ):
        assert f"int[] {motif}" in audio
    assert "int melodyInterval = melody[step & 15]" in audio
    assert "melodyInterval >= 0" in audio
    assert "Math.Sin(melodyPhase * 2.0)" in audio
    assert "Math.Sin(melodyPhase * 3.0)" in audio
    assert "ScoreState.Transformation => .034f" in audio
    assert "ScoreState.Boss => .024f" in audio
    assert "ScoreState.EndingRift => .028f" in audio
