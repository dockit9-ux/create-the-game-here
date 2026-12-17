# Runtime parity evidence: Combat/DamageInfo.cs

## Source and destination

- Preserved Unity source: `Assets/EchoesOfTheRift/Runtime/Combat/DamageInfo.cs`
- Godot destination: `godot/Scripts/Combat/DamageInfo.cs`
- Original interface: `IDamageable` in the same Unity source file.
- Godot interface: `IDamageable` in the same Godot destination file.

## Behavioral comparison

The constructors preserve the source contract:
- Negative damage is clamped to zero.
- NaN and positive/negative infinity damage values become zero.
- Non-finite hit positions become the zero vector.
- Finite, non-zero incoming directions are normalized.
- Zero or non-finite directions become the zero vector.
- The critical-hit flag and source object reference are retained (the engine-native source type changes from `GameObject` to `Node3D?`).

The Godot port adds `ResolveSourcePosition` as an engine adapter for existing knockback/parry call sites; it does not replace any of the source value semantics.

The `IDamageable` contract retains `IsAlive` and `ReceiveDamage(DamageInfo)`. Godot player, enemy and destructible implementations are checked against this interface.

## Executable acceptance evidence

- Godot runtime test: `damage_info_sanitizes_non_finite_values_and_preserves_critical_flag`
- Godot runtime test: `damage_info_clamps_negative_amount_and_normalizes_direction`
- Godot runtime test: `player_enemy_and_destructible_implement_shared_damage_contract`
- Test source: `godot/Scripts/Tests/TestRunner.cs`
- CI workflow: `Godot 4.8 C# Source Validation — No APK` runs the Godot test runner after compilation and resource import.

These tests exercise the finite-value boundary behavior and verify that all three concrete receiver families implement the shared contract.

## Acceptance boundary

This evidence accepts only the `DamageInfo.cs` source file and its `IDamageable` contract. It does not imply acceptance of combat health, hit timing, enemy AI, boss logic, abilities, or other runtime files.
