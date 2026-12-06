No confirmed behavior regression in true solo play (`Net.Coop == false`, local authority). Static review only; no edits, builds, tests, or game execution. Paths below are relative to `src/HylandUnderworld`.

1. **High — An old dialogue can execute a different, newer choice.**  
   `Net/StorySync.cs:141,268–272`; `InPerson.cs:258`  
   A snapshot replaces state while the guest still sees the previous offer. Clicking computes the **new** `TalkSig()`, so the host accepts the old index against its current options.  
   **Minimal fix:** capture the signature when building each dialogue and send that captured signature with its callbacks.

2. **High — “Local” texts still enable native networking.**  
   `VinceNpc.cs:30–40`; `Net/StorySync.cs:335`; `Net/JobsRaidsSync.cs:146`  
   StorySync broadcasts a text, then both host and guests call `SendTextMessage(..., true)`. This enables another network delivery path. Raid tips have the same conflict: JobsRaidsSync supplies its own delivery and responses, but `TextLocal` still requests networking.  
   **Minimal fix:** use `network: false` for co-op texts delivered through these transports; preserve the existing solo setting.

3. **High — Restored phone responses bypass host authority.**  
   `VinceNpc.cs:45–47`; `Actors.Look.cs:122–124`; `Act1.cs:214–225`  
   Guest-loaded responses bind directly to act handlers. Those handlers lack authority checks, so clicking a restored offer can change guest progress and award cash/XP locally. `Contact.Resolve`’s guard does not cover this path.  
   **Minimal fix:** bind guest responses to validated host requests, and guard consequential handlers against guest execution.

4. **Medium — Pending offers create an endless guest dialogue rebuild cycle.**  
   `Net/StorySync.cs:176`; `VinceNpc.cs:115,121`; `InPerson.cs:181`  
   `ClientRefresh → RestorePending → ApplyPending → RefreshSoon → ClientRefresh` repeats every three seconds for rat, boss, and detective offers. It repeatedly replaces containers and clears callbacks, including during conversations.  
   **Minimal fix:** suppress refresh scheduling during guest reconstruction; rebuild only when the relevant presentation changes and dialogue is idle.

5. **Medium — Hostile guards ignore a nearby guest until the host approaches.**  
   `InPerson.cs:173–178`  
   Engagement distance uses `Places.PlayerPos()`, which is the host’s position. Selecting the nearest player inside `AttackPlayer` cannot help because that call is never reached when only a guest approaches.  
   **Minimal fix:** use `Places.AnyPlayerNear(n.Position, 22f)` for the engagement gate.

6. **Medium — Snapshots can apply before guest save loading finishes.**  
   `Net/StorySync.cs:124–145`; `Core.cs:31–33`  
   Incoming snapshots immediately replace state and set `HaveSnap`, without checking world readiness. Subsequent save deserialization can overwrite that state while `HaveSnap` remains true, allowing restoration from stale data until another snapshot arrives. Recipe application also runs before readiness.  
   **Minimal fix:** queue the latest snapshot during loading and apply it after save restoration completes.

7. **Medium — Story receivers do not verify the sender is the host.**  
   `Net/StorySync.cs:124,234,330`; compare `Net/JobsRaidsSync.cs:29–37`  
   Any other lobby peer can supply snapshots, actor placements, or texts that guests accept as authoritative. This can overwrite `J_*`/raid state while JobsRaidsSync correctly rejects that peer’s presentation messages.  
   **Minimal fix:** share and apply the host-sender validation already used by JobsRaidsSync.