"""Independent read-only ABI/identity review of the generated combat bridge.
Pass the build_combat_helpers.py JSON output; never executes the game.
"""
import json,pathlib,struct,sys,itertools
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE,UC_PROT_READ
from unicorn.x86_const import *
source=pathlib.Path(sys.argv[1])
KEY=next((x.split('=',1)[1] for x in sys.argv if x.startswith('choice=')),'marie-rias')
NAME=next((x.split('=',1)[1] for x in sys.argv if x.startswith('name=')),None)
if source.is_dir():
 name=NAME or ('combat-equipment-outfit' if 'combined' in sys.argv else 'combat')
 blob=(source/(name+'.bin')).read_bytes();layout=json.loads((source/(name+'.json')).read_text());records={r[0]:r for r in layout['runtime_functions_relative']}
 data={'load':blob[0x7000:records[0x7000][1]].hex(),'weapon':blob[0x7400:records[0x7400][1]].hex(),'load_start':layout['new_rva']+0x7000,'weapon_start':layout['new_rva']+0x7400,'fixups':[f for f in layout['external_rel32_fixups'] if 0x7000<=f<0x7800],'patches':[p for p in layout['patches'] if p['rva'] in [0x2529b1f,0x27db87a,0x27dd4ce]],'rias':6925989070529186645,'synthetic':8814754287038059081,'allowed':[6925989070529186645,2606800282379437444,959442654931176855,883140088307686084,4796212632076315530,6640742407396615269,5605586614544603037,6011235268395571314,2135313573530724668]}
 fixture=json.loads((pathlib.Path(__file__).parent/('combat-code.json' if KEY=='marie-rias' else 'combat-code-'+KEY+'.json')).read_text());data.update({k:fixture[k] for k in ['allowed','rias','synthetic','donor_character','source_model']})
else:data=json.loads(source.read_text())
DONOR=data.get('donor_character',0)
BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0
NEW=0x6710000;M=0x10000000;UNIT=M+0x1000;CONTROL=M+0x2000;SP=M+0x8000;RIAS=data['rias'];GUEST=data.get('source_model',1543991191416950894)
helpers=[('load',data['load_start'],0x27dc6f0),('weapon',data['weapon_start'],0x27e34b0)]
cache_apis=[0x34a4f0,0x33090a0,0x1a1da40]
volatile=[UC_X86_REG_RAX,UC_X86_REG_R10,UC_X86_REG_R11]
nonvolatile=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def make(cache='warm'):
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(BASE+NEW+DELTA+0x7000,0x1000)
 for _,start,target in helpers:
  u.mem_map(BASE+(target&~4095),4096)
 for page in {BASE+(a&~4095) for a in cache_apis}|{BASE+(0x5ca9878&~4095)}:u.mem_map(page,4096)
 w(u,BASE+0x5ca9878,M+0x3500);w(u,M+0x4000+0x18,M+0x5000 if cache=='warm' else 0)
 for a in cache_apis:u.mem_write(BASE+a,b'\xc3')
 for kind,start,_ in helpers:
  code=bytearray.fromhex(data[kind]);
  for fix in data['fixups']:
   at=fix-(start-NEW)
   if 0<=at<len(code)-3:struct.pack_into('<i',code,at,struct.unpack_from('<i',code,at)[0]-DELTA)
  u.mem_write(BASE+start+DELTA,bytes(code))
 for i,reg in enumerate(nonvolatile):u.reg_write(reg,0xabc000+i)
 for i,reg in enumerate([UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9]):u.reg_write(reg,0xbeef000+i)
 for i in range(6):u.reg_write(UC_X86_REG_XMM0+i,0xface000+i)
 u.mem_write(SP-0x20,bytes(range(160)))
 def cache_hook(uc,addr,size,_):
  api=addr-BASE
  if api not in cache_apis:return
  sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;cx=uc.reg_read(UC_X86_REG_RCX);dx=uc.reg_read(UC_X86_REG_RDX);result=0
  if api==0x34a4f0:assert cx==BASE+0x5ca9878
  elif api==0x33090a0:assert cx==M+0x3500;result=0 if cache=='no-singleton' else M+0x3000
  elif api==0x1a1da40:assert cx==M+0x3000 and dx==data['synthetic'];result=0 if cache=='cold' else M+0x4000
  for r in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdead)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
  uc.reg_write(UC_X86_REG_RAX,result);dest=q(uc,sp);uc.reg_write(UC_X86_REG_RSP,sp+8);uc.reg_write(UC_X86_REG_RIP,dest)
 u.hook_add(UC_HOOK_CODE,cache_hook);return u
