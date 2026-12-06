# Hyland Underworld — full audit, 2026-12-05

Game: Schedule I 0.4.7f12; MelonLoader 0.7.3; installed S1API fork; Windows, single PC. All tests used disposable SaveGame_5.

## Result and limits

The local audit is documented below. Live two-PC co-op is **not certified**: local handler simulations cannot establish actual Steam delivery, simultaneous actions, reconnect behaviour, or remote avatar timing. PASS means the stated checks passed, not exhaustive proof of every possible playthrough.

## Area-by-area result

| Area | Result | Scope and evidence |
|---|---|---|
| Static IL2CPP / registry | PASS | 93 original C# files: 4 unsafe native casts; revised tree: 0. All 63 scripted command classes registered. See static-before.json and static-audit.json. |
| Acts 1–6 / quests / actors | PASS for exercised branches | Seeds 1101/2202/3303/4404, both Vince choices, accusation/payment/fake/scare paths, tribute/sabotage outcomes, task-force branches, all war sides, four endings. Some outcomes advanced through documented debug helpers. Story logs and final-hard.log provide exact coverage. |
| Jobs / side events | PASS | All 12 job kinds and the side-event pool exercised; native quests/rewards/cleanup and indoor/phone fallback logs in systems2.log. |
| Lab catalog / mixing / demand / plugs | PASS for listed checks | 10 drugs, 17 ingredients, 10 recipes/machines; all curated 73 property evaluations, real single-step/chain/tar/stock station outputs; native demand and formula/plug simulations. persistence.log and systems2.log. |
| Effects / body / needs / neutralizers / OD | PASS locally | All 10 actual drug uses remove one item; 7 neutralizers use actual consume paths; interrupted dose cancels; 30-second fatal window, native death and Narcan recovery. drugs-final.log; opened final captures. Remote teammate revival remains open. |
| Police / raids / checkpoints / sleep-cop | PASS locally | Clean/pass/fail checkpoint outcomes, inside/away raids, officer relocation before revive, daily-summary/rank-up protection. systems2.log and final-hard.log. |
| Features/* | PASS locally | Rivals/turf/snitch/burner/stashes/paranoia/raves/crew plus apps exercised. Resource transactions and replay checks are local simulations. Quality/full-bag stash checks and persistence verified separately. |
| UI / HUD / phone / contrast | PASS for captured states | Menu/Continue/New Game/Settings/story/lobby roster/loading, day/night HUD/fold/dialogue/endings, pause/modal and phone apps; 720p and 1080p scale extremes. Visible text audit uses 3:1 alert threshold; this is not a WCAG certification. |
| Co-op channels | PASS simulations; FAIL live certification | hu_coop all/quests/vince/actor_down/copbed, transport/replay and resource simulations completed. Genuine two-PC checks below remain open. |
| Save / warm reload / process restart | PASS | All four semantic snapshot comparisons match exactly: pending offer, stash native JSON/quality, rivals, turf, crew, mixes/listings, unlocks, settings and pin toggles. |
| Save restoration / installer | PASS | Exact file/hash/timestamp verification and built/deployed/bundled DLL hash equality recorded in final-delivery.json. |

## Owner safety controls

- Read HANDOFF_CHATGPT.md and TEST_PLAN_CHATGPT.md before the task. Source backup: backups/full-audit-2026-12-05-source.
- Launches were hidden with `-monitor 2 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080`. Steam launched the main test series; after restoration Steam ignored one launch request, so the final visual checks used the game executable directly while Steam remained running, with the same hidden/windowed/monitor-2 flags. Resolution tests remained windowed on display index 1. No OS screenshots, simulated input, game focus or focus-game helper was used.
- tools/audit-run.ps1 recorded each owned PID and StartTime ticks; shutdown refused mismatched processes. Build/deployment/installer ran only with the game closed.
- SaveGame_5_before_audit was created before tests and retained. SaveGame_1 and SaveGame_1_ready were never modified. The before manifest includes hashes and write timestamps.
- autotest.txt/live.txt were removed on every completed run. PlayerPrefs and history.json test changes were backed up for restoration. Owner master-volume mute was preserved.

## Fresh runtime log ledger

| Log | Errors | Exceptions | Unknown commands | Done markers |
|---|---:|---:|---:|---:|
| story1-pass1.log | 0 | 0 | 0 | 1 |
| story2-pass1.log | 0 | 0 | 0 | 1 |
| story3-pass1.log | 0 | 0 | 0 | 1 |
| systems2.log | 0 | 0 | 0 | 1 |
| ui4.log | 0 | 0 | 0 | 1 |
| drugs-final.log | 0 | 0 | 0 | 1 |
| persistence.log | 0 | 0 | 0 | 2 |
| final-hard.log | 0 | 0 | 0 | 2 |
| final-spots.log | 0 | 0 | 0 | 2 |
| final-restorelook.log | 0 | 0 | 0 | 1 |
| final-silhouettes.log | 0 | 0 | 0 | 1 |

Earlier reproduction logs are retained, not counted as clean verification: ui-baseline/ui-pass1 had the native counteroffer UI failure; drugs.log reproduced StopCoroutine(null) on interrupted Lean; systems.log reproduced two test-helper failures (closing an unopened station and counteroffer evaluation without an offer). Those paths were corrected and rerun. Failed camera framings from early systems runs do not establish visual PASS.

## Exact runtime evidence

### story1-pass1.log

- `story1-pass1.log:545` — [20:36:33.536] [Hyland Underworld] [HU] Act 1 complete. Act = 2
- `story1-pass1.log:710` — [20:36:58.693] [Hyland Underworld] [HU] Act 3 complete. Act = 4
- `story1-pass1.log:1352` — [20:37:38.078] [Hyland Underworld] [HU] EndingCard shown: KINGPIN

### story2-pass1.log

- `story2-pass1.log:626` — [20:41:44.681] [Hyland Underworld] [HU] Act 4 complete. Act = 5
- `story2-pass1.log:1041` — [20:42:19.085] [Hyland Underworld] [HU] EndingCard shown: CLEAN EXIT

### story3-pass1.log

- `story3-pass1.log:567` — [20:44:42.900] [Hyland Underworld] [HU] Act 4 complete. Act = 5
- `story3-pass1.log:687` — [20:45:06.024] [Hyland Underworld] [HU] EndingCard shown: INFORMANT

### systems2.log

- `systems2.log:485` — [21:24:00.925] [Hyland Underworld] [HU] FeatureSync: audit PASS transaction=stash.hide:molly:2 cash=100000->100000 safeUnits=2; duplicate had no effect pending=0
- `systems2.log:491` — [21:24:01.933] [Hyland Underworld] [HU] FeatureSync: audit PASS transaction=stash.take cash=100000->100000 safeUnits=0; duplicate had no effect pending=0
- `systems2.log:494` — [21:24:02.941] [Hyland Underworld] [HU] Net: audit PASS out-of-order assembly, duplicate suppression, invalid header rejection
- `systems2.log:496` — [21:24:03.946] [Hyland Underworld] [HU] FeatureSync: audit PASS solo RPC rejected; invalid guest bonus kept host cash=100000, reserve=100
- `systems2.log:543` — [21:24:11.233] [Hyland Underworld] [HU] LabMixes: test molly + energydrink = Rave Fuel  [Euphoric, Energizing, Athletic, Electrifying] value 133->211 native=MDMA
- `systems2.log:603` — [21:24:11.250] [Hyland Underworld] [HU] LabMixes: test Rave Fuel + viagor = Afterparty Fever  [Bright-Eyed, Energizing, Sneaky, Electrifying, Tropic Thunder] value 211->268 native=MDMA
- `systems2.log:604` — [21:24:11.250] [Hyland Underworld] [HU] LabMixes: test Rave Fuel + addy = Strobe Prophet  [Euphoric, Energizing, Athletic, Electrifying, Thought-Provoking] value 211->253 native=MDMA
- `systems2.log:616` — [21:24:11.254] [Hyland Underworld] [HU] Audit mixes evaluated=73
- `systems2.log:716` — [21:25:03.075] [Hyland Underworld] [HU] Coop: LabDemand parity verify cust=sam_thompson prod=hyland:products/molly unlocked=True listed=True aff=0.45 enj=0.565 block=eligible counter=True
- `systems2.log:722` — [21:25:06.083] [Hyland Underworld] [HU] DT counts: (none)
- `systems2.log:743` — [21:25:08.941] [HU] Turf: contract price bonus customer=jessi_waters region=Northtown 245->274 (+12 %)
- `systems2.log:769` — [21:25:13.999] [HU] Turf: contract price bonus customer=kyle_cooley region=Northtown 155->174 (+12 %)
- `systems2.log:816` — [21:25:19.902] [HU] Turf: contract price bonus customer=sam_thompson region=Northtown 75->84 (+12 %)
- `systems2.log:844` — [21:25:23.254] [Hyland Underworld] [HU] Coop: LabDemand parity verify cust=sam_thompson prod=hyland:products/molly unlocked=True listed=True aff=0.45 enj=0.565 block=eligible counter=True
- `systems2.log:1037` — [21:26:09.580] [Hyland Underworld] [HU] Text from Vince Marlow: Heads up: Redline Outfit is contesting Northtown. Push back or lose your price bonus.
- `systems2.log:1171` — [21:26:36.852] [Hyland Underworld] [HU] FeatureSync: audit PASS transaction=rave.sell:molly cash=96052->96432 safeUnits=0; duplicate had no effect pending=0
- `systems2.log:1184` — [21:26:40.706] [HU] Turf: contract price bonus customer=kathy_henderson region=Northtown 160->179 (+12 %)
- `systems2.log:1246` — [21:27:00.631] [HU] Turf: contract price bonus customer=mick_lubbin region=Northtown 70->78 (+12 %)
- `systems2.log:1613` — [21:28:12.692] [Hyland Underworld] [HU] Police: moved revived officer Officer Green from (-44.9,-2.1,35.9) to station (13.1,0.7,38.0) (pre-revive-sleep)
- `systems2.log:1617` — [21:28:38.734] [Hyland Underworld] [HU] Police: post-sleep check dailySummaryWasOpen=True rankUpWasOpen=False sleepInProgress=True nearOfficers15m=1 pursuit=None arrested=False
- `systems2.log:1668` — [21:29:05.592] [HU] Turf: contract price bonus customer=austin_steiner region=Northtown 135->151 (+12 %)
- `systems2.log:1718` — [21:29:33.868] [Hyland Underworld] [HU] DT counts: greencrack=2, hyland:products/molly=1, meth=1, ogkush=2

### drugs-final.log

- `drugs-final.log:580` — [21:42:55.581] [Hyland Underworld] [HU] hu_look status: held=hyland:products/molly, quantity=4
- `drugs-final.log:662` — [21:43:22.780] [Hyland Underworld] [HU] hu_look status: held=hyland:products/ketamine, quantity=4
- `drugs-final.log:741` — [21:43:47.913] [Hyland Underworld] [HU] hu_look status: held=hyland:products/xanax, quantity=4
- `drugs-final.log:823` — [21:44:13.054] [Hyland Underworld] [HU] hu_look status: held=hyland:products/oxy, quantity=4
- `drugs-final.log:908` — [21:44:38.217] [Hyland Underworld] [HU] hu_look status: held=hyland:products/lean, quantity=4
- `drugs-final.log:1012` — [21:45:04.487] [Hyland Underworld] [HU] hu_look status: held=hyland:products/crack, quantity=4
- `drugs-final.log:1104` — [21:45:30.645] [Hyland Underworld] [HU] hu_look status: held=hyland:products/tar, quantity=4
- `drugs-final.log:1183` — [21:45:55.765] [Hyland Underworld] [HU] hu_look status: held=hyland:products/blotter, quantity=4
- `drugs-final.log:1266` — [21:46:21.920] [Hyland Underworld] [HU] hu_look status: held=hyland:products/dmt, quantity=4
- `drugs-final.log:1355` — [21:46:48.083] [Hyland Underworld] [HU] hu_look status: held=hyland:products/pcp, quantity=4
- `drugs-final.log:1383` — [21:47:02.222] [HU] DrugConsume: cancelled before unequip; no inventory committed
- `drugs-final.log:1433` — [21:47:26.610] [Hyland Underworld] [HU] Consumables: drink hyland:water_bottle qty 5 -> 4
- `drugs-final.log:1470` — [21:47:42.828] [Hyland Underworld] [HU] Consumables: gum consumed (before=5, now=4)
- `drugs-final.log:1509` — [21:48:02.699] [Hyland Underworld] [HU] Consumables: drink hyland:coffee qty 5 -> 4
- `drugs-final.log:1547` — [21:48:20.763] [Hyland Underworld] [HU] Consumables: drink hyland:energy_drink qty 5 -> 4
- `drugs-final.log:1583` — [21:48:34.802] [Hyland Underworld] [HU] DrugNeeds: Downer overdose collapse triggered!
- `drugs-final.log:1588` — [21:48:36.969] [Hyland Underworld] [HU] Consumables: narcan consumed (before=5, now=4)
- `drugs-final.log:1624` — [21:48:55.028] [Hyland Underworld] [HU] Consumables: recovery_snack consumed (before=5, now=4)
- `drugs-final.log:1664` — [21:49:15.065] [Hyland Underworld] [HU] Consumables: drink hyland:herbal_tea qty 5 -> 4
- `drugs-final.log:1695` — [21:49:29.157] [Hyland Underworld] [HU] Consumables: narcan consumed (before=5, now=4)
- `drugs-final.log:1722` — [21:49:46.031] [Hyland Underworld] [HU] DrugNeeds: Downer overdose collapse triggered!
- `drugs-final.log:1732` — [21:50:19.890] [Hyland Underworld] [HU] DrugNeeds status: hydration=100.0% jaw=0.00 gum=0s kHole=0.00 drowsy=0.00 od=0.00 leanSed=0.00 bpm=72 crash=0s badTrip=0.00 blackout=0.00 alive=False
- `drugs-final.log:1735` — [21:50:20.897] [Hyland Underworld] [HU] Autotest: done

### persistence.log

- `persistence.log:457` — [21:52:04.336] [Hyland Underworld] [HU] Audit station created mixingstation initialized=True property=Docks Warehouse pos=(-86.82, -2.22, -38.71)
- `persistence.log:458` — [21:52:04.361] [Hyland Underworld] [HU] Audit station created chemistrystation initialized=True property=Docks Warehouse pos=(-88.12, -2.22, -39.46)
- `persistence.log:459` — [21:52:04.384] [Hyland Underworld] [HU] Audit station created hyland:pill_press initialized=True property=Docks Warehouse pos=(-89.42, -2.22, -40.21)
- `persistence.log:460` — [21:52:04.412] [Hyland Underworld] [HU] Audit station created hyland:tar_still initialized=True property=Docks Warehouse pos=(-90.72, -2.22, -40.96)
- `persistence.log:461` — [21:52:04.437] [Hyland Underworld] [HU] Audit station created hyland:blotter_dryer initialized=True property=Docks Warehouse pos=(-86.07, -2.22, -40.01)
- `persistence.log:462` — [21:52:04.465] [Hyland Underworld] [HU] Audit station created hyland:ket_evaporator initialized=True property=Docks Warehouse pos=(-87.37, -2.22, -40.76)
- `persistence.log:463` — [21:52:04.489] [Hyland Underworld] [HU] Audit station created hyland:bar_press initialized=True property=Docks Warehouse pos=(-88.67, -2.22, -41.51)
- `persistence.log:464` — [21:52:04.518] [Hyland Underworld] [HU] Audit station created hyland:oxy_tablet_press initialized=True property=Docks Warehouse pos=(-89.97, -2.22, -42.26)
- `persistence.log:465` — [21:52:04.546] [Hyland Underworld] [HU] Audit station created hyland:syrup_mixer initialized=True property=Docks Warehouse pos=(0.00, 0.00, 0.00)
- `persistence.log:466` — [21:52:04.573] [Hyland Underworld] [HU] Audit station created hyland:crack_cooker initialized=True property=Docks Warehouse pos=(0.00, 0.00, 0.00)
- `persistence.log:467` — [21:52:04.601] [Hyland Underworld] [HU] Audit station created hyland:dmt_extractor initialized=True property=Docks Warehouse pos=(0.00, 0.00, 0.00)
- `persistence.log:468` — [21:52:04.628] [Hyland Underworld] [HU] Audit station created hyland:pcp_reactor initialized=True property=Docks Warehouse pos=(0.00, 0.00, 0.00)
- `persistence.log:502` — [21:52:15.850] [Hyland Underworld] [HU] DT naming text='Rave Fuel' interactable=False
- `persistence.log:507` — [21:52:18.893] [Hyland Underworld] [HU] DT mix output: op= done=False out=hyland:mix/products/molly/52bcc00c94563eae93ec20b8f8e6aaf2e86f7509acf2668a6ccb3da7ed9a9dbe x1 namingOpen=False
- `persistence.log:528` — [21:52:28.109] [Hyland Underworld] [HU] DT naming text='Afterparty Fever' interactable=False
- `persistence.log:529` — [21:52:28.110] [S1API (Forked by Bars)] [HU] LabMixes: curated 'Afterparty Fever' for hyland:mix/products/molly/52bcc00c94563eae93ec20b8f8e6aaf2e86f7509acf2668a6ccb3da7ed9a9dbe + viagor
- `persistence.log:533` — [21:52:31.152] [Hyland Underworld] [HU] DT mix output: op= done=False out=hyland:mix/mix/products/molly/52bcc00c94563eae93ec20b8f8e6aaf2e86f7509acf2668a6ccb3da7ed9a9dbe/169079e1f47c2084ff24cb150a11388cd7cd11b6491a912d22785bae356071e7 x1 namingOpen=False
- `persistence.log:554` — [21:52:40.358] [Hyland Underworld] [HU] DT naming text='Tailpipe Black' interactable=False
- `persistence.log:559` — [21:52:43.398] [Hyland Underworld] [HU] DT mix output: op= done=False out=hyland:mix/products/tar/0480c7772ce398a6947b460dadc45bdc35ebf75b6f2ec145062e00a7ef5cbf15 x1 namingOpen=False
- `persistence.log:577` — [21:52:52.592] [Hyland Underworld] [HU] DT naming text='Thick Dick' interactable=True
- `persistence.log:580` — [21:52:55.639] [Hyland Underworld] [HU] DT mix output: op= done=False out=auditstock x1 namingOpen=False
- `persistence.log:1032` — [21:55:02.369] [Hyland Underworld] [HU] Audit PASS safe-drop native quality roundtrip 5->3->5 {"DataType":"ProductItemData","DataVersion":0,"GameVersion":"0.4.7f12","ID":"hyland:products/molly","Quantity":2,"Quality":"Heavenly","PackagingID":""}
- `persistence.log:1042` — [21:55:04.379] [Hyland Underworld] [HU] Audit PASS full/unavailable bag preserved safe drop quantity and native JSON
- `persistence.log:1097` — [21:55:17.537] [Hyland Underworld] [HU] Save requested: True
- `persistence.log:1099` — [21:55:28.569] [Hyland Underworld] [HU] Audit snapshot before: [full JSON in log and audit-*.json]
- `persistence.log:1103` — [21:55:30.576] [Hyland Underworld] [HU] Audit warm reload starting through ExitToMenu(slot5)
- `persistence.log:1415` — [21:56:10.669] [Hyland Underworld] [HU] Audit snapshot warm: [full JSON in log and audit-*.json]

### final-hard.log

- `final-hard.log:128` — [21:57:29.494] [Hyland Underworld] [HU] red-shift: 0 magenta material colours changed
- `final-hard.log:487` — [21:58:34.118] [Hyland Underworld] [HU] Audit snapshot hard: [full JSON in log and audit-*.json]
- `final-hard.log:542` — [21:58:48.661] [Hyland Underworld] [HU] Act 4 complete. Act = 5
- `final-hard.log:894` — [21:59:04.837] [Hyland Underworld] [HU] Act 5 complete. Act = 6
- `final-hard.log:915` — [21:59:08.862] [Hyland Underworld] [HU] EndingCard shown: PRISON
- `final-hard.log:948` — [21:59:29.910] [Hyland Underworld] [HU] Audit burner actual held use=True quantity=3->2 cooldown=48
- `final-hard.log:960` — [21:59:32.929] [Hyland Underworld] [HU] Audit burner actual held use=False quantity=2->2 cooldown=48
- `final-hard.log:1129` — [22:00:05.595] [Hyland Underworld] [HU] Police: moved revived officer Officer Green from (-44.4,-2.1,36.2) to station (13.1,0.7,38.0) (pre-revive-sleep)
- `final-hard.log:1133` — [22:00:31.638] [Hyland Underworld] [HU] Police: post-sleep check dailySummaryWasOpen=True rankUpWasOpen=False sleepInProgress=True nearOfficers15m=0 pursuit=None arrested=False
- `final-hard.log:1135` — [22:00:36.680] [Hyland Underworld] [HU] Police: post-sleep check dailySummaryWasOpen=False rankUpWasOpen=True sleepInProgress=True nearOfficers15m=0 pursuit=None arrested=False
- `final-hard.log:1145` — [22:00:41.834] [Hyland Underworld] [HU] Police: post-sleep check dailySummaryWasOpen=False rankUpWasOpen=False sleepInProgress=False nearOfficers15m=0 pursuit=None arrested=False
- `final-hard.log:1147` — [22:00:47.877] [Hyland Underworld] [HU] Police: post-sleep check dailySummaryWasOpen=False rankUpWasOpen=False sleepInProgress=False nearOfficers15m=0 pursuit=None arrested=False
- `final-hard.log:1171` — [22:01:04.001] [Hyland Underworld] [HU] Audit snapshot fixed-warm-before: [full JSON in log and audit-*.json]
- `final-hard.log:1174` — [22:01:05.012] [Hyland Underworld] [HU] Autotest: done
- `final-hard.log:1194` — [22:01:08.900] [Hyland Underworld] [HU] red-shift: 0 magenta material colours changed
- `final-hard.log:1431` — [22:01:45.216] [Hyland Underworld] [HU] Audit snapshot fixed-warm-after: [full JSON in log and audit-*.json]
- `final-hard.log:1555` — [22:02:15.704] [Hyland Underworld] [HU] Autotest: done

### final-spots.log

- `final-spots.log:465` — [22:05:52.109] [Hyland Underworld] [HU] Audit station created mixingstation initialized=True property=Docks Warehouse grid=28x40 pos=(-86.63, -2.22, -38.03)
- `final-spots.log:466` — [22:05:52.138] [Hyland Underworld] [HU] Audit station created chemistrystation initialized=True property=Docks Warehouse grid=28x40 pos=(-87.50, -2.22, -38.53)
- `final-spots.log:467` — [22:05:52.165] [Hyland Underworld] [HU] Audit station created hyland:pill_press initialized=True property=Docks Warehouse grid=28x40 pos=(-88.37, -2.22, -39.03)
- `final-spots.log:468` — [22:05:52.193] [Hyland Underworld] [HU] Audit station created hyland:tar_still initialized=True property=Docks Warehouse grid=28x40 pos=(-89.23, -2.22, -39.53)
- `final-spots.log:469` — [22:05:52.221] [Hyland Underworld] [HU] Audit station created hyland:blotter_dryer initialized=True property=Docks Warehouse grid=28x40 pos=(-90.10, -2.22, -40.03)
- `final-spots.log:470` — [22:05:52.247] [Hyland Underworld] [HU] Audit station created hyland:ket_evaporator initialized=True property=Docks Warehouse grid=28x40 pos=(-90.97, -2.22, -40.53)
- `final-spots.log:471` — [22:05:52.273] [Hyland Underworld] [HU] Audit station created hyland:bar_press initialized=True property=Docks Warehouse grid=28x40 pos=(-85.88, -2.22, -39.33)
- `final-spots.log:472` — [22:05:52.301] [Hyland Underworld] [HU] Audit station created hyland:oxy_tablet_press initialized=True property=Docks Warehouse grid=28x40 pos=(-86.75, -2.22, -39.83)
- `final-spots.log:473` — [22:05:52.327] [Hyland Underworld] [HU] Audit station created hyland:syrup_mixer initialized=True property=Docks Warehouse grid=28x40 pos=(-87.62, -2.22, -40.33)
- `final-spots.log:474` — [22:05:52.356] [Hyland Underworld] [HU] Audit station created hyland:crack_cooker initialized=True property=Docks Warehouse grid=28x40 pos=(-88.48, -2.22, -40.83)
- `final-spots.log:475` — [22:05:52.385] [Hyland Underworld] [HU] Audit station created hyland:dmt_extractor initialized=True property=Docks Warehouse grid=28x40 pos=(-89.35, -2.22, -41.33)
- `final-spots.log:476` — [22:05:52.412] [Hyland Underworld] [HU] Audit station created hyland:pcp_reactor initialized=True property=Docks Warehouse grid=28x40 pos=(-90.22, -2.22, -41.83)
- `final-spots.log:480` — [22:05:53.434] [Hyland Underworld] [HU] Audit PASS safe-drop native quality roundtrip 5->3->5 {"DataType":"ProductItemData","DataVersion":0,"GameVersion":"0.4.7f12","ID":"hyland:products/molly","Quantity":2,"Quality":"Heavenly","PackagingID":""}
- `final-spots.log:500` — [22:05:55.452] [Hyland Underworld] [HU] Audit PASS full/unavailable bag preserved safe drop quantity and native JSON
- `final-spots.log:1012` — [22:07:07.404] [Hyland Underworld] [HU] Audit snapshot listed-before: [full JSON in log and audit-*.json]
- `final-spots.log:1017` — [22:07:09.412] [Hyland Underworld] [HU] Autotest: done
- `final-spots.log:1288` — [22:07:49.443] [Hyland Underworld] [HU] Audit snapshot listed-after: [full JSON in log and audit-*.json]
- `final-spots.log:1339` — [22:08:01.714] [Hyland Underworld] [HU] Autotest: done

### final-restorelook.log

- `final-restorelook.log:132` — [22:25:00.198] [Hyland Underworld] [HU] UiAudit [menu_home]: checked=12 hitsBelow3=0 below45=1
- `final-restorelook.log:135` — [22:25:03.321] [Hyland Underworld] [HU] UiAudit [menu_continue]: checked=54 hitsBelow3=0 below45=13
- `final-restorelook.log:138` — [22:25:06.438] [Hyland Underworld] [HU] UiAudit [menu_newgame]: checked=54 hitsBelow3=0 below45=13
- `final-restorelook.log:141` — [22:25:09.557] [Hyland Underworld] [HU] UiAudit [menu_settings]: checked=29 hitsBelow3=0 below45=0
- `final-restorelook.log:146` — [22:25:12.680] [Hyland Underworld] [HU] UiAudit [menu_story]: checked=26 hitsBelow3=0 below45=18
- `final-restorelook.log:361` — [22:25:26.267] [Hyland Underworld] [HU] FeatureArt: burner uses native phone meshes=6
- `final-restorelook.log:380` — [22:25:27.048] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-restorelook.log:381` — [22:25:27.060] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-restorelook.log:382` — [22:25:27.069] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-restorelook.log:383` — [22:25:27.079] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-restorelook.log:498` — [22:25:59.044] [Hyland Underworld] [HU] DrugBody shot full_actor_vince: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:501` — [22:26:00.051] [Hyland Underworld] [HU] DrugBody shot full_actor_crew1: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:504` — [22:26:01.052] [Hyland Underworld] [HU] DrugBody shot full_actor_crew2: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:507` — [22:26:02.062] [Hyland Underworld] [HU] DrugBody shot full_actor_crew3: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:510` — [22:26:03.066] [Hyland Underworld] [HU] DrugBody shot full_actor_ben1: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:513` — [22:26:04.068] [Hyland Underworld] [HU] DrugBody shot full_actor_ben2: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:516` — [22:26:05.068] [Hyland Underworld] [HU] DrugBody shot full_actor_det: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:519` — [22:26:06.077] [Hyland Underworld] [HU] DrugBody shot full_actor_stranger: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:522` — [22:26:07.076] [Hyland Underworld] [HU] DrugBody shot full_actor_contact: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:525` — [22:26:08.079] [Hyland Underworld] [HU] DrugBody shot full_actor_plug_dutch: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:528` — [22:26:09.081] [Hyland Underworld] [HU] DrugBody shot full_actor_plug_sable: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:531` — [22:26:10.083] [Hyland Underworld] [HU] DrugBody shot full_actor_plug_mouse: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:534` — [22:26:11.084] [Hyland Underworld] [HU] DrugBody shot full_actor_rival_0: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:537` — [22:26:12.090] [Hyland Underworld] [HU] DrugBody shot full_actor_rival_1: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:540` — [22:26:13.112] [Hyland Underworld] [HU] DrugBody shot full_actor_rival_2: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:543` — [22:26:14.102] [Hyland Underworld] [HU] DrugBody shot full_actor_hire_lookout: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:546` — [22:26:15.105] [Hyland Underworld] [HU] DrugBody shot full_actor_hire_runner: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:549` — [22:26:16.107] [Hyland Underworld] [HU] DrugBody shot full_actor_hire_chemist: eye weights=100.0/100.0 lids=Top: 0.5, Bottom: 0.5 offset=(0.00, 0.00)
- `final-restorelook.log:551` — [22:26:16.808] [Hyland Underworld] [HU] FeatureArt: speaker uses 15 stock meshes from Jukebox_Built
- `final-restorelook.log:552` — [22:26:16.826] [Hyland Underworld] [HU] FeatureArt: speaker uses 15 stock meshes from Jukebox_Built
- `final-restorelook.log:553` — [22:26:16.829] [Hyland Underworld] [HU] FeatureArt: rave guest uses 17 baked stock avatar meshes
- `final-restorelook.log:554` — [22:26:16.831] [Hyland Underworld] [HU] FeatureArt: rave guest uses 28 baked stock avatar meshes
- `final-restorelook.log:555` — [22:26:16.833] [Hyland Underworld] [HU] FeatureArt: rave guest uses 32 baked stock avatar meshes
- `final-restorelook.log:556` — [22:26:16.834] [Hyland Underworld] [HU] FeatureArt: rave guest uses 36 baked stock avatar meshes
- `final-restorelook.log:557` — [22:26:16.836] [Hyland Underworld] [HU] FeatureArt: rave guest uses 30 baked stock avatar meshes
- `final-restorelook.log:558` — [22:26:16.837] [Hyland Underworld] [HU] FeatureArt: rave guest uses 11 baked stock avatar meshes
- `final-restorelook.log:566` — [22:26:22.980] [Hyland Underworld] [HU] hu_look scene -> D:\SteamLibrary\steamapps\common\Schedule I\UserData\HylandUnderworld\shots\final_rave_scene.png
- `final-restorelook.log:575` — [22:26:27.018] [Hyland Underworld] [HU] FeatureArt: shadow officer uses 42 baked stock avatar meshes
- `final-restorelook.log:576` — [22:26:27.018] [Hyland Underworld] [HU] Paranoia: spawned shadow cop #1 at peripheral pos (-148.48, -3.82, 59.92) (non-lethal visual only)
- `final-restorelook.log:577` — [22:26:27.027] [Hyland Underworld] [HU] Paranoia: enabled=True forced=True ghost=True sightings=1 vanishes=0
- `final-restorelook.log:579` — [22:26:29.140] [Hyland Underworld] [HU] hu_look scene -> D:\SteamLibrary\steamapps\common\Schedule I\UserData\HylandUnderworld\shots\final_paranoia_scene.png
- `final-restorelook.log:583` — [22:26:31.148] [Hyland Underworld] [HU] Paranoia: enabled=True forced=False ghost=False sightings=1 vanishes=0
- `final-restorelook.log:608` — [22:26:38.190] [Hyland Underworld] [HU] UiAudit [curfew]: checked=61 hitsBelow3=0 below45=4
- `final-restorelook.log:609` — [22:26:38.191] [Hyland Underworld] [HU] Autotest: done

### systems2.log

- `systems2.log:422` — [21:23:18.022] [Hyland Underworld] [HU] Rivals: spawned Eastgate Syndicate leader 'Nikita Santos' at Downtown (the Corporate Plaza lot, -22%)
- `systems2.log:477` — [21:23:59.899] [Hyland Underworld] [HU] Stashes: safe drop stored 2x hyland:products/molly (raid-proof total=2)
- `systems2.log:478` — [21:23:59.902] [Hyland Underworld] [HU] Stashes: withdrew 2x hyland:products/molly from raid-proof stash
- `systems2.log:481` — [21:24:00.918] [Hyland Underworld] [HU] Stashes: safe drop stored 2x molly (raid-proof total=2)
- `systems2.log:487` — [21:24:01.930] [Hyland Underworld] [HU] Stashes: withdrew 2x hyland:products/molly from raid-proof stash
- `systems2.log:716` — [21:25:03.075] [Hyland Underworld] [HU] Coop: LabDemand parity verify cust=sam_thompson prod=hyland:products/molly unlocked=True listed=True aff=0.45 enj=0.565 block=eligible counter=True
- `systems2.log:725` — [21:25:07.088] [Hyland Underworld] [HU] Plugs: introduced dutch at the Corporate Plaza
- `systems2.log:727` — [21:25:07.090] [Hyland Underworld] [HU] Plugs: introduced mouse at the Corporate Plaza lot
- `systems2.log:728` — [21:25:07.092] [Hyland Underworld] [HU] Plugs: known dutch=True mouse=True sable=True day=1 hour=13 drop='' dutchUsed=0
- `systems2.log:729` — [21:25:07.094] [Hyland Underworld] [HU] Plugs: dutch at the Corporate Plaza: 3x Solvent Naphtha $35, 3x Cyclohexanone $45, 5x DMT $480, 2x Black Coffee $15, 2x Chamomile Tea $20
- `systems2.log:730` — [21:25:07.094] [Hyland Underworld] [HU] Plugs: sable at the Corporate Plaza lot: 5x Black Tar $710, 5x DMT $600, 5x Oxy $525, 5x Crack $490, 2x Narcan Spray $60, 2x Chamomile Tea $20
- `systems2.log:743` — [21:25:08.941] [HU] Turf: contract price bonus customer=jessi_waters region=Northtown 245->274 (+12 %)
- `systems2.log:747` — [21:25:09.126] [Hyland Underworld] [HU] Turf: Downtown 25% -> 19% (Eastgate Syndicate stole a deal)
- `systems2.log:749` — [21:25:09.129] [Hyland Underworld] [HU] Rivals: Eastgate Syndicate undercut lean (-22%) and stole Kathy Henderson in Downtown
- `systems2.log:769` — [21:25:13.999] [HU] Turf: contract price bonus customer=kyle_cooley region=Northtown 155->174 (+12 %)
- `systems2.log:774` — [21:25:14.183] [Hyland Underworld] [HU] Rivals: spawned Docks Kings leader 'Victor Moreno' at Docks (the lot behind Billy's, -16%)
- `systems2.log:775` — [21:25:14.184] [Hyland Underworld] [HU] Turf: Docks 25% -> 19% (Docks Kings stole a deal)
- `systems2.log:777` — [21:25:14.186] [Hyland Underworld] [HU] Rivals: Docks Kings undercut tar (-16%) and stole Austin Steiner in Docks
- `systems2.log:804` — [21:25:18.211] [Hyland Underworld] [HU] Plugs: known dutch=True mouse=True sable=True day=1 hour=13 drop='' dutchUsed=3
- `systems2.log:805` — [21:25:18.211] [Hyland Underworld] [HU] Plugs: dutch at the Corporate Plaza: 3x Solvent Naphtha $35, 3x Cyclohexanone $45, 5x DMT $480, 2x Black Coffee $15, 2x Chamomile Tea $20
- `systems2.log:806` — [21:25:18.211] [Hyland Underworld] [HU] Plugs: sable at the Corporate Plaza lot: 5x Black Tar $710, 5x DMT $600, 5x Oxy $525, 5x Crack $490, 2x Narcan Spray $60, 2x Chamomile Tea $20
- `systems2.log:811` — [21:25:19.220] [Hyland Underworld] [HU] Plugs: Mouse order 10x hyland:products/molly $480, drop at the Pizzeria lot
- `systems2.log:812` — [21:25:19.221] [Hyland Underworld] [HU] Plugs: known dutch=True mouse=True sable=True day=1 hour=13 drop='hyland:products/molly|10|m_pizza|61' dutchUsed=3
- `systems2.log:813` — [21:25:19.221] [Hyland Underworld] [HU] Plugs: dutch at the Corporate Plaza: 3x Solvent Naphtha $35, 3x Cyclohexanone $45, 5x DMT $480, 2x Black Coffee $15, 2x Chamomile Tea $20
- `systems2.log:814` — [21:25:19.221] [Hyland Underworld] [HU] Plugs: sable at the Corporate Plaza lot: 5x Black Tar $710, 5x DMT $600, 5x Oxy $525, 5x Crack $490, 2x Narcan Spray $60, 2x Chamomile Tea $20
- `systems2.log:816` — [21:25:19.902] [HU] Turf: contract price bonus customer=sam_thompson region=Northtown 75->84 (+12 %)
- `systems2.log:828` — [21:25:22.243] [Hyland Underworld] [HU] Plugs: Mouse drop collected 10x hyland:products/molly
- `systems2.log:844` — [21:25:23.254] [Hyland Underworld] [HU] Coop: LabDemand parity verify cust=sam_thompson prod=hyland:products/molly unlocked=True listed=True aff=0.45 enj=0.565 block=eligible counter=True
- `systems2.log:863` — [21:25:26.318] [Hyland Underworld] [HU] Checkpoints: enabled Western & NorthResidential (2 officers)
- `systems2.log:864` — [21:25:26.318] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=False
- `systems2.log:866` — [21:25:27.319] [Hyland Underworld] [HU] Checkpoints: WesternCheckpoint clean (sober)
- `systems2.log:867` — [21:25:27.320] [Hyland Underworld] [HU] Checkpoints test result: clean
- `systems2.log:868` — [21:25:27.320] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=False
- `systems2.log:878` — [21:25:29.333] [Hyland Underworld] [HU] Checkpoints: WesternCheckpoint PASSED (drug=ketamine, bonus=0.12, failP=0.53)
- `systems2.log:879` — [21:25:29.334] [Hyland Underworld] [HU] Checkpoints test result: pass
- `systems2.log:880` — [21:25:29.334] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=True
- `systems2.log:885` — [21:25:30.362] [Hyland Underworld] [HU] Checkpoints test result: fail_arrest
- `systems2.log:886` — [21:25:30.362] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=True
- `systems2.log:893` — [21:25:32.368] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=True
- `systems2.log:972` — [21:25:55.470] [Hyland Underworld] [HU] Checkpoints: 2/4 active, hooked=4, drugActive=False
- `systems2.log:982` — [21:25:59.516] [Hyland Underworld] [HU] Rivals: spawned Redline Outfit leader 'Marco Vance' at Uptown (the Medical Center lot, -14%)
- `systems2.log:992` — [21:26:02.524] [Hyland Underworld] [HU] Turf: Uptown 25% -> 19% (Redline Outfit stole a deal)
- `systems2.log:994` — [21:26:02.528] [Hyland Underworld] [HU] Rivals: Redline Outfit undercut xanax (-14%) and stole Sam Thompson in Uptown
- `systems2.log:1001` — [21:26:04.534] [Hyland Underworld] [HU] Turf: Uptown 19% -> 29% (Scared off Redline Outfit)
- `systems2.log:1003` — [21:26:04.537] [Hyland Underworld] [HU] Rivals: Redline Outfit scared off (+10% Uptown)
- `systems2.log:1008` — [21:26:05.543] [Hyland Underworld] [HU] Rivals: Eastgate Syndicate engaged player in combat
- `systems2.log:1014` — [21:26:06.548] [Hyland Underworld] [HU] Turf: Downtown 19% -> 35% (Beat Eastgate Syndicate)
- `systems2.log:1015` — [21:26:06.550] [Hyland Underworld] [HU] Rivals: Eastgate Syndicate defeated -> +$312, +16% Downtown, out 36h
- `systems2.log:1022` — [21:26:07.559] [Hyland Underworld] [HU] Turf: Docks 19% -> 31% (Reported Docks Kings)
- `systems2.log:1023` — [21:26:07.561] [Hyland Underworld] [HU] Rivals: reported Docks Kings -> out 48h, +12% turf, CaseFile +2
- `systems2.log:1029` — [21:26:08.571] [Hyland Underworld] [HU] Rivals: Docks Kings launched street retaliation ambush
- `systems2.log:1036` — [21:26:09.578] [Hyland Underworld] [HU] Rivals: spawned Redline Outfit leader 'Marco Vance' at Uptown (the Medical Center lot, -14%)
- `systems2.log:1038` — [21:26:09.581] [Hyland Underworld] [HU] Turf: contest started in Northtown
- `systems2.log:1046` — [21:26:10.604] [Hyland Underworld] [HU] Turf: Northtown 70% -> 82% (contest defended)
- `systems2.log:1047` — [21:26:10.609] [Hyland Underworld] [HU] Turf: contest ended defended=True region=Northtown
- `systems2.log:1057` — [21:26:11.626] [Hyland Underworld] [HU] Snitch: seeded customer 'jessi_waters' (Jessi Waters)
- `systems2.log:1059` — [21:26:11.630] [Hyland Underworld] [HU] Snitch: clue #1 sent from jessi_waters (Jessi Waters)
- `systems2.log:1060` — [21:26:11.630] [Hyland Underworld] [HU] Snitch: active=True id='jessi_waters' clues=1 res=active ratGuard=''
- `systems2.log:1067` — [21:26:12.635] [Hyland Underworld] [HU] Snitch: clue #2 sent from jessi_waters (Jessi Waters)
- `systems2.log:1068` — [21:26:12.635] [Hyland Underworld] [HU] Snitch: active=True id='jessi_waters' clues=2 res=active ratGuard=''
- `systems2.log:1071` — [21:26:13.639] [Hyland Underworld] [HU] Snitch: clue #3 sent from jessi_waters (Jessi Waters)
- `systems2.log:1072` — [21:26:13.640] [Hyland Underworld] [HU] Snitch: active=True id='jessi_waters' clues=3 res=active ratGuard=''
- `systems2.log:1077` — [21:26:14.659] [Hyland Underworld] [HU] Snitch: resolved jessi_waters (Jessi Waters) via bribe
- `systems2.log:1078` — [21:26:14.659] [Hyland Underworld] [HU] Snitch: active=False id='jessi_waters' clues=3 res=bribed ratGuard=''
- `systems2.log:1080` — [21:26:15.661] [Hyland Underworld] [HU] Snitch: seeded customer 'jessi_waters' (Jessi Waters)
- `systems2.log:1082` — [21:26:15.663] [Hyland Underworld] [HU] Snitch: clue #1 sent from jessi_waters (Jessi Waters)
- `systems2.log:1083` — [21:26:15.663] [Hyland Underworld] [HU] Snitch: active=True id='jessi_waters' clues=1 res=active ratGuard=''
- `systems2.log:1089` — [21:26:16.670] [Hyland Underworld] [HU] Snitch: resolved jessi_waters (Jessi Waters) via scare
- `systems2.log:1090` — [21:26:16.670] [Hyland Underworld] [HU] Snitch: active=False id='jessi_waters' clues=1 res=scared ratGuard=''
- `systems2.log:1092` — [21:26:17.677] [Hyland Underworld] [HU] Snitch: seeded customer 'jessi_waters' (Jessi Waters)
- `systems2.log:1094` — [21:26:17.679] [Hyland Underworld] [HU] Snitch: clue #1 sent from jessi_waters (Jessi Waters)
- `systems2.log:1095` — [21:26:17.679] [Hyland Underworld] [HU] Snitch: active=True id='jessi_waters' clues=1 res=active ratGuard=''
- `systems2.log:1101` — [21:26:18.689] [Hyland Underworld] [HU] Snitch: resolved jessi_waters (Jessi Waters) via cutoff
- `systems2.log:1102` — [21:26:18.689] [Hyland Underworld] [HU] Snitch: active=False id='jessi_waters' clues=1 res=cutoff ratGuard=''
- `systems2.log:1105` — [21:26:19.700] [Hyland Underworld] [HU] Stashes: clue sent for st_billy (Billy's Loading Crate) at (-54.80, -2.50, -79.20)
- `systems2.log:1120` — [21:26:21.721] [Hyland Underworld] [HU] Stashes: looted st_billy (Billy's Loading Crate) -> +$380, 3x alprazolam_powder
- `systems2.log:1155` — [21:26:29.828] [Hyland Underworld] [HU] Rave: active=True name='REDLINE SESSION' spot='w_west' style=ketamine sales=0
- `systems2.log:1158` — [21:26:30.831] [Hyland Underworld] [HU] Rave: active=True name='REDLINE SESSION' spot='w_west' style=ketamine sales=0
- `systems2.log:1164` — [21:26:35.842] [Hyland Underworld] [HU] Rave: active=True name='REDLINE SESSION' spot='w_west' style=ketamine sales=2
- `systems2.log:1174` — [21:26:37.856] [Hyland Underworld] [HU] Rave: active=False name='REDLINE SESSION' spot='w_west' style=ketamine sales=4
- `systems2.log:1184` — [21:26:40.706] [HU] Turf: contract price bonus customer=kathy_henderson region=Northtown 160->179 (+12 %)
- `systems2.log:1228` — [21:26:59.014] [Hyland Underworld] [HU] Stashes: safe drop stored 5x molly (raid-proof total=5)
- `systems2.log:1246` — [21:27:00.631] [HU] Turf: contract price bonus customer=mick_lubbin region=Northtown 70->78 (+12 %)
- `systems2.log:1261` — [21:27:03.245] [Hyland Underworld] [HU] Jobs: start chemist (The Chemist)
- `systems2.log:1262` — [21:27:03.245] [Hyland Underworld] [HU] Jobs: active='chemist' step=0 due=0 clock=29 thugs='' entry='' plan='' done='' income=
- `systems2.log:1263` — [21:27:03.302] [Hyland Underworld] [HU] Jobs: chemist step 0
- `systems2.log:1273` — [21:27:04.262] [Hyland Underworld] [HU] Jobs: chemist finished (J.chem.saved)
- `systems2.log:1274` — [21:27:04.262] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist' income=
- `systems2.log:1277` — [21:27:05.265] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist' income=
- `systems2.log:1279` — [21:27:06.269] [Hyland Underworld] [HU] Jobs: start reporter (Front Page)
- `systems2.log:1280` — [21:27:06.269] [Hyland Underworld] [HU] Jobs: active='reporter' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist' income=
- `systems2.log:1281` — [21:27:06.322] [Hyland Underworld] [HU] Jobs: reporter step 0
- `systems2.log:1287` — [21:27:07.275] [Hyland Underworld] [HU] Jobs: reporter finished ()
- `systems2.log:1288` — [21:27:07.275] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter' income=
- `systems2.log:1292` — [21:27:08.278] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter' income=
- `systems2.log:1294` — [21:27:09.281] [Hyland Underworld] [HU] Jobs: start heist (Stolen Goods)
- `systems2.log:1295` — [21:27:09.281] [Hyland Underworld] [HU] Jobs: active='heist' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter' income=
- `systems2.log:1296` — [21:27:09.331] [Hyland Underworld] [HU] Jobs: heist step 0
- `systems2.log:1309` — [21:27:10.289] [Hyland Underworld] [HU] Jobs: heist finished (J.heist.back)
- `systems2.log:1310` — [21:27:10.289] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist' income=
- `systems2.log:1313` — [21:27:11.295] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist' income=
- `systems2.log:1315` — [21:27:12.297] [Hyland Underworld] [HU] Jobs: start copycat (Copycat)
- `systems2.log:1316` — [21:27:12.298] [Hyland Underworld] [HU] Jobs: active='copycat' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist' income=
- `systems2.log:1317` — [21:27:12.350] [Hyland Underworld] [HU] Jobs: copycat step 0
- `systems2.log:1326` — [21:27:13.308] [Hyland Underworld] [HU] Jobs: copycat finished (J.copy.won)
- `systems2.log:1327` — [21:27:13.308] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat' income=
- `systems2.log:1331` — [21:27:14.311] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat' income=
- `systems2.log:1333` — [21:27:15.316] [Hyland Underworld] [HU] Jobs: start debt (Bad Debt)
- `systems2.log:1334` — [21:27:15.317] [Hyland Underworld] [HU] Jobs: active='debt' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat' income=
- `systems2.log:1335` — [21:27:15.365] [Hyland Underworld] [HU] Jobs: debt step 0
- `systems2.log:1345` — [21:27:16.326] [Hyland Underworld] [HU] Jobs: debt finished (J.debt.collected)
- `systems2.log:1346` — [21:27:16.326] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt' income=
- `systems2.log:1349` — [21:27:17.333] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt' income=
- `systems2.log:1351` — [21:27:18.338] [Hyland Underworld] [HU] Jobs: start courier (The Package)
- `systems2.log:1352` — [21:27:18.338] [Hyland Underworld] [HU] Jobs: active='courier' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt' income=
- `systems2.log:1353` — [21:27:18.387] [Hyland Underworld] [HU] Jobs: courier step 0
- `systems2.log:1359` — [21:27:19.344] [Hyland Underworld] [HU] Jobs: courier finished ()
- `systems2.log:1360` — [21:27:19.344] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier' income=
- `systems2.log:1364` — [21:27:20.349] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier' income=
- `systems2.log:1366` — [21:27:21.356] [Hyland Underworld] [HU] Jobs: start skim (Skimming)
- `systems2.log:1367` — [21:27:21.356] [Hyland Underworld] [HU] Jobs: active='skim' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier' income=
- `systems2.log:1368` — [21:27:21.406] [Hyland Underworld] [HU] Jobs: skim step 0
- `systems2.log:1378` — [21:27:22.366] [Hyland Underworld] [HU] Jobs: skim finished (J.skim.won)
- `systems2.log:1379` — [21:27:22.366] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim' income=
- `systems2.log:1382` — [21:27:23.369] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim' income=
- `systems2.log:1384` — [21:27:24.373] [Hyland Underworld] [HU] Jobs: start witness (The Witness)
- `systems2.log:1385` — [21:27:24.373] [Hyland Underworld] [HU] Jobs: active='witness' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim' income=
- `systems2.log:1386` — [21:27:24.423] [Hyland Underworld] [HU] Jobs: witness step 0
- `systems2.log:1392` — [21:27:25.380] [Hyland Underworld] [HU] Jobs: witness finished ()
- `systems2.log:1393` — [21:27:25.380] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness' income=
- `systems2.log:1397` — [21:27:26.386] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness' income=
- `systems2.log:1399` — [21:27:27.395] [Hyland Underworld] [HU] Jobs: start hijack (Hijack)
- `systems2.log:1400` — [21:27:27.395] [Hyland Underworld] [HU] Jobs: active='hijack' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness' income=
- `systems2.log:1401` — [21:27:27.443] [Hyland Underworld] [HU] Jobs: hijack step 0
- `systems2.log:1411` — [21:27:28.403] [Hyland Underworld] [HU] Jobs: hijack finished (J.hij.won)
- `systems2.log:1412` — [21:27:28.403] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack' income=
- `systems2.log:1415` — [21:27:29.408] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack' income=
- `systems2.log:1417` — [21:27:30.411] [Hyland Underworld] [HU] Jobs: start tax (Cartel Tax)
- `systems2.log:1418` — [21:27:30.412] [Hyland Underworld] [HU] Jobs: active='tax' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack' income=
- `systems2.log:1419` — [21:27:30.467] [Hyland Underworld] [HU] Jobs: tax step 0
- `systems2.log:1427` — [21:27:31.417] [Hyland Underworld] [HU] Jobs: tax finished (J.tax.won)
- `systems2.log:1428` — [21:27:31.432] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax' income=
- `systems2.log:1432` — [21:27:32.436] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax' income=
- `systems2.log:1434` — [21:27:33.441] [Hyland Underworld] [HU] Jobs: start rookie (The Rookie)
- `systems2.log:1435` — [21:27:33.441] [Hyland Underworld] [HU] Jobs: active='rookie' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax' income=
- `systems2.log:1436` — [21:27:33.493] [Hyland Underworld] [HU] Jobs: rookie step 0
- `systems2.log:1443` — [21:27:34.449] [Hyland Underworld] [HU] Jobs: rookie finished ()
- `systems2.log:1444` — [21:27:34.450] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax,rookie' income=
- `systems2.log:1447` — [21:27:35.453] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax,rookie' income=
- `systems2.log:1449` — [21:27:36.456] [Hyland Underworld] [HU] Jobs: start fight (Fight Night)
- `systems2.log:1450` — [21:27:36.457] [Hyland Underworld] [HU] Jobs: active='fight' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax,rookie' income=
- `systems2.log:1451` — [21:27:36.504] [Hyland Underworld] [HU] Jobs: fight step 0
- `systems2.log:1460` — [21:27:37.462] [Hyland Underworld] [HU] Jobs: fight finished (J.fight.won)
- `systems2.log:1461` — [21:27:37.463] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax,rookie,fight' income=
- `systems2.log:1465` — [21:27:38.466] [Hyland Underworld] [HU] Jobs: active='' step=0 due=0 clock=29 thugs='' entry='' plan='' done='chemist,reporter,heist,copycat,debt,courier,skim,witness,hijack,tax,rookie,fight' income=
- `systems2.log:1467` — [21:27:39.470] [Hyland Underworld] [HU] Side event: bribe (value 650)
- `systems2.log:1476` — [21:27:40.484] [Hyland Underworld] [HU] Side event bribe: choice 0 -> pay
- `systems2.log:1480` — [21:27:41.490] [Hyland Underworld] [HU] Side event: patrol (value 0)
- `systems2.log:1487` — [21:27:43.497] [Hyland Underworld] [HU] Side event: bigorder (value 750)
- `systems2.log:1497` — [21:27:44.506] [Hyland Underworld] [HU] Side event bigorder: choice 0 -> take
- `systems2.log:1501` — [21:27:45.514] [Hyland Underworld] [HU] Side event: snitch (value 200)
- `systems2.log:1510` — [21:27:46.522] [Hyland Underworld] [HU] Side event snitch: choice 0 -> pay
- `systems2.log:1514` — [21:27:47.532] [Hyland Underworld] [HU] Side event: shipment (value 600)
- `systems2.log:1521` — [21:27:49.537] [Hyland Underworld] [HU] Side event: lawyer (value 900)
- `systems2.log:1530` — [21:27:50.547] [Hyland Underworld] [HU] Side event lawyer: choice 0 -> pay
- `systems2.log:1534` — [21:27:51.555] [Hyland Underworld] [HU] Side event: mugging (value 100)
- `systems2.log:1542` — [21:27:52.560] [Hyland Underworld] [HU] Side event mugging: choice 0 -> hunt_win
- `systems2.log:1546` — [21:27:53.563] [Hyland Underworld] [HU] Side event: rival (value 0)
- `systems2.log:1553` — [21:27:55.572] [Hyland Underworld] [HU] Side event: gamble (value 450)
- `systems2.log:1561` — [21:27:56.583] [Hyland Underworld] [HU] Side event gamble: choice 0 -> lose
- `systems2.log:1565` — [21:27:57.591] [Hyland Underworld] [HU] Side event: gift (value 400)
- `systems2.log:1572` — [21:27:59.597] [Hyland Underworld] [HU] Side event: press (value 0)
- `systems2.log:1599` — [21:28:06.626] [Hyland Underworld] [HU] Checkpoints: 1/4 active, hooked=4, drugActive=False
- `systems2.log:1668` — [21:29:05.592] [HU] Turf: contract price bonus customer=austin_steiner region=Northtown 135->151 (+12 %)
- `systems2.log:1686` — [21:29:15.471] [Hyland Underworld] [HU] Side event: gift (value 400)
- `systems2.log:1713` — [21:29:31.829] [Hyland Underworld] [HU] Turf: Uptown 29% -> 27% (Redline Outfit pushed product)

### final-silhouettes.log

- `final-silhouettes.log:334` — [22:40:37.418] [Hyland Underworld] [HU] FeatureArt: burner uses native phone meshes=6
- `final-silhouettes.log:354` — [22:40:38.159] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-silhouettes.log:355` — [22:40:38.172] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-silhouettes.log:356` — [22:40:38.188] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-silhouettes.log:357` — [22:40:38.199] [Hyland Underworld] [HU] FeatureArt: crate uses 1 stock meshes from Box
- `final-silhouettes.log:448` — [22:41:04.858] [Hyland Underworld] [HU] FeatureArt: speaker uses 15 stock meshes from Jukebox_Built
- `final-silhouettes.log:449` — [22:41:04.878] [Hyland Underworld] [HU] FeatureArt: speaker uses 15 stock meshes from Jukebox_Built
- `final-silhouettes.log:450` — [22:41:04.883] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 29 baked stock avatar meshes
- `final-silhouettes.log:451` — [22:41:04.885] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 28 baked stock avatar meshes
- `final-silhouettes.log:452` — [22:41:04.887] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 32 baked stock avatar meshes
- `final-silhouettes.log:453` — [22:41:04.890] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 36 baked stock avatar meshes
- `final-silhouettes.log:454` — [22:41:04.892] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 30 baked stock avatar meshes
- `final-silhouettes.log:455` — [22:41:04.893] [Hyland Underworld] [HU] FeatureArt: rave silhouette uses 23 baked stock avatar meshes
- `final-silhouettes.log:463` — [22:41:12.038] [Hyland Underworld] [HU] hu_look scene -> D:\SteamLibrary\steamapps\common\Schedule I\UserData\HylandUnderworld\shots\final_rave_scene.png
- `final-silhouettes.log:472` — [22:41:16.085] [Hyland Underworld] [HU] FeatureArt: shadow officer uses 42 baked stock avatar meshes
- `final-silhouettes.log:473` — [22:41:16.085] [Hyland Underworld] [HU] Paranoia: spawned shadow cop #1 at peripheral pos (-137.24, -3.88, 61.75) (non-lethal visual only)
- `final-silhouettes.log:474` — [22:41:16.095] [Hyland Underworld] [HU] Paranoia: enabled=True forced=True ghost=True sightings=1 vanishes=0
- `final-silhouettes.log:476` — [22:41:18.198] [Hyland Underworld] [HU] hu_look scene -> D:\SteamLibrary\steamapps\common\Schedule I\UserData\HylandUnderworld\shots\final_paranoia_scene.png
- `final-silhouettes.log:478` — [22:41:19.205] [Hyland Underworld] [HU] Paranoia: enabled=True forced=False ghost=False sightings=1 vanishes=0
- `final-silhouettes.log:486` — [22:41:20.213] [Hyland Underworld] [HU] Autotest: done

## Root causes and source fixes

| Source location | Correction |
|---|---|
| `src/HylandUnderworld/QuestGuard.cs:95` | Reflection returned native wrappers; safe native quest conversion and per-load creation cache reset. |
| `src/HylandUnderworld/PhoneStyle.cs:319` | Native RectTransform cast, off-screen phone theme/contrast scans, counteroffer UI creation, map art preservation and label visibility. |
| `src/HylandUnderworld/Lab/LabMixes.cs:244` | Native mixer cast and safe custom native-type bridge; real curated naming confirmed through station RPC. |
| `src/HylandUnderworld/Lab/LabArt.cs:203` | Shader-property type checks prevent treating texture properties as colors; held bottles/phone fitted after native viewmodel updates; machine preview-only guides/contents excluded. |
| `src/HylandUnderworld/MainMenuRedesign.cs:197` | Menu colour grading now excludes persistent gameplay presentation caches. |
| `src/HylandUnderworld/SubScreens.cs:215` | Save names and act badges use reserved columns with ellipsis; no measured-width overlap after native name refresh. |
| `src/HylandUnderworld/Features/CustomerFavs.cs:91` | Customer intel moved inside its panel below stock spending fields, with separate three-line layout. |
| `src/HylandUnderworld/Features/MixBookApp.cs:236` | Locked-recipe information retains readable opacity. |
| `src/HylandUnderworld/Discoveries.cs:332` | Locked discoveries retain readable text. |
| `src/HylandUnderworld/UiAudit.cs:42` | Contrast checker includes the real off-screen phone canvases and deduplicates graphics. |
| `src/HylandUnderworld/Core.cs:33` | Explicit scene/preload cleanup for persistent ending card, HUD/UI references, queues, callbacks, network fragments and timers; old Tick(false) cleanup was bypassed by Core early return. |
| `src/HylandUnderworld/StoryState.cs:51` | Shared state facade rejects guest writes; validated snapshot replacement remains separate. |
| `src/HylandUnderworld/Commands.cs:44` | Story/time/seed/roll commands are host-only. |
| `src/HylandUnderworld/HuKnockRat.cs:12` | Shared NPC knockout debug command rejects guests. |
| `src/HylandUnderworld/Net/Net.cs:26` | Detach receiver on reset; bounded/expiring fragment buffers, channel-scoped assembly, completed-message dedup, conservative UTF-8 payload sizes. |
| `src/HylandUnderworld/Net/StorySync.cs:75` | Clear choice/actor/text throttles and dedup state at reload. |
| `src/HylandUnderworld/Net/JobsRaidsSync.cs:35` | Unknown lobby owner is rejected rather than trusting first sender; job/raid tokens prevent stale choices. |
| `src/HylandUnderworld/Net/CashSync.cs:14` | Guest cash baseline reset; mod awards resync goals before the next poll. |
| `src/HylandUnderworld/CaseFile.cs:20` | Stored native UnityActions detach on reload; reset wanted/notice caches. |
| `src/HylandUnderworld/Features/FeatureTransactions.cs:110` | Requester resources are reserved/refunded separately from host wallet; request IDs, replay ledger, seed/host scope and cumulative bag-capacity checks. |
| `src/HylandUnderworld/Features/Stashes.cs:147` | Deposit actual native inventory; serialize quantity/quality/packaging; retain safe contents when withdrawal cannot fit; runner consumes matching serialized batches. |
| `src/HylandUnderworld/Features/BurnerPhone.cs:99` | Independent prompt ID, native phone visual and actual inventory removal, with cooldown validation. |
| `src/HylandUnderworld/Features/Raves.cs:167` | Sales consume actual eligible club drugs, require venue proximity and return 2x market payout to the requester. |
| `src/HylandUnderworld/Features/FeatureArt.cs:83` | Stock prop/avatar geometry replaces primitive placeholders; current mesh bounds avoid stale renderer bounds and oversized copied figures; rigid accessories included. |
| `src/HylandUnderworld/Features/Overdose.cs:29` | Per-player, expiring revive tokens, range/sender/target checks, actual Narcan use; NPC risk restricted to custom/toxic products. |
| `src/HylandUnderworld/PoliceFix.cs:126` | Sleep/summary protection follows the pursued player; nearest-station relocation occurs before officer revival, with duplicate warp guard. |
| `src/HylandUnderworld/Lab/DrugConsume.cs:353` | Cancel custom sequence before native Unequip can StopCoroutine(null); no pre-mouth inventory commit. |
| `src/HylandUnderworld/Lab/Consumables.cs:268` | Private prompt asset/ID prevents stale Chew prompts on later drinks. |
| `src/HylandUnderworld/Lab/Plugs.cs:32` | Validate quantity, affordability and capacity before advancing daily stock accounting. |
| `src/HylandUnderworld/Lab/LabDemand.cs:70` | Owned-region 12% bonus is applied to actual direct native contracts; scoped taste/stock filtering and offered-contract test frame. |
| `src/HylandUnderworld/Autotest.cs:85` | Explicit autoload slot fails closed and never falls back to another owner save; staged captures wait for end-of-frame. |
| `src/HylandUnderworld/AuditDiagnostics.cs:146` | Disposable-save helpers cover native station creation, stash quality/capacity, snapshots, UI routes and slot-5-only warm reload. |
| `src/HylandUnderworld/DebugTests.cs:203` | Station verification uses the native unknown-mix discovery/naming flow and guards unopened interfaces. |
| `src/HylandUnderworld/Lab/StationRules.cs:96` | Dedicated machine recipes respect the matching formula lock: PCP locked count 0, unlocked count 1. |
| `src/HylandUnderworld/Lab/DrugBodyDebug.cs:58` | Actor/body capture excludes native impostor and shadow-only geometry; restores original layers and visibility. |
| `src/HylandUnderworld/Lab/LabCommands.cs:127` | Parked avatar portraits wait for native animation with temporary animation/culling state restored afterwards. |
| `src/HylandUnderworld/Features/FeatureArt.cs:77` | Shadow officer uses a uniform dark material for skinned and rigid parts; horizontal donors and impostors are excluded. |
| `src/HylandUnderworld/HudWidgets.cs:86` | Curfew warning colour is refreshed after stock HUD.Update, retaining readable DangerText instead of the native dim red. Core.OnLateUpdate invokes it. |
| `src/HylandUnderworld/Features/FeatureArt.cs:30` | Preserve native renderer and per-material property blocks when copying stock visuals, including composed avatar clothing/skin textures; shadow copies intentionally use uniform dark material instead. |
| `src/HylandUnderworld/Features/Raves.cs:115` | The original six silhouette dancers use correctly scaled native avatar geometry with a uniform theme tint, avoiding incomplete flattened face/clothing details. |

Act1..6 Start paths also enforce host authority. Act6 completion clears a stale pending offer. Turf contest resolution, rave stop and shared checkpoint enable are host-only. Local visual/Narcan/cash/inventory paths remain player-local where required.

## Persistence comparison

### persistence-comparison.json

```json
[
  {
    "before": "audit-before.json",
    "after": "audit-warm.json",
    "equal": true,
    "differentFields": [],
    "nativeMixes": [
      "Afterparty Fever",
      "Audit Stock",
      "Rave Fuel",
      "Tailpipe Black"
    ],
    "listed": [],
    "safeUnits": 2,
    "pendingOffer": "A4.bribe"
  },
  {
    "before": "audit-before.json",
    "after": "audit-hard.json",
    "equal": true,
    "differentFields": [],
    "nativeMixes": [
      "Afterparty Fever",
      "Audit Stock",
      "Rave Fuel",
      "Tailpipe Black"
    ],
    "listed": [],
    "safeUnits": 2,
    "pendingOffer": "A4.bribe"
  },
  {
    "before": "audit-fixed-warm-before.json",
    "after": "audit-fixed-warm-after.json",
    "equal": true,
    "differentFields": [],
    "nativeMixes": [
      "Afterparty Fever",
      "Audit Stock",
      "Rave Fuel",
      "Tailpipe Black"
    ],
    "listed": [],
    "safeUnits": 2,
    "pendingOffer": ""
  },
  {
    "before": "audit-listed-before.json",
    "after": "audit-listed-after.json",
    "equal": true,
    "differentFields": [],
    "nativeMixes": [
      "Afterparty Fever",
      "Audit Stock",
      "Rave Fuel",
      "Tailpipe Black"
    ],
    "listed": [
      "hyland:products/molly",
      "hyland:products/tar"
    ],
    "safeUnits": 2,
    "pendingOffer": "A5.off"
  }
]
```

### final-delivery.json

```json
{
    "At":  "2026-12-05T22:42:19.4718767+01:00",
    "Restoration":  {
                        "At":  "2026-12-05T22:41:40.1712374+01:00",
                        "BackupVerified":  {
                                               "Slot":  "SaveGame_5",
                                               "Files":  46,
                                               "Exact":  true,
                                               "Differences":  [

                                                               ]
                                           },
                        "Slots":  [
                                      {
                                          "Slot":  "SaveGame_5",
                                          "Files":  46,
                                          "Exact":  true,
                                          "Differences":  [

                                                          ]
                                      },
                                      {
                                          "Slot":  "SaveGame_1",
                                          "Files":  46,
                                          "Exact":  true,
                                          "Differences":  [

                                                          ]
                                      },
                                      {
                                          "Slot":  "SaveGame_1_ready",
                                          "Files":  46,
                                          "Exact":  true,
                                          "Differences":  [

                                                          ]
                                      }
                                  ],
                        "PlayerPrefsExact":  true,
                        "HistoryExact":  true,
                        "GameClosed":  true,
                        "AutotestAbsent":  true,
                        "LiveAbsent":  true,
                        "BackupRetained":  true
                    },
    "Installer":  "<Downloads>\\HylandUnderworld-Installer-2026.12.05-2241-58C8A932.zip",
    "Dist":  "<Repo>\\dist\\HylandUnderworld-Installer-2026.12.05-2241-58C8A932.zip",
    "Bytes":  97431330,
    "ZipSHA256":  "47138552537642797D0DDBCCB3E18CF6149A8FB2682D63D08DCCAB47D8CC66DC",
    "BuiltDLLSHA256":  "58C8A932D5C54A5FF307997B636046FBC7D7F027F75516F10E0037813DDC3FD6",
    "DeployedDLLSHA256":  "58C8A932D5C54A5FF307997B636046FBC7D7F027F75516F10E0037813DDC3FD6",
    "BundledDLLSHA256":  "58C8A932D5C54A5FF307997B636046FBC7D7F027F75516F10E0037813DDC3FD6",
    "DLLHashesMatch":  true,
    "DownloadsZipMatches":  true,
    "OldDownloadsInstallersRemoved":  [
                                          "HylandUnderworld-Installer-2026.12.05-2227-1A81F8D0.zip"
                                      ],
    "DownloadsInstallerCount":  1,
    "GameClosed":  true
}

```

## Captures and visual inspection

Captures are game-generated PNGs. The copies in `full-audit-2026-12-05/captures/` preserve the evidence independently of later game runs. The capture manifest records hashes and paths. Only the explicitly opened images listed in the inspection ledger establish visual evidence.

See `opened-captures.txt` for inspected filenames and `capture-manifest.json` for retained files. Reproduction captures with station overlays, underground camera positions, oversized props, or a death screen during a war are retained as failures and superseded; they are not claimed as visual passes.

### Representative opened evidence

| Check | PNG under full-audit-2026-12-05/captures/ |
|---|---|
| Four endings | audit_s1_ending_kingpin.png; audit_s2_ending_exit.png; audit_s3_ending_informant.png; persist_prison.png |
| Native recipe outputs | persist_mix_single.png; persist_mix_chain.png; persist_mix_tar.png; persist_mix_stock.png |
| Formula lock | final_recipe_locked.png; final_recipe_unlocked.png |
| Bottle pose / burner | final_drug_held_lean.png; final_drug_held_pcp.png; final_burner_held.png |
| Needs / fatal countdown | audit_od_warning.png; audit_od_narcan.png; final_od_death.png |
| Police sleep recovery | final_sleep_summary.png; final_sleep_after.png |
| Contacts / map / scroll reachability | persist_contacts.png; persist_map.png; persist_home_bottom.png |
| Phone styles and scale | audit_ui4_*.png: named inspected screens in the ledger; audit_ui4_720_min.png / audit_ui4_720_max.png |
| Full actor clothing | full_actor_<role>.png, 18 roles; isolated render-camera portraits of temporarily activated parked avatars |
| Native rave / shadow figure | final_native_rave_scene.png; final_native_rave_world.png; final_native_paranoia_scene.png |
| Menu / loading | audit_menu_home.png; audit_menu_continue.png; audit_menu_newgame.png; audit_menu_settings.png; audit_menu_story.png; ft_boot_loading.png |
| Catalog | icons_hu/*.png: 10 drugs, 17 precursors, 7 consumables, burner and 10 machines, plus 2 stock references |

## Remaining checks / design limits

1. **Two PCs required:** late join during each act; simultaneous choice/reward/feature requests; Steam fragmentation under latency; host transfer; disconnect/rejoin and mixed save contexts; remote avatar/body cues; targeted Narcan revival and another player awake while one sleeps. Local simulations passed but cannot replace these.
2. **Feature transaction restart recovery:** pending requester escrow is runtime state. A process crash between reservation and settlement is not durably journaled. Ordinary in-process retries/dedup and host/seed scoping were checked; hard-crash recovery needs a durable journal plus actual two-PC testing before certification.
3. **World-event design:** Supply shortage and Market crash remain flavour events in the existing design. Festival/Quiet/Press change Case File and Police crackdown changes actual law intensity. No supplier-wide stock/price simulation is claimed.
4. **Coverage limits:** all 73 curated recipes were evaluated with the native property mixer; representative single-step, two-step chain, tar and stock recipes were physically completed through native stations. This does not claim 73 separate manual pouring minigames. Combat outcomes were forced for branch coverage; actual spawned NPC weapons/down states and selected physical fights were checked.
5. **UI limits:** no Steam invitation overlay was opened because it could touch the primary display. The in-game lobby roster was captured. The contrast checker reports below 3:1, and muted/disabled small captions can remain below 4.5:1; no accessibility-standard certification is made.

6. **Rave art scope:** six decorative dancers retain the original silhouette design, using native avatar geometry and theme tint. Individual fully detailed/animated customer clones are not claimed. A rejected detailed-rig experiment produced no figures (final-native-art.log / failed_native_rave_scene.png); that implementation was removed. Story/feature actor clothing is verified separately in all 18 full_actor portraits.

## Per-file static inventory

The mechanical pass covers 96 C# files / 22865 lines. Empty catches are inventoried below rather than silently treated as proof of error-free behaviour; many are optional native lookup / best-effort visual cleanup guards. The runtime logs only establish the exercised paths.

| File | Lines | Methods | Shared write call sites | Empty catches |
|---|---:|---:|---:|---:|
| Act1.cs | 296 | 28 | 9 | 0 |
| Act2.cs | 445 | 32 | 20 | 0 |
| Act3.cs | 380 | 31 | 19 | 0 |
| Act4.cs | 367 | 28 | 18 | 0 |
| Act5.cs | 314 | 24 | 11 | 0 |
| Act6.cs | 220 | 16 | 8 | 0 |
| Actors.Look.cs | 138 | 25 | 0 | 0 |
| AuditDiagnostics.cs | 210 | 1 | 2 | 0 |
| Autotest.cs | 174 | 6 | 0 | 0 |
| BoardCache.cs | 103 | 5 | 0 | 1 |
| CaseFile.cs | 117 | 7 | 2 | 1 |
| CaseFileApp.cs | 149 | 4 | 0 | 1 |
| Commands.cs | 521 | 28 | 2 | 4 |
| Core.cs | 131 | 15 | 0 | 0 |
| DebugTests.cs | 277 | 6 | 0 | 1 |
| DialogueStyle.cs | 112 | 4 | 0 | 0 |
| Discoveries.cs | 347 | 18 | 3 | 2 |
| DrugNeeds.cs | 0 | 0 | 0 | 0 |
| EndingCard.cs | 70 | 3 | 0 | 0 |
| Features\BurnerPhone.cs | 210 | 9 | 4 | 2 |
| Features\Checkpoints.cs | 158 | 5 | 1 | 7 |
| Features\CrewHiring.cs | 373 | 17 | 15 | 3 |
| Features\CustomerFavs.cs | 142 | 7 | 2 | 0 |
| Features\FeatureArt.cs | 166 | 9 | 0 | 0 |
| Features\FeatureNpcs.cs | 95 | 17 | 0 | 2 |
| Features\FeatureSync.cs | 25 | 2 | 0 | 0 |
| Features\FeatureTransactions.cs | 256 | 20 | 4 | 0 |
| Features\MapPins.cs | 184 | 11 | 0 | 3 |
| Features\MixBookApp.cs | 270 | 8 | 0 | 0 |
| Features\ModSettings.cs | 322 | 18 | 0 | 0 |
| Features\Overdose.cs | 255 | 13 | 1 | 0 |
| Features\Paranoia.cs | 164 | 9 | 0 | 2 |
| Features\PriceCalcApp.cs | 262 | 12 | 0 | 1 |
| Features\Raves.cs | 250 | 13 | 8 | 0 |
| Features\Rivals.cs | 308 | 18 | 13 | 2 |
| Features\Snitch.cs | 160 | 9 | 14 | 1 |
| Features\Stashes.cs | 221 | 15 | 12 | 0 |
| Features\TurfMapApp.cs | 254 | 15 | 5 | 0 |
| FriendlyFire.cs | 49 | 4 | 0 | 0 |
| GameNpcs.cs | 61 | 9 | 0 | 1 |
| Gfx.cs | 108 | 9 | 0 | 0 |
| HudDiscover.cs | 30 | 1 | 0 | 0 |
| HudFold.cs | 151 | 6 | 0 | 0 |
| HudTips.cs | 159 | 8 | 0 | 1 |
| HudWidgets.cs | 243 | 10 | 0 | 0 |
| HuKnockRat.cs | 23 | 1 | 0 | 0 |
| InPerson.cs | 520 | 47 | 3 | 4 |
| InPersonLines.cs | 125 | 1 | 0 | 0 |
| JobLines.cs | 225 | 1 | 0 | 0 |
| Jobs.cs | 776 | 54 | 47 | 0 |
| Lab\Consumables.cs | 521 | 23 | 0 | 1 |
| Lab\DrugBody.cs | 286 | 15 | 0 | 0 |
| Lab\DrugBodyDebug.cs | 99 | 2 | 0 | 0 |
| Lab\DrugConsume.cs | 390 | 22 | 0 | 0 |
| Lab\DrugDoseTimeline.cs | 26 | 4 | 0 | 0 |
| Lab\DrugFx.cs | 305 | 17 | 0 | 0 |
| Lab\DrugJaw.cs | 105 | 4 | 0 | 0 |
| Lab\DrugNeeds.cs | 734 | 24 | 0 | 6 |
| Lab\LabArt.cs | 581 | 28 | 0 | 0 |
| Lab\LabCommands.cs | 367 | 7 | 0 | 0 |
| Lab\LabContent.cs | 286 | 19 | 1 | 0 |
| Lab\LabDemand.cs | 415 | 27 | 0 | 0 |
| Lab\LabDonors.cs | 30 | 4 | 0 | 0 |
| Lab\LabMixes.cs | 406 | 26 | 0 | 1 |
| Lab\PlugLines.cs | 38 | 1 | 0 | 0 |
| Lab\PlugNpcs.cs | 529 | 43 | 23 | 0 |
| Lab\Plugs.cs | 64 | 3 | 2 | 0 |
| Lab\StationRules.cs | 111 | 7 | 0 | 0 |
| LineTable.cs | 463 | 0 | 0 | 0 |
| LoadingStyle.cs | 357 | 17 | 0 | 2 |
| MainMenu.cs | 256 | 8 | 0 | 1 |
| MainMenuRedesign.cs | 266 | 8 | 0 | 1 |
| Net\CashSync.cs | 44 | 5 | 0 | 0 |
| Net\JobsRaidsSync.cs | 159 | 12 | 0 | 0 |
| Net\Net.cs | 176 | 10 | 0 | 2 |
| Net\StorySync.cs | 593 | 40 | 5 | 1 |
| PauseStyle.cs | 154 | 5 | 0 | 1 |
| PhoneStyle.cs | 407 | 17 | 0 | 0 |
| Places.cs | 198 | 12 | 0 | 0 |
| PoliceFix.cs | 437 | 25 | 0 | 14 |
| QuestGuard.cs | 118 | 8 | 0 | 4 |
| QuestHud.cs | 206 | 9 | 0 | 1 |
| RaidLines.cs | 38 | 1 | 0 | 0 |
| Raids.cs | 305 | 17 | 10 | 2 |
| Shot.cs | 76 | 3 | 0 | 0 |
| SideEvents.cs | 315 | 18 | 17 | 2 |
| StoryObjective.cs | 87 | 1 | 0 | 0 |
| StoryState.cs | 87 | 12 | 0 | 0 |
| SubScreens.cs | 230 | 10 | 0 | 1 |
| UiAudit.cs | 276 | 14 | 0 | 0 |
| UiControls.cs | 208 | 10 | 0 | 2 |
| UiDump.cs | 59 | 3 | 0 | 0 |
| UiTheme.cs | 372 | 28 | 0 | 2 |
| Variants.cs | 307 | 32 | 8 | 1 |
| VinceNpc.cs | 372 | 30 | 10 | 4 |
| WorldEvents.cs | 90 | 3 | 6 | 0 |
