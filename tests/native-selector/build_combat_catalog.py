"""Generate curated combat choices; check model/portrait IDs against the supported PC dump."""
import json,pathlib,re
root=pathlib.Path(__file__).resolve().parents[2]
spec=json.loads((pathlib.Path(__file__).parent/'combat-choice-spec.json').read_text(encoding='utf-8'))['choices']
dump=(root.parents[1]/'work/pc-dump/dump.cs').read_text(encoding='utf-8-sig')
roster=(root/'src/AtelierModLoader/CharacterRoster.cs').read_text(encoding='utf-8-sig')
models={int(i):int(v) for i,v in re.findall(r'index=(\d+),name="[^"]+",id=(\d+)L',roster)}
def enum(t,n):
 m=re.search(r'public const '+re.escape(t)+' '+re.escape(n)+r' = ([0-9]+);',dump)
 assert m,(t,n)
 return int(m.group(1))
def quote(s):return json.dumps(s,ensure_ascii=True)
assert len(spec)==21 and len({c['key'] for c in spec})==21 and len({c['synthetic'] for c in spec})==21
assert {c['guest_roster_id'] for c in spec}==set(range(8,29))
assert enum('CHARACTER_ID','CHARA_FEMALE')==0 and enum('CHARACTER_ID','CHARA_MALE')==5
lines=['// Generated from combat-choice-spec.json; checked against supported PC metadata.','namespace AtelierModLoader { public static partial class CombatCatalog {',' public static readonly CombatChoice[] Choices={']
for c in spec:
 assert enum('UnitTypeID',c['source_enum'])==models[c['guest_roster_id']]
 assert c['donor_character'] in [0,5]
 portrait=enum('StillID',c['portrait_enum'])
 args=[quote(c['key']),quote(c['label']),str(c['guest_roster_id']),str(c['synthetic'])+'L',str(c['donor_character']),quote(c['root_name']),str(portrait)+'L',str(c['voice_chara_id']),quote(c['action_summary'])]
 lines.append('  Make('+','.join(args)+'),')
lines+=[' };','} }']
(root/'src/AtelierModLoader/CombatCatalog.Generated.cs').write_text('\n'.join(lines)+'\n',encoding='utf-8')
print('PASS generated all 21 curated guest choices with metadata-backed IDs')
