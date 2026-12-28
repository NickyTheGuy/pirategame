# Choose your first job aboard

There are three of us. Feel free to work across roles. Pick a brief to start with and **copy the first message in it into Codex** with the `pirategame` folder open. Your agent checks for overlap and handles the files, builds and tests. You decide how playing feels.

| Who | Open your brief | First thing to try | Later |
| --- | --- | --- | --- |
| Project lead | [Captain](captain.md) | Take the wheel, turn, let go and trade places | Enemy sailing and attack decisions, shared systems, final integration |
| Collaborator 1 | [Gunner](gunner.md) | Land one satisfying shot on a floating target | Projectile flight, enemy gunfire, ammunition and cannon upgrades |
| Collaborator 2 | [Shipwright](shipwright.md) | Find a leak by sight or sound and patch it | Flooding, sinking, hull and sail customization |

**Your first meeting takes one decision.** Agree who takes each row. If you both want the same job, split by the player experience in the table. One directs what happens when a gun fires. The other directs what happens aboard the ship it hits.

## First day

1. Each person works on their own computer. If the project is missing, paste the setup message below into Codex in an empty folder. If you already have the project, open it and go straight to your brief.
2. Play the existing deck once before making changes. Walk with WASD, look with the mouse, jump with Space and release the cursor with Esc.
3. Paste your brief's first message. Try the result yourself. Give feedback in everyday language. One change at a time makes it easier to hear or see the difference.
4. When you like it, use the review message below. A pull request is a proposed change the lead can try before it becomes part of everyone's game.

### Setup message

```text
Help me set up https://github.com/NickyTheGuy/pirategame on this computer. Check for an existing checkout first and protect any work there. If needed, clone the project into an empty folder. Read AGENTS.md and README.md. Check the exact Unity version, server module and Git LFS. Guide me through any sign-in or installation you need me to do. Build the unchanged game and run the smoke test. Then launch a local server and one playable window for me. Explain how to close both. Don't edit gameplay or publish anything.
```

### When giving feedback

Open **Settings** for player preferences. Press **Shift+D** during play for **Developer Options** and its **Scene** menu. The [settings guide](settings.md) lists the controls and explains when to add one.

Try “I lost sight of where the ball landed. Keep the boom, but clear the smoke sooner.” Or “I found the leak too easily with the marker. Let me try following the sound alone.” Ask for two choices if you're unsure. No code vocabulary required.

### Ready for the lead to try it?

```text
Prepare this one feature for review. Check the latest main and show me any overlap with someone else's work. Keep my changes safe. Check the team rules in AGENTS.md, test what you can and record what you couldn't test. If this is one independently reviewable change with no unresolved conflicts, push my feature branch and open a draft pull request against main. Include the exact launch steps, a short clip or screenshot if available, what I chose, what you assumed, what we learned from playing and anything the lead still needs to decide or connect. Give me the link. Don't merge or push to main.
```

If two people are changing the same thing, agree who will make the shared edit. For example, one person can connect the wheel and cannon to the same use key while the other tests cannon handling.

## First crew playtest

The lead combines the three approved features. One person steers into firing position, one shoots and one patches a staged leak. Swap jobs mid-turn. A floating target and a staged hit are enough for this test. Afterward each person names one moment they needed a crewmate and one thing they couldn't understand. Pick the biggest problem for the next round.

[Current game and setup](../README.md) · [Battle plan](first-battle.md) · [Technical handoffs for agents](handoffs.md)
