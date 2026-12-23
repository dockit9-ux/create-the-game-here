import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(path: str) -> str:
    return (ROOT / path).read_text(encoding="utf-8")


class AmbientWildlifeAudioTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.audio = read("godot/Scripts/Systems/AudioManager.cs")
        cls.wildlife = read("godot/Scripts/World/RegionalWildlifeStreamer.cs")

    def test_bird_calls_are_mixed_into_the_existing_ambience_buffer(self):
        self.assertIn("BeginAmbientWildlifeCall(_ambienceClock)", self.audio)
        self.assertIn("SampleAmbientWildlifeCall(_ambienceClock)", self.audio)
        self.assertIn("regionAccent + wildlifeCall", self.audio)
        self.assertIn("_ambienceGain", self.audio)
        self.assertIn("_ambiencePlayback.PushFrame", self.audio)

    def test_calls_have_distinct_biome_frequency_profiles(self):
        for region in ("verdant_reach", "ember_scar", "frostveil",
                       "drowned_mire", "hollow_citadel"):
            self.assertIn(f'"{region}" =>', self.audio)
        self.assertIn("GetWildlifeBirdBaseFrequency", self.audio)

    def test_weather_changes_call_rate_and_suppresses_calls_in_storms(self):
        self.assertIn("GetWildlifeWeatherDelay(normalized)", self.audio)
        self.assertIn('"blizzard" or "rift_storm" or "volcanic_ash" or "eclipse"', self.audio)
        self.assertIn("severeWeather", self.audio)
        self.assertIn("_nextWildlifeCallTime", self.audio)

    def test_region_transition_resets_biome_wildlife_audio_state(self):
        self.assertIn("_wildlifeCallStartTime = -1.0", self.audio)
        self.assertIn("_nextWildlifeCallTime = 2.8", self.audio)

    def test_each_region_has_an_independent_adaptive_score_signature(self):
        audio = self.audio
        for marker in (
            "RegionalChordRootOffsets", "RegionalChordVoicings",
            "RegionalMotifDegrees", "RegionalMotifAccents",
            "RegionalBassDegrees", "RegionalBassAccents",
            "RegionalLeadDegrees", "RegionalLeadAccents",
            "RegionalLeadGateMasks", "RegionalLeadDecay",
            "RegionalLeadSecondHarmonic", "RegionalLeadThirdHarmonic",
            "RegionalLeadStereoWidth", "RegionalExploreTempo",
        ):
            self.assertIn(marker, audio)
        self.assertIn("ScoreState.Explore => RegionalExploreTempo[regionIndex]", audio)
        self.assertIn("RegionalChordVoicings[regionIndex][tone]", audio)
        self.assertIn("RegionalMotifDegrees[regionIndex][motifStep]", audio)
        self.assertIn("RegionalMotifAccents[regionIndex][motifStep]", audio)
        self.assertIn("RegionalLeadDegrees[regionIndex][leadStep]", audio)
        self.assertIn("RegionalLeadGateMasks[regionIndex]", audio)
        self.assertIn("RegionalLeadStereoWidth[regionIndex]", audio)
        self.assertIn("kickEnvelope", audio)
        self.assertIn("snareEnvelope", audio)
        self.assertIn("RegionalBassDegrees[regionIndex][bassBeat]", audio)
        self.assertIn("GetRegionalMusicTempo", audio)
        self.assertIn("GetRegionalChordRootOffset", audio)
        self.assertIn("GetRegionalMotifDegree", audio)
        self.assertIn("five_world_regions_have_distinct_procedural_music_tempo_harmony_melody_lead_gates_and_bass_signatures",
                      read("godot/Scripts/Tests/TestRunner.cs"))
        # The current score remains an adaptive procedural layer; final composed
        # and recorded music is a separate release-acceptance deliverable.
        self.assertIn("not a substitute for the final authored/licensed soundtrack", audio)

    def test_wildlife_calls_reuse_the_existing_ambience_stream_not_new_players(self):
        start = self.audio.index("    private void BeginAmbientWildlifeCall(")
        end = self.audio.index("    private void FillSfxBuffer()", start)
        wildlife_mixer = self.audio[start:end]
        self.assertNotIn("AudioStreamPlayer3D", wildlife_mixer)
        self.assertNotIn("new AudioStreamPlayer", wildlife_mixer)
        self.assertIn("private float SampleAmbientWildlifeCall", wildlife_mixer)
        self.assertIn("_ambiencePlayback.PushFrame", self.audio)
        self.assertIn("regionAccent + wildlifeCall", self.audio)


if __name__ == "__main__":
    unittest.main()
