# Hyland Underworld — Schedule I story expansion (private mod)

Target: Schedule I v0.4.7f12, IL2CPP main branch, MelonLoader 0.7.3, S1API (Forked) 3.2.4.
Private use only. Must coexist with Rescheduled collection mods (no global behaviour overrides that fight them).

## Pillars
1. A story with a start, middle and end that runs alongside the vanilla game (vanilla quests untouched).
2. Choices with consequences, tracked in save data.
3. New pressure systems the base game lacks: an investigation "Case File", informants, world events.
4. Everything delivered through existing game channels: phone texts, quests (journal + POI), map POIs, money, XP, police.

## Core systems
- **StoryState** (saved per save game): current act, quest flags, choice flags, ally/enemy standings, Case File value.
- **Case File (0–100)**: police investigation progress against the player, separate from vanilla wanted level.
  - Rises: deals seen by NPCs (`OnNoticedDrugDealing`), being arrested/wanted, story choices, informants.
  - Falls slowly daily, faster with bribes / story actions.
  - Thresholds: 25 = more patrols (LawController intensity +), 50 = checkpoints enabled, 75 = "raid warning" story beat, 100 = Act 4 arrest arc / prison ending risk.
  - Shown via phone app later; Act 1 shows it in texts + a console command.
- **Handler contact**: story texts come from a custom S1API NPC "Vince Marlow" (ex-cop turned fixer). If custom NPC creation fails, fall back to texts from an existing NPC.
- **Debug console commands** (prefix `hu_`): show state, set act, add case file, force next beat. Needed for testing.

## Acts
1. **Fresh Blood** (trigger: vanilla "Getting Started" complete OR player rank ≥ Hoodlum, OR day ≥ 3). Vince introduces himself, tests the player: earn cash, sell product, stay clean. Introduces Case File. Ends with Vince's offer: work with him (protection, costs a cut) or stay independent (more heat, more profit).
2. **The Rat**: a regular customer is feeding the cops. Find who (clues via texts), then choose: pay them off, scare them (combat/knockout), or feed them fake info (Case File drop later, risk). Consequences persist.
3. **Outsiders**: after vanilla Benzie storyline progress or rank ≥ Bagman, an out-of-town crew "Los Cuervos" moves in. Turf jobs, sabotage, protection racket on your dealers.
4. **Task Force**: state drug task force opens a case. Bribe chain (courthouse, police station contacts), destroy evidence, or let it ride. Arrest → bail/court event mini-arc.
5. **War**: Cuervos vs Benzies vs you. Pick alliance or take both.
6. **Endgame** — four endings by flags: Kingpin (control all regions), Clean Exit (launder X, Case File < 20, retire), Informant (flip on cartels, Case File reset, lose empire), Prison (Case File hits 100 in Act 5+).

## World events (Act 2+)
Random daily roll: supply shortage (price up), police crackdown (intensity up for a day), festival (more customers), market crash (prices down). Announced by text.

## Build/test
- Project: `src/HylandUnderworld/`, net6.0 class library, output copied to `D:\SteamLibrary\steamapps\common\Schedule I\Mods`.
- Tests: build clean, game loads mod without errors in `MelonLoader\Latest.log`, debug commands work.

## Side jobs (Jobs.cs, JobLines.cs)
Multi-step story arcs between the acts. Each run schedules one job per act 2-5 (4 of 6), 5-30 game hours after the act starts, avoiding the last runs' picks for that act. Only one job runs at a time; each has its own quest card ("SIDE JOB") with a map waypoint and a face-to-face contact (HuContact body) or fighters.
- The Chemist: buy / haggle / refuse a formula for a new drug (Molly, Black Tar or Blotter, seeded); unlocks it via the Lab module. Twist (30-50%): his old employers come for him: beat them (cash) or he talks (Case +5).
- Front Page: a reporter. Pay (Case -5), feed them the rival crew (Case -8, 25-40% blowback Case +6), threaten (50%: drops it, else front page Case +12).
- Stolen Goods: your stash is hit (lose half the value); beat 2-3 thieves at a stash spot within 36h to recover more, else it's gone.
- Copycat: a rival sells junk under your name. Partner ($/day for 3 days, Case +2 each), run him out (fight), tip the cops (Case -6).
- Bad Debt: lean on them (55-75% pay, else they fight), take product (half), forgive (next day: tip, Case -6).
- The Package: courier job to a second spot within 24h; asking about it can double the pay or lose the job; 15-30% sting (Case +12).
Seeded per run: who, where, how much, which line variant, twist odds. Debug: hu_job [id|due|win|deliver].

## Expansion, 2026-12-05 (v0.2.0)
- Side jobs: 12 jobs (The Chemist, Front Page, Stolen Goods, Copycat, Bad Debt, The Package, Skimming, The Witness, Hijack, Cartel Tax, The Rookie, Fight Night). 9 of 12 run per playthrough, about two per act in Acts 2-6, picked with seeded randomness. `hu_job [id|due|win|deliver]`.
- Lab (Lab/LabContent.cs): 10 new drugs (molly, tar, blotter, ketamine, xanax, oxy, lean, crack, DMT, PCP). Each has its own machine (a working chemistry-station clone with a coloured body) and its own recipe. Ingredients are sold at Oscar's. Gated: you unlock a formula through the story (one per act), from Sable, or from The Chemist job.
- StationRules.cs: each mod machine shows only its own recipe; vanilla stations hide the mod recipes.
- Plugs (Lab/PlugNpcs.cs):
  - Dutch: night wholesale, 4 rotating items, 12 units a day, 0.6x price.
  - Sable: daytime, premium, also sells formulas.
  - Mouse: noon phone menu, dead drop within 24 h, sometimes watched (Case +4).
- Police raids (Raids.cs):
  - When the Case score is high, a nightly roll can trigger a raid on the stash property with the most product.
  - Sometimes you get a tip-off first, with a choice: move the stash or let them come.
  - A raid seizes 40-70% of the product and raises Case.
- FriendlyFire.cs: mod NPCs on the same side never damage each other.
- UI: dialogue panel, quest cards (STORY/SIDE JOB chip), message toast (380x76 card, two lines), CASE UPDATED banner and ending card all use the UiTheme noir style.
