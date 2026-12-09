"""Independent ABI/GC contract tests for the battle prewarm await adapter.
Uses actual C# exports when given their directory. Engine APIs are mocked;
this establishes dependency composition, not observed Unity loading behavior.
"""
import json,pathlib,struct,sys,itertools
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE
from unicorn.x86_const import *
source=pathlib.Path(sys.argv[1]);KEY=next((x.split('=',1)[1] for x in sys.argv if x.startswith('choice=')),'marie-rias');NAME=next((x.split('=',1)[1] for x in sys.argv if x.startswith('name=')),None);BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0;NEW=0x6710000
if source.is_dir():
 name=NAME or ('combat-equipment-outfit' if 'combined' in sys.argv else 'combat');blob=(source/(name+'.bin')).read_bytes();layout=json.loads((source/(name+'.json')).read_text());record=next(r for r in layout['runtime_functions_relative'] if r[0]==0x8000);code=bytearray(blob[0x8000:record[1]]);fixups=[f-0x8000 for f in layout['external_rel32_fixups'] if 0x8000<=f<record[1]]
else:
 data=json.loads(source.read_text());code=bytearray.fromhex(data['prewarm']);fixups=[f-0x8000 for f in data['fixups'] if 0x8000<=f<0x9000]
for at in fixups:struct.pack_into('<i',code,at,struct.unpack_from('<i',code,at)[0]-DELTA)
M=0x10000000;SP=M+0xd008;LOADER=M+0x3000;UNIT=M+0x4000;GO=M+0x4100;ARRAY=M+0x5000;SOURCE_A=M+0x6000;SOURCE_B=M+0x6100;JOINED=M+0x6200;TOKEN=M+0xf000;SYN=json.loads((pathlib.Path(__file__).parent/('combat-code.json' if KEY=='marie-rias' else 'combat-code-'+KEY+'.json')).read_text())['synthetic'] if source.is_dir() else data['synthetic']
META={0x5ca9878:M+0x7000,0x5d21720:M+0x7100,0x5d219d0:M+0x7200}
API=[0x41ced80,0x34a4f0,0x33090a0,0x1a1da40,0x1a1c980,0x2a0a30,0x2f3bb0,0x2a1df0,0x41cc070,0x2c2870]
nonvolatile=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
count=0
for cache,cancel,original_source,result_token in itertools.product(['cold','warm','no-singleton','invalid-go'],[0,0xc0ffee0,0xdeadbad0],[SOURCE_A,0],[0x4321,0xf234]):
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(BASE+NEW+DELTA+0x8000,0x1000);u.mem_write(BASE+NEW+DELTA+0x8000,bytes(code))
 for page in {BASE+(a&~4095) for a in API}|{BASE+(a&~4095) for a in META}:u.mem_map(page,4096)
 for a in API:u.mem_write(BASE+a,b'\xc3')
 for a,v in META.items():w(u,BASE+a,v)
 w(u,UNIT+0x18,GO if cache=='warm' else 0);u.mem_write(TOKEN-4,b'\xa5'*12);w(u,SP,M+0xff00);w(u,SP+0x28,M+0x7300)
 for i,r in enumerate(nonvolatile):u.reg_write(r,0xabc000+i)
 u.reg_write(UC_X86_REG_RCX,1);u.reg_write(UC_X86_REG_RDX,8);u.reg_write(UC_X86_REG_R8,cancel);u.reg_write(UC_X86_REG_R9,TOKEN);u.reg_write(UC_X86_REG_RSP,SP)
 calls=[];barriers=[];tasks=[]
 def hook(uc,addr,size,_):
  api=addr-BASE
  if api not in API:return
  sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;cx=uc.reg_read(UC_X86_REG_RCX);dx=uc.reg_read(UC_X86_REG_RDX);r8=uc.reg_read(UC_X86_REG_R8);r9=uc.reg_read(UC_X86_REG_R9);result=0;calls.append(api)
  if api==0x41ced80:
   assert (cx,dx,r8)==(1,8,cancel) and q(uc,sp+0x28)==M+0x7300
   uc.mem_write(r9,struct.pack('<H',0x1234));result=original_source
  elif api==0x34a4f0:assert cx-BASE in META
  elif api==0x33090a0:assert cx==META[0x5ca9878];result=0 if cache=='no-singleton' else LOADER
  elif api==0x1a1da40:assert cx==LOADER and dx==SYN;result=UNIT if cache in ['warm','invalid-go'] else 0
  elif api==0x1a1c980:
   assert dx==LOADER and r8==SYN;w(uc,cx,SOURCE_B);uc.mem_write(cx+8,struct.pack('<H',0x5678));result=cx
  elif api in [0x2a0a30,0x2f3bb0]:
   assert cx==META[0x5d21720] and dx==2;w(uc,ARRAY,META[0x5d21720]);w(uc,ARRAY+0x18,2);result=ARRAY
  elif api==0x2a1df0:
   assert cx==ARRAY and dx in [ARRAY+0x20,ARRAY+0x30] and r8 in [original_source,SOURCE_B];barriers.append((dx,r8));w(uc,dx,r8)
  elif api==0x41cc070:
   assert dx==ARRAY and r8==0;tasks=[(q(uc,ARRAY+0x20),struct.unpack('<H',uc.mem_read(ARRAY+0x28,2))[0]),(q(uc,ARRAY+0x30),struct.unpack('<H',uc.mem_read(ARRAY+0x38,2))[0])]
   assert tasks==[(original_source,0x1234),(SOURCE_B,0x5678)]
   w(uc,cx,JOINED);uc.mem_write(cx+8,struct.pack('<H',result_token));result=cx
  elif api==0x2c2870:assert cx==META[0x5d219d0]
  for r in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdead)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
  uc.reg_write(UC_X86_REG_RAX,result);dest=q(uc,sp);uc.reg_write(UC_X86_REG_RSP,sp+8);uc.reg_write(UC_X86_REG_RIP,dest)
 u.hook_add(UC_HOOK_CODE,hook);u.emu_start(BASE+NEW+DELTA+0x8000,M+0xff00)
 cold=cache in ['cold','invalid-go'];assert calls.count(0x41ced80)==1
 assert u.reg_read(UC_X86_REG_RAX)==(JOINED if cold else original_source)
 assert struct.unpack('<H',u.mem_read(TOKEN,2))[0]==(result_token if cold else 0x1234)
 assert u.mem_read(TOKEN-4,4)==b'\xa5'*4 and u.mem_read(TOKEN+2,6)==b'\xa5'*6
 assert calls.count(0x1a1c980)==int(cold) and calls.count(0x41cc070)==int(cold)
 if cold:
  for slot,ref in [(ARRAY+0x20,original_source),(ARRAY+0x30,SOURCE_B)]:
   if ref:assert (slot,ref) in barriers
 for i,r in enumerate(nonvolatile):assert u.reg_read(r)==0xabc000+i
 assert u.reg_read(UC_X86_REG_RSP)==SP+8;count+=1
print('PASS',count,'independent prewarm native ABI, actual await dependency pairs, original frame/cancellation-token forwarding, warm-cache deduplication, source/token return adapter, ushort canaries, array capacity and GC reference barriers; base',hex(BASE),'delta',hex(DELTA))
