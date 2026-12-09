"""Curated compile-time combat choices, verified against original enum/roster data."""
import pathlib,re,json,functools
ROOT=pathlib.Path(__file__).resolve().parents[2]
DUMP=ROOT.parents[1]/'work/pc-dump/dump.cs'
SPEC=pathlib.Path(__file__).with_name('combat-choice-spec.json')
@functools.lru_cache(maxsize=1)
def sources():
 dump=DUMP.read_text(encoding='utf-8-sig');values={}
 for typ,name,num in re.findall(r'public const (UnitTypeID|StillID|CHARACTER_ID|CharaID) (\w+) = (-?\d+);',dump):values[typ,name]=int(num)
 roster={int(i):int(model) for i,model in re.findall(r'index=(\d+),name="[^"]+",id=(\d+)L',(ROOT/'src/AtelierModLoader/CharacterRoster.cs').read_text())}
 costumes={d:[int(m) for c,m in re.findall(r'character=(\d+).*?model=(\d+)L',(ROOT/'src/AtelierModLoader/OutfitCatalog.cs').read_text()) if int(c)==d] for d in [0,5]}
 assert values['CHARACTER_ID','CHARA_FEMALE']==0 and values['CHARACTER_ID','CHARA_MALE']==5
 return values,roster,costumes
@functools.lru_cache(maxsize=1)
def rows():
 spec=json.loads(SPEC.read_text(encoding='utf-8-sig'));assert spec['version']==1;rs=spec['choices']
 assert len(rs)==21 and {r['guest_roster_id'] for r in rs}==set(range(8,29))
 for field in ['key','stem','synthetic','root_name','source_enum']:assert len({r[field] for r in rs})==len(rs),field
 for r in rs:
  assert re.fullmatch('[a-z][a-z0-9]*(?:-[a-z0-9]+)*',r['key']) and re.fullmatch('[A-Z][A-Za-z0-9]*',r['stem'])
  assert r['donor_character'] in [0,5] and r['key'].endswith('-rias' if r['donor_character']==0 else '-slade')
  assert r['root_name'].isascii() and 8<=len(r['root_name'])<=64 and r['root_name'].startswith('P_ATELIER_')
  assert type(r['own_attack']) is bool and type(r['voice_chara_id']) is int
 return rs

def keys():return [r['key'] for r in rows()]
def choice(key='marie-rias'):
 r=next((x for x in rows() if x['key']==key),None)
 if r is None:raise ValueError('Unknown curated combat choice: '+key)
 values,roster,costumes=sources()
 def enum(t,n):
  if (t,n) not in values:raise ValueError(('Missing original enum',t,n))
  return values[t,n]
 donor=r['donor_character'];donorname='P_BM_HEROINE' if donor==0 else 'P_BM_HERO';model=enum('UnitTypeID',r['source_enum'])
 assert roster[r['guest_roster_id']]==model,(key,'roster/source disagreement')
 assert r['synthetic'] not in {v for (t,n),v in values.items() if t=='UnitTypeID'} and 0<r['synthetic']<2**63
 if r['voice_chara_id']:assert r['voice_chara_id']==enum('CharaID',r['source_enum'])
 assert r['portrait_enum']=='STL_'+r['source_enum']+'_FACE_S'
 allowed=costumes[donor];assert len(allowed)==len(set(allowed))==9
 return {'key':key,'stem':r['stem'],'guest_roster_id':r['guest_roster_id'],'source_enum':r['source_enum'],'portrait_enum':r['portrait_enum'],'donor_character':donor,'synthetic':r['synthetic'],'root_name':r['root_name'],'source_model':model,'donor_model':enum('UnitTypeID',donorname),'weapon_model':enum('UnitTypeID',donorname),'allowed':allowed,'portrait':enum('StillID',r['portrait_enum']),'portrait_keys':[enum('StillID','STL_'+donorname+'_FACE_'+s) for s in ['S','M','BATTLE','BATTLE_ANGRY']],'own_attack':r['own_attack'],'voice_chara_id':r['voice_chara_id']}
