"""Exercise the shipped native weapon payload. Requires Unicorn; no game execution."""
import json, pathlib, struct, sys
from unicorn import Uc, UC_ARCH_X86, UC_MODE_64, UC_HOOK_CODE
from unicorn.x86_const import *

SOURCE=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else pathlib.Path(__file__).resolve().parents[2]/'src/AtelierModLoader'
BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0
ROOT=SOURCE/'support/runtime';L=json.loads((ROOT/'layout.json').read_text());PAYLOAD=(ROOT/'selector.bin').read_bytes()
F={f['name']:f for f in L['functions']};M=0x10000000;STACK=M+0x8008
RIAS=6925989070529186645;SOPHIE=1747704331216962355;KLAUDIA=5759062853790003980;LARA=3588495634505174118;CORNERIA=7499772286339842104;WILBELL=3803810504458292047
WEAPON=1714724768;SKILL=485917566;FIELD_TYPE=97215984
APIS=[0xf91e55,0xcf10b0,0xcf1920,0xf8ec10,0x1483f40,0x49b97c0,0x49b9b50,0x1252cbe,0x123f7d0]
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def fixture(unit,same=True):
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);pages={BASE+(L['new_rva']&~4095),BASE+((L['new_rva']+4096)&~4095),BASE+(FIELD_TYPE&~4095)}|{BASE+(api&~4095) for api in APIS}
 for page in pages:u.mem_map(page,4096)
 u.mem_write(BASE+L['new_rva'],PAYLOAD)
 for api in APIS:u.mem_write(BASE+api,b'\xc3')
 for p,v in [(BASE+FIELD_TYPE,M+0x3000),(M+0x3058,M+0x3100),(M+0x31b8,M+0x3200),(M+0x3200,M+0x3300),(M+0x3378,M+0x3400),(M+0x3420,M+0x2000 if same else M+0x4000),(M+0x1020,M+0x2000),(M+0x2068,unit),(M+0x2198,M+0x1000),(M+0x1030,M+0x5000),(M+0x5010,M+0x5100),(M+0x5120,M+0x5200)]:w(u,p,v)
 u.mem_write(M+0x5018,struct.pack('<i',1));u.reg_write(UC_X86_REG_RCX,M+0x1000);u.reg_write(UC_X86_REG_RSP,STACK);u.reg_write(UC_X86_REG_R15,M+0x1000 if same else M+0x4000)
 if unit==LARA:
  u.mem_write(M+0x5018,struct.pack('<i',0))
  for p,v in [(M+0x1028,M+0x5300),(M+0x5318,M+0x5400),(M+0x5448,M+0x5500),(M+0x5510,M+0x5600),(M+0x5620,M+0x5200)]:w(u,p,v)
  for p,v in [(M+0x5320,2),(M+0x5428,482246557),(M+0x5440,WEAPON),(M+0x5518,1)]:u.mem_write(p,struct.pack('<i',v))
 return u
def run(u,name,stop):
 f=F[name];at=f['rva']-L['new_rva'];assert PAYLOAD[at:at+f['size']]==bytes.fromhex(f['code']);u.emu_start(BASE+f['rva'],stop)
count=0
for unit in [RIAS,SOPHIE]:
 for same in [False,True]:
  for show in [0,1]:
   for caller in [0x1252cbe,0x123f7d0]:
    for action in [1140284739,1669133939]:
     for timer in [.7,0.,float('nan')]:
      u=fixture(unit,same);w(u,STACK,BASE+caller);w(u,STACK+0x48,1);u.reg_write(UC_X86_REG_RDX,show);u.mem_write(M+0x34d8,struct.pack('<I',action));u.mem_write(M+0x3560,struct.pack('<f',timer))
      skip=unit!=RIAS and same and not show and caller==0x1252cbe and action==1140284739 and timer>0;run(u,'timed_draw',BASE+(caller if skip else 0xf91e55));assert u.reg_read(UC_X86_REG_RSP)==STACK+(8 if skip else 0);assert q(u,STACK+0x48)==(0 if same and unit!=RIAS else 1);count+=1
for unit in [CORNERIA,LARA,SOPHIE]:
 for same in [False,True]:
  for typ in [WEAPON,SKILL,808991765]:
   u=fixture(unit,same);u.reg_write(UC_X86_REG_RCX,unit);u.reg_write(UC_X86_REG_RDX,typ);u.reg_write(UC_X86_REG_R8,0x555);u.reg_write(UC_X86_REG_R9,1);run(u,'object_lookup',BASE+0xcf10b0);change=unit in [CORNERIA,LARA] and same and typ==WEAPON
   assert u.reg_read(UC_X86_REG_RCX)==(RIAS if change and unit==CORNERIA else unit);assert u.reg_read(UC_X86_REG_RDX)==(SKILL if change and unit==LARA else typ);assert u.reg_read(UC_X86_REG_R8)==(0 if change else 0x555);count+=1
for unit in [WILBELL,SOPHIE]:
 for same in [False,True]:
  for bone in [403,24,6]:
   u=fixture(unit,same);w(u,STACK+0x138,M+0x1000 if same else M+0x4000);u.reg_write(UC_X86_REG_R8,bone);u.reg_write(UC_X86_REG_RDX,0x555);u.reg_write(UC_X86_REG_R9,0x666);run(u,'broom_attachment',BASE+0xcf1920)
   assert u.reg_read(UC_X86_REG_R8)==(24 if unit==WILBELL and same and bone==403 else bone);assert u.reg_read(UC_X86_REG_RDX)==0x555 and u.reg_read(UC_X86_REG_R9)==0x666;count+=1
GRIP_UNITS=[KLAUDIA,LARA,WILBELL,CORNERIA]
for unit in GRIP_UNITS+[SOPHIE]:
 for same in [False,True]:
  for action in [1140284739,1869551551,1182208632]:
   for active in [0,1]:
    u=fixture(unit,same);w(u,STACK,M);w(u,STACK+0x28,0x5678);u.reg_write(UC_X86_REG_RBX,0x9876);u.mem_write(M+0x34d8,struct.pack('<I',action));u.mem_write(M+0x367e,bytes([active]));calls=[]
    def hook(uc,addr,size,_):
     if addr-BASE not in [0xf8ec10,0x1483f40,0x49b97c0,0x49b9b50]:return
     sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;calls.append(addr-BASE)
     if addr-BASE==0xf8ec10:assert q(uc,sp+0x28)==0x5678
     if addr-BASE==0x1483f40:assert uc.reg_read(UC_X86_REG_RCX)==M+0x5200
     if addr-BASE==0x49b9b50:assert bytes(uc.mem_read(uc.reg_read(UC_X86_REG_RDX),28))==struct.pack('<7f',-.0541627407,0.,-.0139774811,.5,-.5,.5,-.5)
     for reg in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(reg,0xdead)
     uc.reg_write(UC_X86_REG_RAX,M+0x6000);ret=q(uc,sp);uc.reg_write(UC_X86_REG_RSP,sp+8);uc.reg_write(UC_X86_REG_RIP,ret)
    u.hook_add(UC_HOOK_CODE,hook);run(u,'klaudia_grip',M);expected=unit in GRIP_UNITS and same and active and action in [1140284739,1869551551]
    assert len(calls)==(4 if expected else 1);assert u.reg_read(UC_X86_REG_RBX)==0x9876 and u.reg_read(UC_X86_REG_RSP)==STACK+8;count+=1
print('PASS',count,'shipped weapon payload cases at',hex(BASE))
