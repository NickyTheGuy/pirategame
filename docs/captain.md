# Captain · Keep the crew together

[Team guide](crew.md) · [Technical handoffs](handoffs.md)

**You direct how the ship handles and how the three features come together.** Own shared input, the player's camera, walking, networking and integration. The hardest test is changing pilots while someone else walks across the deck.

## First message to Codex

```text
I'm leading Captain and integration. Read AGENTS.md, docs/handoffs.md and docs/first-battle.md. Start codex/helm-handoff from up-to-date main, preserving local changes. Give us one helm on the existing deck. A nearby player can take it, steer a slow turn and release it. Keep the dedicated server authoritative. Preserve movement relative to the deck, leave room for the two collaborator previews and keep existing controls working when on foot. Define one shared way to enter and leave a station. Build and test with two clients, including simultaneous use and a disconnect. Show me how to test the handoff and tell me what's unverified. Don't add enemies or publish yet.
```

## Your first five minutes

1. Have one person steer a slow turn while the other walks around the mast. Check the horizon, the player's feet and the other sailor for jumps.
2. Let go of the wheel, walk away and trade places. The ship should coast. Check that the previous pilot can no longer steer.
3. Try to take the wheel together. Disconnect whoever wins. Can the remaining player take over without restarting?

## Review the other two jobs

Have your agent try each draft separately using its launch steps. Check that an ordinary launch still works. Ask the creator one question about the feel before suggesting changes. Merge one reviewed change at a time and retest the combined build. The preview flags are temporary. Connect the real features through the shared interaction and server rules in [handoffs](handoffs.md).

## When the crew can steer, shoot and patch

Direct one enemy on a predictable crossing course. Give it a visible warning before a broadside and time for the crew to react. Enemy AI chooses the maneuver, target and moment to fire. Ask the gunner to reuse cannon flight and the shipwright to reuse the breach rules. Leave pursuit, fleets and quests until this single pass is fun.
