import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


class BowProjectileTests(unittest.TestCase):
    def test_bow_uses_a_projectile_instead_of_the_melee_overlap_hitbox(self):
        source = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")
        bow_branch = source.index("if (equippedWeapon.Category == WeaponCategory.Bow)")
        projectile_call = source.index("LaunchBowProjectile(", bow_branch)
        melee_overlap = source.index("Physics.OverlapSphereNonAlloc(", bow_branch)
        self.assertLess(projectile_call, melee_overlap)
        self.assertIn("return;", source[projectile_call:melee_overlap])

    def test_bow_projectile_uses_scripted_spherecast_and_weapon_damage(self):
        combat = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")
        projectile = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("bowProjectileSpeed", combat)
        self.assertIn("bowProjectileLifetime", combat)
        self.assertIn("bowProjectileCollisionRadius", combat)
        self.assertIn("bowProjectileGravity", combat)
        self.assertIn("gravityCompensation", combat)
        self.assertIn("equippedWeapon.EnergyPerHit", combat)
        self.assertIn("Physics.SphereCast", projectile)
        self.assertIn("Vector3.down * gravityAcceleration", projectile)
        self.assertIn("target.ReceiveDamage(new DamageInfo(", projectile)

    def test_projectile_energy_reward_is_optional_for_existing_abilities(self):
        projectile = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Abilities/RiftAbilityProjectile.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("EnergyResource rewardResource = null", projectile)
        self.assertIn("energyReward = 0f", projectile)
        self.assertIn("hitRewardResource?.Restore(energyRewardOnHit)", projectile)

    def test_arrow_visual_is_explicitly_a_placeholder_and_has_no_physics_collider(self):
        combat = (
            ROOT / "Assets/EchoesOfTheRift/Runtime/Player/PlayerCombatController.cs"
        ).read_text(encoding="utf-8")
        self.assertIn("CreateBowArrowPlaceholder", combat)
        self.assertIn("Arrow Shaft - Placeholder", combat)
        self.assertIn("visualColliders[index].enabled = false", combat)
        self.assertIn("bowProjectileVisualPrefab", combat)


if __name__ == "__main__":
    unittest.main()