count=0
models=data['allowed']+[0,GUEST,2983273590568902321,data['synthetic']]
for char,slot,model,receiver,proxy,polymorph,flag in itertools.product([0,1,5,7,-1],[-1,0,1,5,6,9,65535],models,['match','other','null'],[0,M+0x3000],[0,1],[0,1]):
 if 'focused' in sys.argv and not ((char==DONOR and slot in [0,5] and receiver=='match' and not proxy and not polymorph) or (model==models[0] and slot in [-1,0,6] and receiver in ['match','null'] and char in [DONOR,1] and flag==0)):continue
 u=make();w(u,UNIT+0x48,CONTROL if receiver!='null' else 0);u.mem_write(UNIT+0xbc,struct.pack('<i',slot));u.mem_write(UNIT+0xe0,struct.pack('<i',char));w(u,UNIT+0x258,proxy);u.mem_write(UNIT+0x260,struct.pack('<i',polymorph));u.mem_write(UNIT+0x21b,bytes([flag]))
 cx=CONTROL if receiver=='match' else CONTROL+0x100 if receiver=='other' else 0
 u.reg_write(UC_X86_REG_RDI,UNIT);u.reg_write(UC_X86_REG_RCX,cx);u.reg_write(UC_X86_REG_RDX,model);u.reg_write(UC_X86_REG_RSP,SP-8);w(u,SP-8,M+0x9000)
 before=bytes(u.mem_read(UNIT,0x1000));stack=bytes(u.mem_read(SP-8,0x88));u.mem_protect(UNIT,0x1000,UC_PROT_READ)
 u.emu_start(BASE+data['load_start']+DELTA,BASE+0x27dc6f0)
 eligible=char==DONOR and 0<=slot<=5 and receiver=='match' and not proxy and not polymorph and model in data['allowed']
 assert u.reg_read(UC_X86_REG_RDX)==(data['synthetic'] if eligible else model),(char,slot,hex(model),receiver,proxy,polymorph,flag)
 assert u.reg_read(UC_X86_REG_RCX)==cx and u.reg_read(UC_X86_REG_R8)==0xbeef002 and u.reg_read(UC_X86_REG_R9)==0xbeef003
 assert u.reg_read(UC_X86_REG_RSP)==SP-8 and bytes(u.mem_read(SP-8,0x88))==stack and bytes(u.mem_read(UNIT,0x1000))==before
 for i,reg in enumerate(nonvolatile):assert u.reg_read(reg)==(UNIT if reg==UC_X86_REG_RDI else 0xabc000+i)
 count+=1
# A null BattleUnit must return directly to the original callee with all arguments intact.
u=make();u.reg_write(UC_X86_REG_RDI,0);u.reg_write(UC_X86_REG_RDX,RIAS);u.reg_write(UC_X86_REG_RSP,SP-8);u.emu_start(BASE+data['load_start']+DELTA,BASE+0x27dc6f0);assert u.reg_read(UC_X86_REG_RDX)==RIAS;count+=1
# Exercise actual patched CALL instructions, including both callback weapon aliases.
for patch in [p for p in data['patches'] if p['rva'] in [0x2529b1f,0x27db87a,0x27dd4ce]]:
 for model in models:
  u=make();site=patch['rva'];u.mem_map(BASE+(site&~4095),4096);code=bytearray.fromhex(patch['after']);struct.pack_into('<i',code,1,struct.unpack_from('<i',code,1)[0]+DELTA);u.mem_write(BASE+site,bytes(code))
  load=site==0x2529b1f;target=0x27dc6f0 if load else 0x27e34b0
  u.mem_write(BASE+target,b'\xc3');w(u,UNIT+0x48,CONTROL);u.mem_write(UNIT+0xbc,struct.pack('<i',0));u.mem_write(UNIT+0xe0,struct.pack('<i',DONOR));u.reg_write(UC_X86_REG_RDI,UNIT);u.reg_write(UC_X86_REG_RCX,CONTROL);u.reg_write(UC_X86_REG_RDX,model);u.reg_write(UC_X86_REG_RSP,SP)
  stack=bytes(u.mem_read(SP,0x80));seen=[]
  def hook(uc,addr,size,_):
   if addr==BASE+target:seen.append((uc.reg_read(UC_X86_REG_RSP),uc.reg_read(UC_X86_REG_RDX),bytes(uc.mem_read(SP,0x80))))
  u.hook_add(UC_HOOK_CODE,hook);u.emu_start(BASE+site,BASE+site+5)
  expected=data['synthetic'] if load and model in data['allowed'] else RIAS if not load and model==data['synthetic'] else model
  assert seen==[(SP-8,expected,stack)] and u.reg_read(UC_X86_REG_RSP)==SP;count+=1
for cache,model,flag in itertools.product(['cold','invalid-go','no-singleton'],data['allowed'],[0,1]):
 u=make(cache);w(u,UNIT+0x48,CONTROL);u.mem_write(UNIT+0xbc,struct.pack('<i',0));u.mem_write(UNIT+0xe0,struct.pack('<i',DONOR));u.mem_write(UNIT+0x21b,bytes([flag]));u.reg_write(UC_X86_REG_RDI,UNIT);u.reg_write(UC_X86_REG_RCX,CONTROL);u.reg_write(UC_X86_REG_RDX,model);u.reg_write(UC_X86_REG_RSP,SP-8);w(u,SP-8,M+0x9000);u.mem_protect(UNIT,0x1000,UC_PROT_READ);u.emu_start(BASE+data['load_start']+DELTA,BASE+0x27dc6f0);assert u.reg_read(UC_X86_REG_RDX)==model;count+=1
print('PASS',count,'independent combat actor guards, read-only identity/stats region, cold/destroyed-cache fallback, both costume branches, proxy/polymorph exclusion, engine volatile clobbers, all nonvolatile registers, real CALL stack/float arguments and weapon aliases; base',hex(BASE),'delta',hex(DELTA))
