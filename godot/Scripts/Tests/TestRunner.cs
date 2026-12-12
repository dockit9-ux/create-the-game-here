using Godot;
using EchoesOfTheRift.Core;
using EchoesOfTheRift.Systems;

namespace EchoesOfTheRift.Tests;

public partial class TestRunner : Node
{
    private int _passed;
    private int _failed;

    public override void _Ready()
    {
        Check(GameCatalog.Regions.Count == 5, "five_world_regions");
        Check(GameCatalog.Weapons.Count == 6, "six_weapon_categories");
        Check(GameCatalog.Forms.Count == 4, "four_transformations");
        Check(GameCatalog.Abilities.Count == 8, "eight_energy_techniques");
        Check(GameCatalog.Enemies.Count >= 10, "ten_enemy_archetypes");
        Check(GameCatalog.Bosses.Count == 5, "five_regional_bosses");
        Check(GameCatalog.SkillTrees.Length == 6, "six_skill_trees");
        Check(GameState.Instance.Health == GameState.Instance.MaxHealth, "initial_health");

        Check(InventoryService.Instance.AddItem("test_item", 3), "inventory_add");
        Check(InventoryService.Instance.RemoveItem("test_item", 2), "inventory_remove");
        Check(InventoryService.Instance.Count("test_item") == 1, "inventory_count_after_transaction");
        Check(!InventoryService.Instance.Craft("field_tonic"), "craft_requires_ingredients");

        Check(QuestService.Instance.Accept("first_echoes"), "quest_accept");
        Check(QuestService.Instance.AddProgress("first_echoes", 1), "quest_progress");
        Check(QuestService.Instance.ActiveQuests["first_echoes"].Completed, "quest_completion_state");
        Check(QuestService.Instance.ClaimReward("first_echoes"), "quest_reward_once");
        Check(QuestService.Instance.CompletedQuests.Contains("first_echoes"), "completed_quest_persisted");
        Check(!QuestService.Instance.Accept("first_echoes"), "completed_quest_cannot_repeat");

        Vector3 before = GameState.Instance.PlayerPosition;
        GameState.Instance.PlayerPosition = new Vector3(12,2,-8);
        PlayerSnapshot snapshot = GameState.Instance.Capture();
        GameState.Instance.PlayerPosition = before;
        GameState.Instance.Restore(snapshot);
        Check(GameState.Instance.PlayerPosition.IsEqualApprox(new Vector3(12,2,-8)), "player_position_save_roundtrip");
        GameState.Instance.PlayerPosition = before;

        bool saved = SaveService.Instance.SaveSlot(2);
        Check(saved, "disk_save_slot_2");
        Check(SaveService.Instance.HasSlot(2), "save_slot_integrity");
        GD.Print($"GODOT_TESTS_PASSED={_passed} GODOT_TESTS_FAILED={_failed}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private void Check(bool condition, string name)
    {
        if (condition)
        {
            _passed++;
            GD.Print("PASS: " + name);
        }
        else
        {
            _failed++;
            GD.PushError("FAIL: " + name);
        }
    }
}
