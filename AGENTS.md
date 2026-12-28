# Working on Pirate Game

Read [README.md](README.md), the [first battle plan](docs/first-battle.md) and [architecture decisions](docs/tooling.md) before changing gameplay. Use the pinned Unity version in ProjectSettings/ProjectVersion.txt.

**Read [docs/settings.md](docs/settings.md) before any work on developer keyboard shortcuts, developer settings, debug options, user settings or test scenes.** This includes adding, changing or removing them.

## Scope and decisions

- For team feature work, read the [crew guide](docs/crew.md), relevant role briefs and [handoff notes](docs/handoffs.md). Roles are starting points. Anyone can work across them without special permission. Check for overlap first. Coordinate if edits would collide or design choices conflict.
- Let the human direct the feel. Handle Git, Unity setup, builds and diagnostics for them where authorized. Explain the controls and how to try the result. Distinguish local preview behavior from shared gameplay. Leave a short plain-language handoff with what changed, how to test and any unresolved dependencies.
- Start a fresh task branch from current main after checking local work. Collaborators submit their own branches for review. Only the project lead integrates into main. A role brief is not permission to publish.

- Preserve the co-op PvE focus. Prioritize aiming, firing, visible damage, crew coordination and getting loot home. Use original names, art, audio and worldbuilding.
- Work on one requested outcome per branch. Inspect the working tree first, preserve other people's edits and avoid incidental formatting, migrations or asset reimports.
- Make routine implementation decisions independently. Get maintainer agreement before changing the engine, network authority, save format, target platforms or core game loop, introducing paid services or adding major dependencies. An explicit request for that decision counts as agreement.
- For agreed architectural changes, record the date, decision, reason and trade-offs in docs/tooling.md. Keep pending proposals distinct from accepted choices.

## The human directs the game

- A vague request starts a design conversation. Check the game and prior decisions. Propose the smallest playable change, what the player will see or hear, how to judge it and what can wait.
- Surface missing creative decisions before building around them. These include which features or items exist, how they work together, trade-offs, difficulty, pacing, controls, visual style, layout, names and audio. Follow established choices where they apply. Never treat an old preview, a suggestion or silence as approval.
- Ask the person directing that feature one to three concrete questions at a time, starting with the choice that changes the most work. Offer a few distinct options, explain how each would feel in play, and invite their own idea. Skip questions they already answered. Bring shared design conflicts to the lead.
- For example, if asked to “expand ship customization,” first check the existing fittings. Ask “Should crews have to choose between faster repairs and faster bailing, or should they be able to fit both?” Then ask which modules belong in the first version. Keep the slot rules and module list open until answered.
- Wait for a decision before implementing the parts that depend on it. Continue work that stays useful either way. You may use a cheap, reversible placeholder, such as a crate to test clearance. Identify it in the handoff and explain what remains undecided. Keep placeholders out of permanent rules, saved data and final content.
- Show the first playable example before making variants or polishing the whole set. Ask a focused question about the result, such as “Could you tell which side was leaking from the sound alone?” Record the answer in the task handoff. Distinguish the human's decisions from your recommendations.

## The agent owns the development process

- Handle implementation, testing and review preparation within the permissions above. Explain technical problems in terms of their effect on play or the team's work. Never expect the human to supply Git commands, file lists or code structure.
- For a new task, fetch current `main`, check for overlapping work and create a `codex/` branch. For a continuation, verify and resume the existing branch. A new chat does not mean a new task. Never build follow-up work on an already merged feature branch. Preserve unfinished edits and verify the base of every team pull request is `main`.
- Before building, ask whether the lead might want to keep one part and send another back. If so, give each its own branch and pull request. A damageable practice ship, an aiming guide and hired gunners are three separate choices. Keep the code, art, tests and instructions needed to try one outcome together. If changes depend on each other, explain the order and why. Keep unrelated fixes and cleanup separate. Report other defects you find.
- Look for existing code, prefabs and assets before creating more. Extend them where practical. For example, give cannon variants different settings on the same firing component. Avoid copying entire systems or designing for hypothetical future features.
- Test the agreed player experience, including what happens when the action is interrupted or repeated. Check that the existing route into and out of the feature still works. A successful build alone cannot tell you whether it feels right.

## Keep decisions and fresh chats easy

- Keep a short decision record in the handoff and carry it into the pull request. Say what the human chose and why if known, which existing decisions you reused, what you assumed and what still needs a playtest or a decision. Record feedback that changed the plan. Use roles instead of private chat details. Skip routine coding choices.
- Track uncertainties as they arise. Raise consequential questions immediately. At each handoff, list open questions, assumptions, placeholders and unverified behavior in plain language. Say when none remain. Give each open decision an owner and explain what depends on it.
- At a milestone, offer a short, ready-to-paste message for a fresh chat when the next task is unrelated or the thread has grown long. The collaborator should never need to reconstruct the project history.
- Include only the relevant role, goal, branch or pull request, local changes, approved choices, open questions, test results and next action. Use the actual values. Keep private details out of shared files. A handoff conveys context and grants no new permission.

### Example handoff for a fictional task

