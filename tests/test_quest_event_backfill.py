from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def test_legacy_quest_backfill_uses_saved_key_inventory_and_opened_door_evidence():
    source = (ROOT / "godot/Scripts/Systems/QuestService.cs").read_text(encoding="utf-8")
    assert 'objective.SignalId.StartsWith(\n                "world.item_acquired."' in source
    assert 'InventoryService.Instance.Count(itemId)' in source
    assert 'objective.SignalId.StartsWith(\n                "world.door_opened."' in source
    assert 'WorldPersistentState.Instance.IsDoorOpened(doorId)' in source


def test_legacy_resource_objectives_are_not_backfilled_from_inventory_possession():
    source = (ROOT / "godot/Scripts/Systems/QuestService.cs").read_text(encoding="utf-8")
    backfill = source[source.index("// Backfill one-shot events"):source.index("progress.Completed = definition.Objectives")]
    assert '"world.resource_gathered."' not in backfill
    assert "Region-resource objectives retain their separate provenance" in backfill
