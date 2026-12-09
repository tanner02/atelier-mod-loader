"""Bounded ABI regression matrix for every curated combat choice.
Uses generated fixtures or actual exported runtime payloads; never opens the game.
"""
import argparse,pathlib,subprocess,sys,re,json,os
from combat_variants import keys,ROOT
p=argparse.ArgumentParser();p.add_argument('--exports',type=pathlib.Path);p.add_argument('--new-only',action='store_true');p.add_argument('--keys',nargs='*');p.add_argument('--full',action='store_true');p.add_argument('--base',default='0x180000000');p.add_argument('--delta',default='0x10000');p.add_argument('--report',type=pathlib.Path);args=p.parse_args()
selected=args.keys or keys();selected=selected[4:] if args.new_only and not args.keys else selected
if not selected or any(k not in keys() for k in selected):raise ValueError('Unknown or empty choice batch')
tests=pathlib.Path(__file__).parent;results=[]
for key in selected:
 for family,script,combined in [('actor','test_combat_boundary_review.py',False),('prewarm','test_combat_prewarm_review.py',True),('portrait','test_combat_portrait.py',True)]:
  if args.exports:source=args.exports
  else:source=tests/(('combat-portrait-code' if family=='portrait' else 'combat-code')+('' if key=='marie-rias' else '-'+key)+'.json')
  command=[sys.executable,str(tests/script),str(source),args.base,args.delta,'choice='+key]
  if args.exports:command.append('name='+key+('-combined' if combined else ''))
  if not args.full:command.append('focused')
  result=subprocess.run(command,capture_output=True,text=True)
  if result.returncode:print(result.stdout+result.stderr);raise SystemExit(result.returncode)
  m=re.search(r'PASS (\d+)',result.stdout);assert m,(command,result.stdout)
  results.append({'choice':key,'family':family,'cases':int(m.group(1)),'source':str(source),'actual_exports':bool(args.exports),'base':args.base,'delta':args.delta});print(key,family,'PASS',m.group(1))
report={'choices':selected,'cases':sum(r['cases'] for r in results),'results':results,'scope':'Offline emulator ABI/guards; no game execution or process memory access'}
if args.report:args.report.write_text(json.dumps(report,indent=2))
print('PASS',report['cases'],'cases across',len(selected),'choices and',len(results),'native helper checks')