> I'm directing Shipwright. Continue the pump preview on `codex/pump-preview`. Read AGENTS.md and the Shipwright brief, then check the branch and local edits before changing anything. We chose a hand pump for the existing bay. The unfinished model is local. Solo bailing works. Multiplayer is untested. We haven't decided how fast it should pump. Show me two timing options before tuning it.

## UI commandment — show it

- Communicate with the world, animation, sound, camera, and clear symbols. If a hint seems necessary, improve the presentation first. Keep the play view quiet.
- Never add routine key prompts, tooltips, tutorial banners, or text that repeats visible feedback (aim angles, reload timers, hits, splashes). Keep player preferences in Settings. Use **E** consistently for interaction. On foot, left click can also interact. The centre dot becomes a hand only over a usable target. A single **E** beside the hand is a symbol and is welcome. Keep instructional sentences out of the reticle.
- Keep menu labels concise. Reserve explanatory text for essential errors or decisions. Put diagnostics in logs or opt-in developer tools. Review gameplay captures for clutter before handoff.
- Prefer layout and familiar symbols whenever they convey the meaning as clearly as words. Group related values, show shared labels and units once, and align numbers for comparison. For example, put **+3**, **−5** and **+10** under one **Speed** heading. Keep a short label wherever removing it would make the player guess.

### Settings, developer shortcuts and test scenes

- Generally add settings only when the human asks. Keep fixed tuning values, one-off experiments and undecided features out of the menus. If a request conflicts with these guidelines, explain why, recommend an alternative and ask the human to decide before implementing it.
- Reserve **Settings** for player preferences. Add every new developer setting or debug option to **Developer Options** (**Shift+D**) with its reset default. Only expose controls with a clear reason to change or test them during play.
- Add every new playable test scene, inspection view or practice drill to **Developer Options → Scene** in the same change. Keep keyboard shortcuts and launch flags as additional ways to reach settings and scenes through the same underlying actions.

Keep the [settings guide](docs/settings.md) current. Verify developer controls through **Shift+D** during play. Check Reset for settings and the return to Game for scenes.

### Design menus around the player's next decision

- The agent owns the design critique. Before drawing a screen, answer three questions. What is the player trying to do right now? What must they know to choose well? Which actions do they need here? Ask the director about unresolved priorities and recommend what to leave out.
- Recommend a layout and explain the trade-off. Keep information together when players need to compare it or see the consequences of a choice. Separate unrelated tasks. Reveal occasional details on selection. If players must flip back and forth to remember values, bring the comparison together.
- Give every visible element a reason to be there. Remove duplicates and decorative clutter. Use grouping, spacing, alignment, contrast and type size to guide the eye. Make the current selection, pending changes, primary action and way back clear. Never hide costs or irreversible consequences to make a screen look cleaner.
- For a new or substantially changed menu, show a rough layout before polishing it. Ask about a real decision. For example, “When replacing a cannon, are you choosing the best gun for this slot or balancing the whole broadside?” For a single slot, recommend comparing the fitted and proposed guns side by side. For a broadside, keep the relevant totals visible while trying swaps. Explain which other details you would move out of the way.
- Open the menu through normal gameplay and review a capture at actual play size, including a crowded state and a smaller window. A test that clicks known positions can pass with unreadable labels. Name the first thing that draws attention. Check whether it helps the task. Flag weak hierarchy, confusing controls or unnecessary choices yourself, even if the director likes the artwork. Fix routine readability issues and bring unresolved design trade-offs back with a recommendation.
- Give the director a task without explaining the steps, such as “Try a different gun, then leave the ship unchanged.” Ask where they hesitated and what they expected to happen. Use that feedback to revise the flow before adding more features or instructional text.

## Implementation

- The dedicated server owns the multiplayer simulation. All crew members are clients. Offline singleplayer runs the same rules locally. Taking a station grants temporary permission to send inputs. Never transfer ship authority or change the deck coordinate system on a role swap.

- Keep simulation rules testable apart from rendering, audio and input. Give each gameplay result one authority. A cosmetic effect must never apply damage or grant loot.
- Keep tuning values together with units. Reuse existing systems. Avoid speculative frameworks and unrelated features.
- Track source assets and their provenance, including creator, license and redistribution terms. This repository is public. Keep secrets, private assets, caches and builds out of Git. Check LFS tracking before adding large binaries.
- Coordinate before editing shared scenes or binary art. Prefer small independent prefabs or scenes. Retain matching .meta files and stable GUIDs.

## Verification and review

- Run independent checks in parallel in the background when possible. On Mac, use the [background menu checks](docs/settings.md#background-checks-on-mac) for Settings and Developer Options. Avoid taking focus or moving the user's pointer.
- Run relevant documented tests. Cover rule changes with repeatable tests when a runner exists. For multiplayer changes, check a dedicated server and two clients, including the affected failure case.
- For visual changes, include a capture from the gameplay camera. For documentation, check links and consistency. Report what ran, what passed and what remains unverified.
- Review the diff and untracked files before handoff. Update setup instructions when commands change. Use a focused pull request for shared changes and flag decisions for human review. Never publish or merge without authorization.
