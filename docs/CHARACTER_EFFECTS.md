# Character effects

Each Hyland drug adds an independent timed dose to the consuming avatar. Re-dosing retains the older dose's onset and expiry. Screen effects and visible character cues share the six-second onset and twenty-second fade; these are compressed game timings, not pharmacokinetic estimates. Crack and DMT use shorter game durations. Mixed products combine bounded visual contributions.

| Product | Visible cues |
|---|---|
| Molly | Enlarged pupils, alert eyelids, intermittent jaw clenching and small lateral jaw movement, fine tremor |
| Crack | Enlarged pupils, alert stare, restlessness expressed through small head/shoulder tremor, milder jaw tension |
| Ketamine | Ocular drift with corrective movements, unstable upper-body sway, partly lowered eyelids |
| Xanax | Heavy eyelids, longer blinks, slow nodding and unsteady posture; no forced opioid-style pupil constriction |
| Oxy | Small pupils, heavy eyelids and slow nodding |
| Lean | Small pupils, heavy eyelids, prolonged blinking, nodding and sway |
| Tar | Stronger pupil constriction, drooping eyelids and recurring nodding |
| Blotter | Enlarged pupils, subtle tremor and postural sway |
| DMT | Enlarged pupils, ocular movement and unsteady posture |
| PCP | Ocular drift/correction, stiff shoulders and unsteady posture; pupils are not arbitrarily forced large |

The amplitudes are restrained art direction for Schedule I's stylized characters. Signs vary between people and substances; this is not a diagnostic or medical simulation. Navigation, conversations and combat retain their normal controllers. The mod adds small skeletal offsets and restores them before the next animation frame. Jaw deformation uses private copies of game meshes, preserving the original face and body assets and their existing blendshapes. Cleanup restores eye defaults, blinking and mesh references on expiry, scene change or death. Ragdolls suspend the pose overlay.

## Evidence used for visual direction

- [NIH psychedelic overview](https://health.nih.gov/health-topics-a-z/psychedelic-drugs) and [Queensland Health MDMA profile](https://www.adis.health.qld.gov.au/drug-profile/mdma): MDMA jaw tension and eye movement.
- [DEA ketamine](https://www.dea.gov/factsheets/ketamine), [LSD](https://www.dea.gov/factsheets/lsd), and [DMT information](https://www.deadiversion.usdoj.gov/drug_chem_info/dmt.pdf): ocular changes and impaired coordination; LSD tremor.
- [DEA oxycodone](https://www.dea.gov/factsheets/oxycodone) and [codeine/promethazine labeling](https://www.dailymed.nlm.nih.gov/dailymed/drugInfo.cfm?setid=3b02cda4-9b24-79c9-e063-6294a90af5b9): pupil constriction and sedation.
- [DEA benzodiazepines](https://www.dea.gov/factsheets/benzodiazepines): drowsiness and impaired coordination.
- [FMCSA drug recognition background](https://www.fmcsa.dot.gov/regulations/drug-alcohol-testing/implementation-guidelines-alcohol-and-drug-regulations-chapter-4): cocaine restlessness/tremor and PCP eye movement/rigidity.

## Testing

`hu_body <drug>` applies a real product's NPC effects to Vince. `hu_body status` reports accumulated cues, `hu_body off` restores all affected avatars, and `hu_body shot <name>` renders an isolated character capture without accessing the desktop. Use the disposable test save only. `tools/body-autotest.txt` exercises all ten NPC profiles and repeat dosing.

Single-player runtime verification is recorded under `docs/verification`. Multiplayer propagation needs a separate multi-client test; this implementation hooks the game's player/NPC effect application and does not add its own network protocol.
