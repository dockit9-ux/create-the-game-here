# Unity runtime parity evidence — EnergyResource and StaminaResource

## Source of truth

- Unity energy source: `Assets/EchoesOfTheRift/Runtime/Combat/EnergyResource.cs`
- Unity stamina source: `Assets/EchoesOfTheRift/Runtime/Combat/StaminaResource.cs`
- Godot destination: `godot/Scripts/Core/GameState.cs`
- Engine acceptance: `godot/Scripts/Tests/TestRunner.cs`

## Compared behavior

### EnergyResource

The Unity component normalizes its maximum to at least 1, clamps starting/current values, rejects non-finite or negative spends, supports zero-cost spends, restores with a maximum cap, preserves the current/max ratio when maximum changes, and ignores non-finite setters.

Godot `GameState` now mirrors those rules through `Energy`, `MaxEnergy`, `CanSpendEnergy`, `SpendEnergy`, `RestoreEnergy`, `SetMaximumEnergy` and `SetCurrentEnergy`. Zero-cost spending still emits the state-change notification, maximum values below one clamp to one, and setter notifications are preserved. Progression multipliers are an additive Godot extension and do not replace the source resource rules.

### StaminaResource

The Unity component starts at a clamped current/max value, exposes normalized/exhausted/can-spend state, rejects non-finite/negative costs, does not start a regeneration delay for a zero-cost spend, delays regeneration by 0.85 seconds after a successful positive spend, regenerates at 24 points per second, preserves ratio on maximum changes, and restores without restarting the spend deadline.

Godot `GameState` now preserves the same 0.85-second deadline and 24-points-per-second rate. An important runtime defect was corrected: stamina regeneration writes the backing value directly, so the public setter does not restart the delay on every frame. `RestoreStamina` also does not reset that delay, matching the Unity component.

## Runtime assertions

The Godot TestRunner verifies:
- maximum-ratio preservation for energy and stamina;
- current-value clamping and normalized values;
- rejection of NaN and infinities;
- minimum maximum clamping to 1;
- negative and zero spending behavior;
- zero-cost stamina spending does not trigger the delay;
- exactly one second of regeneration after the 0.85-second delay at the configured 24/s rate (including current progression multiplier);
- positive stamina restoration does not restart the regeneration deadline.

Promotion to `accepted` is valid only after the current Godot 4.8 Mono/.NET 10 CI run passes the C# build, resource import and headless runtime suite.
