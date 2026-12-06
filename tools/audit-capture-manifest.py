"""Preserve game-generated captures and the explicitly reviewed image ledger."""
from pathlib import Path
import json, hashlib, shutil
from datetime import datetime
ev=Path.cwd()/'docs/verification/full-audit-2026-12-05'
source=Path('D:/SteamLibrary/steamapps/common/Schedule I/UserData/HylandUnderworld/shots')
dest=ev/'captures'; dest.mkdir(exist_ok=True)
cutoff=datetime(2026,12,5,20,16).timestamp()
for p in source.glob('*.png'):
    if p.stat().st_mtime>=cutoff and not (dest/p.name).exists(): shutil.copy2(p,dest/p.name)
for name in ['rave_scene','rave_world','paranoia_scene']:
    shutil.copy2(source/('final_'+name+'.png'),dest/('final_native_'+name+'.png'))
shutil.copytree(source/'icons_hu',dest/'icons_hu',dirs_exist_ok=True)
names='''audit_s1_dialogue audit_s1_ending_kingpin audit_s2_ending_exit audit_s3_ending_informant
audit_s1_ui_fold_fixed audit_lab_chem audit_od_warning audit_od_narcan audit_od_death
audit_menu_home audit_menu_continue audit_menu_newgame audit_menu_settings audit_menu_story ft_boot_loading
audit3_mix_molly final_drug_held_lean final_drug_held_pcp final_neutral_coffee_after final_neutral_herbal_tea_after final_od_death final_drug_body_restored
persist_contacts persist_map persist_home_bottom persist_burner persist_mix_single persist_mix_chain persist_mix_tar persist_mix_stock
final_burner_held persist_prison final_recipe_locked final_recipe_unlocked final_dutch final_sleep_after final_sleep_summary fixed_warm_molly
persist_dealers persist_deliveries final_listed_products final_quality_stash final_rave_scene final_rave_world final_paranoia_scene final_curfew_contrast
final_native_rave_scene final_native_rave_world final_native_paranoia_scene failed_native_rave_scene'''.split()
names += ['audit_ui3_'+s for s in 'hud tip pause settings_modal home messages case counter contacts products map mixbook discoveries turf calc crew settings'.split()]
names += ['audit_ui4_'+s for s in 'contacts map discoveries mixbook home messages counter journal products turf calc crew settings 720_min 720_max case night'.split()]
drugs='molly ketamine xanax oxy lean crack tar blotter dmt pcp'.split()
names += ['audit_drug_'+kind+'_'+drug for kind in ['held','fx','body'] for drug in drugs]
names += ['audit_neutral_'+s+'_after' for s in 'water_bottle gum coffee energy_drink narcan recovery_snack herbal_tea'.split()]
names += ['full_actor_'+s for s in 'vince crew1 crew2 crew3 ben1 ben2 det stranger contact plug_dutch plug_sable plug_mouse rival_0 rival_1 rival_2 hire_lookout hire_runner hire_chemist'.split()]
opened={n+'.png' for n in names}
opened.update('icons_hu/'+p.name for p in (dest/'icons_hu').glob('*.png'))
missing=sorted(n for n in opened if not (dest/n).exists())
if missing: raise RuntimeError('Reviewed capture missing: '+str(missing))
header='''Opened-image ledger — full audit 2026-12-05

Each filename below was opened through view_image and visually inspected.
File hashes refer to the preserved final copy. This ledger is not a claim that
every historical reproduction capture was good. The original drug body/held
series and some early phone images established issues later corrected.
final_drug_body_restored had stale parked-pose framing; it is not neutral-pose
proof. Final full_actor portraits supersede it for clothing/appearance.
persist_burner established the old off-screen phone; final_burner_held supersedes it.
UI4 contacts/map were subsequently corrected; persist_contacts/persist_map supersede them.
The actor portraits are isolated diagnostic idle poses, not schedule/pathing proof.
final_rave_scene/world are superseded surface-detail failures. The final_native_rave
images show the deliberate native-geometry silhouette design. failed_native_rave_scene
records an empty rejected detailed-rig experiment; it is a visual FAIL, not a pass.
All images came from in-game render cameras or hu_shot. No OS desktop capture.

'''
(ev/'opened-captures.txt').write_text(header+'\n'.join(sorted(opened))+'\n',encoding='utf-8')
manifest=[]
for p in sorted(dest.rglob('*.png')):
    rel=p.relative_to(dest).as_posix()
    manifest.append(dict(path='captures/'+rel,sha256=hashlib.sha256(p.read_bytes()).hexdigest(),bytes=p.stat().st_size,modified=datetime.fromtimestamp(p.stat().st_mtime).isoformat(),opened=rel in opened))
(ev/'capture-manifest.json').write_text(json.dumps(manifest,indent=2)+'\n',encoding='utf-8')
print(f'Preserved {len(manifest)} captures; explicitly opened {len(opened)}.')
