Implemented only [LabDemand.cs](../../src/HylandUnderworld/Lab/LabDemand.cs).

- **Demand:** Native selection uses listed products/dealer stock, enjoyment, and price appeal. Enjoyment considers affinities, preferred properties, and quality standards. S1API registers custom products but supplies no per-kind customer preferences.
- **Patches:** Host-only, deterministic four-drug preferences per customer; locked, unlisted, and unwanted Lab products are filtered. Scoped affinities preserve native counteroffer, contract, quality, and payment calculations. Also addresses this build’s discarded candidate sort, preserving stock products’ relative order and stock-only selection.

Add these calls in `Core.cs`:

```csharp
LabDemand.Init();          // OnInitializeMelon, after LabContent.Init()
LabDemand.OnWorldLoaded(); // OnLoadComplete, after story flags load
```

**Verification:** Unlock and list a drug, then check `LabDemand:` logs:

- `affinities` — `*` marks wanted drugs.
- `candidates` — eligibility and `nativeFirstFour`.
- `generated` — requested product, quantity, quality, payment.
- `counter ... accepted=True` — successful native negotiation.
- `enjoyment ... quality=...` — native quality/property evaluation.

Delist or lock a drug and confirm it disappears from subsequent candidates. Check guest logs show `host=False` with no demand decisions.

**Validation:** Release compile passed with `DeployToGame=false --no-restore`; 12 warnings outside this file, zero errors. Nothing deployed or launched.

**Risks:** Runtime Harmony/co-op behavior remains untested. Prices, budgets, customer standards, and competing stock products can still prevent an eligible drug from being ordered or accepted.