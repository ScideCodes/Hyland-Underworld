from pathlib import Path
import json
root=Path.cwd(); ev=root/'docs/verification/full-audit-2026-12-05'
d=json.loads((ev/'final-delivery.json').read_text(encoding='utf-8-sig'))
assert d['DLLHashesMatch'] and d['DownloadsZipMatches'] and d['DownloadsInstallerCount']==1 and d['GameClosed']
assert all(s['Exact'] for s in d['Restoration']['Slots'])
assert d['Restoration']['PlayerPrefsExact'] and d['Restoration']['HistoryExact']
title='## 2026-12-05 (Codex): Full audit and fixes'
block=f'''{title}

- Report: `docs/verification/full-audit-2026-12-05.md`; evidence directory contains exact log lines, all four equal persistence comparisons, static inventory, opened-image ledger, capture hashes, restoration and delivery assertions.
- Local checks passed for the exercised Acts 1–6 branches/four endings, 18 actor appearances, 12 jobs/side-event pool, all drug/ingredient/machine icons, 10 actual drug uses, 7 neutralizers, representative native recipe chains, demand/plugs, all Features, police/raids/checkpoints and sleep/summary/rank-up recovery, menus/HUD/phone/scale/contrast, and save/reload. Forced outcomes and other coverage limits are stated in the report.
- Fixed native casts/shader types; guest authority, network fragments/replay/reset and requester resource routing; actual stash quality/quantity/full-bag safety; burner consumption/prop; rave sales/geometry; targeted OD handling; native consume cancellation; formula locks; menu/phone/HUD readability; warm-load caches and callback cleanup. Latest mod build: 0 warnings, 0 errors. Final clean runtime logs: 0 [ERROR], exceptions or unknown commands.
- Static inventory: 96 source files, 0 unsafe native casts, 63 commands, no missing registrations. Dose timeline checks: 9 passed. Four full semantic snapshot pairs match, including a process restart.
- Safety: only hidden monitor-2 launches and native command/capture files (Steam for the main series; final visual checks launched the executable with identical flags while Steam ran). No OS screenshots, simulated input, game focus or focus-game helper. Only tracked PID/StartTime instances stopped. `SaveGame_5` restored exactly from retained `SaveGame_5_before_audit`; protected `SaveGame_1` / `SaveGame_1_ready` hashes, paths and write timestamps unchanged. PlayerPrefs/history restored exactly; autotest/live absent; game closed.
- Installer: `{Path(d['Installer']).name}` in Downloads (only matching installer ZIP there). Built/deployed/bundled DLL SHA-256: `{d['BuiltDLLSHA256']}`. Dist/Downloads ZIP SHA-256: `{d['ZipSHA256']}`.
- **Still open / no live co-op certification:** genuine two-PC Steam, latency/late join/concurrent requests/host transfer/reconnect, remote visuals/targeted Narcan and awake-peer versus sleeping-peer behaviour. Pending requester resource escrow is runtime-only; process-crash recovery needs a durable journal design plus real multiplayer verification. Do not call this unrestricted production/co-op PASS.
- Use `tools/audit-run.ps1` for future safe command-file runs. The older `hu-run.ps1` overwrites another slot and stops untracked games; do not use it for owner-safe audits. Do not rerun audit-restore after replacing its manifest or backup; it validates both before changing only slot 5.
'''
handoff=root/'HANDOFF_CHATGPT.md'
text=handoff.read_text(encoding='utf-8-sig')
if title in text: text=text[:text.index(title)].rstrip()+'\n'
handoff.write_text(text.rstrip()+'\n\n'+block,encoding='utf-8')
print('Appended full audit handoff with verified delivery hashes.')
