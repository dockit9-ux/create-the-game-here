# Unity runtime parity evidence — QuestSignalBus

## Source and destination
- Unity source: `Assets/EchoesOfTheRift/Runtime/Quests/QuestSignalBus.cs`
- Godot destination: `godot/Scripts/Systems/QuestSignalBus.cs`
- Subscriber/persistence integration: `godot/Scripts/Systems/QuestService.cs`

## Behavior comparison
Both implementations expose a static publication event with the same `Publish(string signalId, int amount = 1)` contract. Both reject null/empty/whitespace IDs and amounts less than or equal to zero, and dispatch all other publications to current subscribers.

The Godot port retains the same event bridge. Its QuestService subscriber additionally records accepted signal counts in `SignalHistory`, including events that arrive before a quest is accepted, and includes that history in QuestSnapshot capture/restore. This durable history is an explicit Godot migration improvement, not a behavior removed from the original bus.

## Runtime evidence
The Godot TestRunner:
1. Publishes a blank signal ID with a positive amount and verifies no blank-key history entry is recorded.
2. Publishes a valid signal with amount 2 and verifies QuestService receives and records exactly 2.
3. Publishes the same signal with amount 0 and verifies its count does not change.
4. Captures QuestSnapshot, restores the pre-test state, restores the captured state, and verifies the recorded signal count remains 2.
5. Restores the original QuestSnapshot after the probe to avoid test-state leakage.

The assertion is named `unity_quest_signal_bus_publish_routes_through_quest_service_and_survives_snapshot_restore` in `godot/Scripts/Tests/TestRunner.cs`.

Godot 4.8 Mono/.NET 10 no-APK CI passed on commit `e15d7326a86dc2aceca90dc82473da0f2700c67c`: repository regression tests, source inventory audit, C# compile, additive FBX validation, Godot import and **312 runtime tests / 0 failures**. The workflow explicitly verified that no Android package was produced.
