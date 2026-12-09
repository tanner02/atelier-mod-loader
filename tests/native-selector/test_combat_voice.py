"""Read-only voice ABI/provenance/cue coverage; generated JSON or actual C# payload exports."""
import json,pathlib,struct,sys,itertools
sys.path.insert(0,r'C:/Users/Tanner/Documents/Codex/2026-10-22/i-x20/work/pylibs')
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE,UC_PROT_READ
from unicorn.x86_const import *
p=pathlib.Path(sys.argv[1]);BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0
spec=json.loads((pathlib.Path(__file__).parent/'combat-voice-code.json').read_text());data=spec;prepared=None
if p.is_dir():
 name=sys.argv[4] if len(sys.argv)>4 else 'lara';blob=(p/(name+'.bin')).read_bytes();layout=json.loads((p/(name+'.json')).read_text());data={'new_rva':layout['new_rva'],'blocks':[{'offset':r[0],'hex':blob[r[0]:r[1]].hex()} for r in layout['runtime_functions_relative'] if 0xa000<=r[0]<0xbe00],'fixups':[f for f in layout['external_rel32_fixups'] if 0xa000<=f<0xbe00]};prepared=blob[0xb800:0xba00]
else:data=json.loads(p.read_text())
M=0x10000000;UNIT=M+0x1000;CTRL=M+0x2000;OBJ=M+0x3000;NAME=M+0x4000;CLOSURE=M+0x5000;SP=M+0x9000;STOP=M+0xf000
NV=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
ARGS=[UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9]
MODES=[(154489490,0,955696985,'P_ATELIER_LARA_RIAS_COMBAT'),(415550530,5,2146417845,'P_ATELIER_GERON_SLADE_COMBAT')]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def run(mode,off=0xa020,group=None,slot=0,char=None,proxy=0,poly=0,control=True,loaded=True,obj=True,native=True,name='auto',original=None,unit=True,closure=True):
 voice,donor,donorvoice,root=mode;ids=spec['cue_groups'][str(voice)];group=ids[0] if group is None else group;char=donor if char is None else char;original=donorvoice if original is None else original;name=root+'(Clone)' if name=='auto' else name
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(BASE+data['new_rva']+DELTA+0xa000,0x2000)
 for rva in [0x49ab550,0x1cd5350]:u.mem_map(BASE+(rva&~4095),4096);u.mem_write(BASE+rva,b'\xc3')
 for b in data['blocks']:
  code=bytearray.fromhex(b['hex'])
  for f in data['fixups']:
   i=f-b['offset']
   if 0<=i<=len(code)-4:struct.pack_into('<i',code,i,struct.unpack_from('<i',code,i)[0]-DELTA)
  u.mem_write(BASE+data['new_rva']+DELTA+b['offset'],bytes(code))
 cfg=bytearray(0x200);struct.pack_into('<5i',cfg,0,voice,donor,donorvoice,len(root),len(ids));cfg[24:24+len(root)*2]=root.encode('utf-16le')
 for i,v in enumerate(ids):struct.pack_into('<i',cfg,0x100+i*4,v)
 u.mem_write(BASE+data['new_rva']+DELTA+0xb800,prepared or bytes(cfg))
 for i,r in enumerate(NV):u.reg_write(r,0xabc000+i)
 u.reg_write(UC_X86_REG_RBX,CLOSURE if closure else 0);expectednv={r:u.reg_read(r) for r in NV}
 for r,v in zip(ARGS,[M+0x6000,UNIT if unit else 0,0x123456,0xdeadbeef]):u.reg_write(r,v)
 u.mem_write(SP,bytes(range(160)));w(u,SP-8,STOP);u.reg_write(UC_X86_REG_RSP,SP-8)
 w(u,UNIT+0x48,CTRL if control else 0);u.mem_write(UNIT+0xbc,struct.pack('<i',slot));u.mem_write(UNIT+0xe0,struct.pack('<i',char));w(u,UNIT+0x258,proxy);u.mem_write(UNIT+0x260,struct.pack('<i',poly))
 u.mem_write(CTRL+0x91,bytes([int(loaded)]));w(u,CTRL+0x28,OBJ if obj else 0);w(u,OBJ+0x10,M+0x7000 if native else 0);u.mem_write(CLOSURE+0x14,struct.pack('<i',group))
 if name is not None:u.mem_write(NAME+0x10,struct.pack('<i',len(name))+name.encode('utf-16le'))
 calls=[]
 def hook(uc,addr,size,_):
  if addr not in [BASE+0x49ab550,BASE+0x1cd5350]:return
  assert uc.reg_read(UC_X86_REG_RSP)%16==8
  if addr==BASE+0x1cd5350:
   assert [uc.reg_read(r) for r in ARGS[:3]]==[M+0x6000,UNIT if unit else 0,0x123456];value=original
  else:
   assert uc.reg_read(UC_X86_REG_RCX)==OBJ and uc.reg_read(UC_X86_REG_RDX)==0;value=NAME if name is not None else 0
  calls.append(addr)
  for r in ARGS+[UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdeadcafe)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
  uc.reg_write(UC_X86_REG_RAX,value)
 u.hook_add(UC_HOOK_CODE,hook)
 before=[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]];stack=bytes(u.mem_read(SP-8,168))
 for x in [UNIT,CTRL,OBJ]:u.mem_protect(x,0x1000,UC_PROT_READ)
 u.emu_start(BASE+data['new_rva']+DELTA+off,STOP,count=3000)
 effective=0x3e41e20c if off==0xa000 else group if closure else 0
 eligible=original==donorvoice and unit and 0<=slot<=5 and char==donor and not proxy and not poly and control and loaded and obj and native and effective in ids and name in [root,root+'(Clone)']
 assert u.reg_read(UC_X86_REG_RAX)==(voice if eligible else original),(mode,off,group,slot,char,name)
 assert u.reg_read(UC_X86_REG_RSP)==SP and bytes(u.mem_read(SP-8,168))==stack
 assert all(u.reg_read(r)==v for r,v in expectednv.items())
 assert before==[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]]
 assert calls.count(BASE+0x1cd5350)==1
count=0
modes=MODES if prepared is None else [next(x for x in MODES if x[0]==struct.unpack_from('<i',prepared)[0])]
allgroups=json.loads((pathlib.Path(__file__).parent/'combat-voice-cues.json').read_text())['all_group_ids']
for mode in modes:
 for group in allgroups:run(mode,group=group);count+=1
 for slot,char,name in itertools.product([-1,0,1,5,6,9],[0,1,5,7,-1],[mode[3],mode[3]+'(Clone)',mode[3]+'x',mode[3].lower(),None]):run(mode,slot=slot,char=char,name=name);count+=1
 for prop in ['unit','control','loaded','obj','native','closure']:run(mode,**{prop:False});count+=1
 for prop in ['proxy','poly']:run(mode,**{prop:1});count+=1
 for orig in [0,1,955696985,2146417845]:run(mode,original=orig);count+=1
 run(mode,off=0xa000);count+=1
print('PASS',count,'voice ABI/provenance/cue fallback cases; all1147cuegroups,volatileclobbers/nonvolatilepreservation; base',hex(BASE),'delta',hex(DELTA))

