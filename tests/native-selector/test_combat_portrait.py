"""Read-only emulator tests for actual generated/prepared Marie portrait helpers."""
import json,pathlib,struct,sys,itertools
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE,UC_PROT_READ
from unicorn.x86_const import *
p=pathlib.Path(sys.argv[1]);KEY=next((x.split('=',1)[1] for x in sys.argv if x.startswith('choice=')),'marie-rias');NAME=next((x.split('=',1)[1] for x in sys.argv if x.startswith('name=')),None);BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0
if p.is_dir():
 name=NAME or ('combat-equipment-outfit' if 'combined' in sys.argv else 'combat');blob=(p/(name+'.bin')).read_bytes();layout=json.loads((p/(name+'.json')).read_text());data={'new_rva':layout['new_rva'],'blocks':[{'offset':r[0],'hex':blob[r[0]:r[1]].hex()} for r in layout['runtime_functions_relative'] if 0x9000<=r[0]<0x9e00],'fixups':[f for f in layout['external_rel32_fixups'] if 0x9000<=f<0x9e00]}
 fixture=json.loads((pathlib.Path(__file__).parent/('combat-portrait-code.json' if KEY=='marie-rias' else 'combat-portrait-code-'+KEY+'.json')).read_text());data.update({k:fixture[k] for k in ['root_name','portrait','portrait_keys','donor_character']})
else:data=json.loads(p.read_text())
M=0x10000000;UNIT=M+0x1000;CTRL=M+0x2000;OBJ=M+0x3000;NAME=M+0x4000;SP=M+0x9000
NV=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
ARGS=[UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9]
ROOT=data.get('root_name','P_ATELIER_MARIE_RIAS_COMBAT');KEYS=data.get('portrait_keys',[2037890332964171439,8127925893649622812,3349376878508150149,5676678550637621922]);MARIE=data.get('portrait',1055940187934829470);DONOR=data.get('donor_character',0)

def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def run(off,actorreg,key=KEYS[0],slot=0,char=DONOR,proxy=0,poly=0,control=True,loaded=True,obj=True,native=True,name=ROOT+'(Clone)',unit=True):
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(BASE+data['new_rva']+DELTA+0x9000,0x1000)
 for rva in [0x49ab550,0x980000]:u.mem_map(BASE+(rva&~4095),4096);u.mem_write(BASE+rva,b'\xc3')
 for b in data['blocks']:
  code=bytearray.fromhex(b['hex'])
  for f in data['fixups']:
   i=f-b['offset']
   if 0<=i<=len(code)-4:struct.pack_into('<i',code,i,struct.unpack_from('<i',code,i)[0]-DELTA)
  u.mem_write(BASE+data['new_rva']+DELTA+b['offset'],bytes(code))
 for i,r in enumerate(NV):u.reg_write(r,0xabc000+i)
 actor=UNIT if unit else 0;u.reg_write(actorreg,actor)
 expectednv={r:u.reg_read(r) for r in NV}
 for r,v in zip(ARGS,[M+0x5000,key,M+0x6000,0xdeadbeef]):u.reg_write(r,v)
 u.mem_write(SP,bytes(range(160)));w(u,SP-8,M+0xf000);u.reg_write(UC_X86_REG_RSP,SP-8)
 w(u,UNIT+0x48,CTRL if control else 0);u.mem_write(UNIT+0xbc,struct.pack('<i',slot));u.mem_write(UNIT+0xe0,struct.pack('<i',char));w(u,UNIT+0x258,proxy);u.mem_write(UNIT+0x260,struct.pack('<i',poly))
 u.mem_write(CTRL+0x91,bytes([int(loaded)]));w(u,CTRL+0x28,OBJ if obj else 0);w(u,OBJ+0x10,M+0x7000 if native else 0)
 if name is not None:u.mem_write(NAME+0x10,struct.pack('<i',len(name))+name.encode('utf-16le'))
 calls=[]
 def hook(uc,addr,size,_):
  if addr!=BASE+0x49ab550:return
  assert uc.reg_read(UC_X86_REG_RSP)%16==8
  assert uc.reg_read(UC_X86_REG_RCX)==OBJ and uc.reg_read(UC_X86_REG_RDX)==0
  calls.append(True)
  for r in ARGS+[UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdeadcafe)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
  uc.reg_write(UC_X86_REG_RAX,NAME if name is not None else 0)
 u.hook_add(UC_HOOK_CODE,hook)
 before=[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]];stack=bytes(u.mem_read(SP-8,168))
 for x in [UNIT,CTRL,OBJ]:u.mem_protect(x,0x1000,UC_PROT_READ)
 u.emu_start(BASE+data['new_rva']+DELTA+off,BASE+0x980000,count=1000)
 eligible=key in KEYS and unit and 0<=slot<=5 and char==DONOR and not proxy and not poly and control and loaded and obj and native and name in [ROOT,ROOT+'(Clone)']
 assert u.reg_read(UC_X86_REG_RDX)==(MARIE if eligible else key),(off,key,slot,char,proxy,poly,control,loaded,obj,native,name)
 assert [u.reg_read(r) for r in [UC_X86_REG_RCX,UC_X86_REG_R8,UC_X86_REG_R9]]==[M+0x5000,M+0x6000,0xdeadbeef]
 assert u.reg_read(UC_X86_REG_RSP)==SP-8 and bytes(u.mem_read(SP-8,168))==stack
 assert all(u.reg_read(r)==v for r,v in expectednv.items())
 assert before==[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]]
 assert bool(calls)==(key in KEYS and unit and 0<=slot<=5 and char==DONOR and not proxy and not poly and control and loaded and obj and native)

count=0
for off,reg in [(0x9000,UC_X86_REG_RSI),(0x9020,UC_X86_REG_R15),(0x9040,UC_X86_REG_RBP)]:
 for key,slot,char,name in itertools.product(KEYS+[0,1234,9155162597764204715,6774630405570039480,4236636696548322445,4378947287904381514],[-1,0,1,5,6,9],[0,1,5,7,-1],[ROOT,ROOT+'(Clone)',ROOT+'x',ROOT.lower(),None]):
  if 'focused' in sys.argv and not ((slot==0 and char==DONOR) or (key==KEYS[0] and name==ROOT+'(Clone)')):continue
  run(off,reg,key,slot,char,name=name);count+=1
 for prop in ['unit','control','loaded','obj','native']:
  run(off,reg,**{prop:False});count+=1
 for prop in ['proxy','poly']:
  run(off,reg,**{prop:1});count+=1
 for name in ['','P_BM_HEROINE(Clone)',ROOT+'(clone)',ROOT+'(Clone)x',ROOT[:-1],ROOT[:10]+'X'+ROOT[11:]]:run(off,reg,name=name);count+=1
print('PASS',count,'portrait ABI/guard cases; nonvolatile registers, original stack arguments and actor/model memory preserved; base',hex(BASE),'delta',hex(DELTA))


