Read-only audit complete. No files changed, builds run, or game launched. Findings are static; multiplayer behavior was not runtime-tested. Paths below are relative to `src/HylandUnderworld`.

1. **High — Story state has no multiplayer replication.**  
   `StoryState.cs:25,43–52`; `Core.cs:48`; `Variants.cs:85,129–136`  
   Flags, jobs, raid decisions and variant picks live in process-local dictionaries. Clients can diverge from the host; independently generated seeds and local history can also produce different encounters.  
   **Minimal fix:** make the server authoritative; send a complete state snapshot on join and versioned updates after mutations. Clients must wait for the snapshot before initializing story content.

2. **High — World and financial consequences can execute on multiple peers.**  
   `Core.cs:68,74,99`; `Jobs.cs:197,619–626,687`; `Raids.cs:165–188`; `InPerson.cs:253,319`  
   Story ticks, dialogue actions, rewards and seizures lack authority checks. Where multiple peers hold matching progress, each can execute the consequence; where progress differs, clients can apply contradictory consequences. The dialogue debounce only protects one process.  
   **Minimal fix:** run mutations on the server, route client choices through validated requests, and reject repeated requests using encounter/step IDs. Specify the intended reward recipient.

3. **High — NPC parking and restoration are local operations.**  
   `InPerson.cs:65–70,93–97,146,178–181`  
   Each peer restores actors from its own story state and directly calls `SetActive`. A joining client can park actors that the host currently uses. A synchronized transform alone cannot synchronize activation, dialogue or hostility.  
   **Minimal fix:** server owns actor placement/combat; replicate active role, position and encounter state. Apply activation and dialogue presentation on clients, including late joiners.

4. **High — Encounters identify the wrong player.**  
   `InPerson.cs:135,148–153,376`; `Jobs.cs:199`; `Raids.cs:175,203,236`; `Places.cs:46`  
   Combat targets, ambush placement, courier completion and raid occupancy use `Player.Local`. With server authority added, these become host-only: a guest entering a raid property or reaching a drop is ignored, while host proximity can complete the guest’s encounter.  
   **Minimal fix:** carry the initiating player’s network identity through encounters. Check the assigned player—or explicitly all eligible players—for proximity/occupancy, and pass the actual target into combat and police calls.

5. **Medium — An unavailable remote avatar permanently loses its dose visuals.**  
   `Lab/DrugFx.cs:169`; `Lab/DrugBody.cs:89–99`; `Lab/DrugJaw.cs:37–39`  
   If effect application arrives before a remote avatar exists, `Add` silently discards the dose. If eyes/renderers are incomplete, jaw construction can fail; `JawAttempted` prevents retry for that state.  
   **Minimal fix:** retain pending doses by player network identity with their original expiry; attach when the avatar becomes ready. Retry jaw construction after readiness and guard eyeball renderers.

6. **Medium, conditional — Custom consumption suppresses non-local instances.**  
   `Lab/DrugConsume.cs:38–41,258–260`  
   Any custom-drug `Consume` call outside the local singleton’s equipped instance returns `false`, suppressing native consumption. If another integration invokes this path for a remote instance, it is swallowed; an existing local sequence also blocks it.  
   **Minimal fix:** return `true` immediately for non-local instances, before checking `_equipped`. Restrict custom animation/delay patches to the local viewmodel.

The player-effect patch correctly targets the supplied avatar and restricts screen effects to `Player.Local`. Native consumption exposes server/observer RPCs; **missing remote propagation or host double-dosing is not established by this audit**. `FixEquippable`/`OnEquip` and private jaw meshes showed no confirmed wrong-player mutation, though `OnEquip`’s animation cache should be scoped to its owning rig.

**The 3 fixes most worth doing:**

1. Server-authoritative story state, join snapshots and validated client choices.
2. Execute rewards, seizures and NPC world changes once on the server.
3. Replace encounter uses of `Player.Local` with explicit player identities.