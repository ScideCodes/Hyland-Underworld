Changed only the seven permitted files:

- `Jobs.cs`: host-only progression/rewards; any player can complete courier drops; client quest updates.
- `Raids.cs`: host-only seizures, fines and police calls; checks all occupants and targets those players.
- `Places.cs`: added co-op player enumeration and proximity checks.
- `DrugFx.cs`: routes player doses through the pending queue.
- `DrugBody.cs`: retains pending doses with original timing; retries avatar attachment and jaw construction.
- `DrugJaw.cs`: guards missing eye renderers.
- `Net/JobsRaidsSync.cs`: synchronizes job dialogue/completion and raid buttons; validates guest choices against their offer.

Add this in `Core.OnInitializeMelon()`, after `StorySync.Init()`:

```csharp
JobsRaidsSync.Init();
```

Solo retains the existing local-player paths. Static review completed; compilation and runtime co-op verification remain untested. No build or game launch performed.