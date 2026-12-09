"""Exercise ACTUAL C#-personalized equipment payloads exported by --self-test.
ATELIER_OPTIONS_TEST_OUTPUT=<dir> loader.exe --self-test, then python test_options.py <dir> [ASLR base].
"""
import json,pathlib,struct,sys
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE
from unicorn.x86_const import *
ROOT=pathlib.Path(__file__).resolve().parents[2];DATA=pathlib.Path(sys.argv[1]);BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0;VARIANTS='variants' in sys.argv
ROSTER=json.loads((ROOT/'tests/native-selector/roster.json').read_text());M=0x10000000;STACK=M+0xf0008
APIS=[0xf8ec10,0x859d10,0x1483f40,0x49b97c0,0x14382d0,0xa52040,0x49b9970,0x49b9b50,0x49b9760,0x85a380,0xcf10b0]
REGS=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
cases=0
for mode in ['rod','none','grip']:
 payload=(DATA/(mode+'.bin')).read_bytes();layout=json.loads((DATA/(mode+'.json')).read_text());NEW=layout['new_rva'];LOCATION=BASE+NEW+DELTA;rules={r[0]:(r[1],r[2]) for r in layout['weapon_grip_rules']}
 for char in ROSTER:
  unit=char['id'];actual=unit+1 if VARIANTS and char['index']<8 else unit;row=payload[0x3000+char['index']*128:0x3080+char['index']*128];mask,flags=struct.unpack_from('<II',row,8)
  for own in [False,True]:
   for action in [1140284739,1869551551,1182208632,509790102,1669133939]:
    for active in [False,True]:
     u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x100000);u.mem_map(LOCATION,0x4000)
     for page in {BASE+(97215984&~4095)}|{BASE+(api&~4095) for api in APIS}:u.mem_map(page,4096)
     # Apply the same external displacement relocation as ReslerianaRuntime.
     relocated=bytearray(payload)
     for at in layout['external_rel32_fixups']:struct.pack_into('<i',relocated,at,struct.unpack_from('<i',relocated,at)[0]-DELTA)
     u.mem_write(LOCATION,bytes(relocated));u.mem_write(M,b'\xc3')
     for api in APIS:u.mem_write(BASE+api,b'\xc3')
     for p,v in [(BASE+97215984,M+0x3000),(M+0x3058,M+0x3100),(M+0x31b8,M+0x3200),(M+0x3200,M+0x3300),(M+0x3378,M+0x3400),(M+0x3420,M+0x2000 if own else M+0x4000),(M+0x1020,M+0x2000),(M+0x2068,actual),(M+0x2070,unit if actual!=unit else 0),(M+0x1028,M+0x5000),(M+0x5018,M+0x5100),(STACK,M),(STACK+0x28,0x5678)]:w(u,p,v)
     u.mem_write(M+0x34d8,struct.pack('<I',action));u.mem_write(M+0x367e,bytes([active]));u.mem_write(M+0x5020,struct.pack('<I',2));objects={};transforms={};parents={}
     for g,typ in enumerate([1714724768,485917566]):
      lst=M+0x6000+g*0x200;arr=M+0x7000+g*0x200;entry=M+0x5120+g*24;u.mem_write(entry+8,struct.pack('<I',typ));w(u,entry+16,lst);w(u,lst+16,arr);u.mem_write(lst+24,struct.pack('<I',2))
      for j,bone in enumerate([24,23]):
       obj=M+0x10000+(g*2+j)*0x100;tr=obj+0x10000;w(u,arr+32+j*8,obj);w(u,obj+16,M+0xe0000);u.mem_write(obj+56,struct.pack('<I',bone));objects[obj]=(typ,bone);transforms[obj]=tr;parents[tr]=M+(0x40100 if bone==23 else 0x40000)
     for i,reg in enumerate(REGS):u.reg_write(reg,0xabc000+i)
     u.reg_write(UC_X86_REG_RCX,M+0x1000);u.reg_write(UC_X86_REG_R8,1);u.reg_write(UC_X86_REG_RSP,STACK);calls=[];poses=[]
     def hook(uc,addr,size,_):
      api=addr-BASE
      if api not in APIS:return
      sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;cx=uc.reg_read(UC_X86_REG_RCX);dx=uc.reg_read(UC_X86_REG_RDX);r8=uc.reg_read(UC_X86_REG_R8);result=0xdead
      if api==0xf8ec10:assert cx==M+0x1000 and q(uc,sp+0x28)==0x5678
      elif api==0x859d10:calls.append((objects[cx],dx));assert dx in [0,1]
      elif api==0x1483f40:result=transforms[cx]
      elif api==0x49b97c0:result=parents[cx]
      elif api==0x14382d0:result=M+(0x41100 if cx==M+0x40400 else 0x41000)
      elif api==0xa52040:result=M+(0x40400 if dx==16 else 0x40300 if dx==22 else 0x40000 if dx==24 else 0x40100)
      elif api==0x49b9970:parents[cx]=dx
      elif api==0x49b9b50:
       pose=bytes(uc.mem_read(dx,12))+bytes(uc.mem_read(r8,16));poses.append((cx,pose));offset=72 if cx in parents else 44 if cx==M+0x40100 else 16;assert pose==row[offset:offset+28]
      elif api==0x49b9760:assert tuple(struct.unpack('<3f',uc.mem_read(dx,12)))==(1.,1.,1.)
      for reg in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(reg,0xdead)
      for reg in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(reg,0xdead)
      uc.reg_write(UC_X86_REG_RAX,result);dest=q(uc,sp);uc.reg_write(UC_X86_REG_RSP,sp+8);uc.reg_write(UC_X86_REG_RIP,dest)
     u.hook_add(UC_HOOK_CODE,hook);u.emu_start(LOCATION+0x2400,M)
     is_smash=action!=1669133939;grip=own and active and is_smash and mode!='none'
     if not own:assert not calls and not poses
     elif mode=='none':assert len(calls)==4 and all(show==0 for _,show in calls) and not poses
     elif mode=='rod':assert len(calls)==4 and all(show==(int(grip) if typ==1714724768 else 0) for (typ,bone),show in calls);assert len(poses)==(2 if grip else 0)
     else:
      if flags&16:assert not poses and all(show==0 for _,show in calls)
      elif grip:assert poses
      else:assert not poses
     for i,reg in enumerate(REGS):assert u.reg_read(reg)==0xabc000+i
     assert u.reg_read(UC_X86_REG_RSP)==STACK+8;cases+=1
  # The query helper redirects only this field WeaponControl's WEAPON request.
  for own in [False,True]:
   for typ in [1714724768,485917566,808991765]:
    u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(LOCATION,0x4000);u.mem_map(BASE+(97215984&~4095),4096);u.mem_map(BASE+(0xcf10b0&~4095),4096);relocated=bytearray(payload)
    for at in layout['external_rel32_fixups']:struct.pack_into('<i',relocated,at,struct.unpack_from('<i',relocated,at)[0]-DELTA)
    u.mem_write(LOCATION,bytes(relocated))
    for p,v in [(BASE+97215984,M+0x3000),(M+0x3058,M+0x3100),(M+0x31b8,M+0x3200),(M+0x3200,M+0x3300),(M+0x3378,M+0x3400),(M+0x3420,M+0x2000),(M+0x2198,M+0x1000),(M+0x2068,actual),(M+0x2070,unit if actual!=unit else 0)]:w(u,p,v)
    u.reg_write(UC_X86_REG_RCX,actual);u.reg_write(UC_X86_REG_RDX,typ);u.reg_write(UC_X86_REG_R8,0x555);u.reg_write(UC_X86_REG_R15,M+0x1000 if own else M+0x4000);u.emu_start(LOCATION+0x2c00,BASE+0xcf10b0)
    changed=own and typ==1714724768;assert u.reg_read(UC_X86_REG_RCX)==(6925989070529186645 if changed and mode=='rod' else actual);assert u.reg_read(UC_X86_REG_RDX)==(485917566 if changed and mode!='rod' and unit==3588495634505174118 else typ);cases+=1
print('PASS',cases,'personalized equipment/query field-vs-battle, all29 chars, standing/running/idle, none/rod/grip, pose bytes, volatile clobbers and Win64 preserved registers at',hex(BASE),'allocation delta',hex(DELTA),'variants',VARIANTS)
