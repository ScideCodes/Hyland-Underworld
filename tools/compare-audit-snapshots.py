import json
from pathlib import Path
p=Path('docs/verification/full-audit-2026-12-05')
checks=[]
for a,b in [('before','warm'),('before','hard'),('fixed-warm-before','fixed-warm-after'),('listed-before','listed-after')]:
    fa,fb=p/f'audit-{a}.json',p/f'audit-{b}.json'
    if fa.exists() and fb.exists():
        x,y=json.loads(fa.read_text(encoding='utf-8-sig')),json.loads(fb.read_text(encoding='utf-8-sig'))
        diffs=[k for k in x.keys()|y.keys() if x.get(k)!=y.get(k)]
        checks.append({'before':fa.name,'after':fb.name,'equal':not diffs,'differentFields':diffs,'nativeMixes':x.get('Mixes'),'listed':x.get('Listed'),'safeUnits':x.get('Ints',{}).get('STASH_SafeUnits'),'pendingOffer':x.get('Strings',{}).get('Pend_Key')})
p.joinpath('persistence-comparison.json').write_text(json.dumps(checks,indent=2))
print(json.dumps(checks,indent=2))
