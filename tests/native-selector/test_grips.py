import sys,json,struct,pathlib
from unicorn import *
from unicorn.x86_const import *
SOURCE=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else pathlib.Path(__file__).resolve().parents[2]/'src/AtelierModLoader'
BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0
support=SOURCE/'support/runtime';layout=json.loads((support/'layout.json').read_text());payload=(support/'selector.bin').read_bytes();functions={f['name']:f for f in layout['functions']};main=functions['field_equipment_grip'];aux=functions['field_weapon_visibility']
for f in [main,aux]:assert payload[f['rva']-layout['new_rva']:f['rva']-layout['new_rva']+f['size']]==bytes.fromhex(f['code'])
sizes=[(0x6711e00,len(layout['weapon_grip_rules'])*16),(0x6711f00,28),(0x6711f20,28),(0x6711f40,28),(0x6711f60,12),(0x6711f80,24),(0x6711fa0,28)]
d=dict(main,aux=aux,rules=layout['weapon_grip_rules'],blocks=[{'rva':r,'data':payload[r-layout['new_rva']:r-layout['new_rva']+n].hex()} for r,n in sizes]);assert bytes.fromhex(d['blocks'][0]['data'])==b''.join(struct.pack('<QII',*r) for r in d['rules'])
M=0x10000000;STACK=M+0xf0008
APIS=[0xf8ec10,0x859d10,0x1483f40,0x49b97c0,0x14382d0,0xa52040,0x49b9970,0x49b9b50,0x49b9760,0x85a380]
R={u:(mask,flags) for u,mask,flags in d['rules']};VALERIA=4979147540429202173;PLACTHA=894414068988709786;IZANA=3955217441086782382;CORNERIA=7499772286339842104;WILBELL=3803810504458292047
NONVOL=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
count=0
for unit in list(R)+[6925989070529186645,1747704331216962355]:
 for own in [False,True]:
  for action in [1140284739,1869551551,1182208632,509790102,1669133939]:
   for active in [0,1]:
    u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x100000)
    for page in {BASE+(d['rva']&~4095),BASE+(97215984&~4095)}|{BASE+(api&~4095) for api in APIS}:u.mem_map(page,4096)
    u.mem_write(BASE+d['rva'],bytes.fromhex(d['code']))
    u.mem_write(BASE+d['aux']['rva'],bytes.fromhex(d['aux']['code']))
    for block in d['blocks']:u.mem_write(BASE+block['rva'],bytes.fromhex(block['data']))
    for api in APIS:u.mem_write(BASE+api,b'\xc3')
    for p,v in [(BASE+97215984,M+0x3000),(M+0x3058,M+0x3100),(M+0x31b8,M+0x3200),(M+0x3200,M+0x3300),(M+0x3378,M+0x3400),(M+0x3420,M+0x2000 if own else M+0x4000),(M+0x1020,M+0x2000),(M+0x2068,unit),(M+0x1028,M+0x5000),(M+0x5018,M+0x5100),(STACK,M),(STACK+0x28,0x5678)]:w(u,p,v)
    u.mem_write(M+0x34d8,struct.pack('<I',action));u.mem_write(M+0x367e,bytes([active]));weapons=[(111,24)]
    if unit==VALERIA:weapons=[(6077184422392484576,24),(4850540953527110161,23)]
    if unit==IZANA:weapons=[(2863902882904634621,24),(5613428897339619584,23)]
    if unit==PLACTHA:weapons=[(4843832934721704947,23),(1765090614922515149,403)]
    if unit==WILBELL:weapons=[(6671200713297071378,403)]
    groups=[(1714724768,weapons),(482246557,[(222,24)])]
    if unit==CORNERIA:groups.append((485917566,[(5556147928660424636,24)]))
    u.mem_write(M+0x5020,struct.pack('<i',len(groups)));objects={};transforms={};parents={};index=0
    for g,(typ,items) in enumerate(groups):
     lst=M+0x6000+g*0x200;arr=M+0x7000+g*0x200;entry=M+0x5120+g*24;u.mem_write(entry+8,struct.pack('<i',typ));w(u,entry+16,lst);w(u,lst+16,arr);u.mem_write(lst+24,struct.pack('<i',len(items)))
     for j,(wid,bone) in enumerate(items):
      obj=M+0x10000+index*0x100;tr=M+0x20000+index*0x100;index+=1;w(u,arr+32+j*8,obj);w(u,obj+16,M+0xe0000);w(u,obj+32,wid);u.mem_write(obj+56,struct.pack('<i',bone));objects[obj]=(wid,bone,typ);transforms[obj]=tr;parents[tr]=M+(0x40200 if unit==VALERIA else 0x40100 if bone==23 else 0x40000)
    for j,reg in enumerate(NONVOL):u.reg_write(reg,0xabc000+j)
    u.reg_write(UC_X86_REG_RCX,M+0x1000);u.reg_write(UC_X86_REG_R8,1);u.reg_write(UC_X86_REG_XMM1,0x3f19999a);u.reg_write(UC_X86_REG_XMM3,0x3e4ccccd);u.reg_write(UC_X86_REG_RSP,STACK);calls=[];priority=[];poses=[];reparent=[];rootreset=[];scales=[]
    def hook(uc,addr,size,_):
     api=addr-BASE
     if api not in APIS:return
     sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;calls.append(api);cx=uc.reg_read(UC_X86_REG_RCX);dx=uc.reg_read(UC_X86_REG_RDX);r8=uc.reg_read(UC_X86_REG_R8);result=0xdead
     if api==0xf8ec10:assert cx==M+0x1000 and q(uc,sp+0x28)==0x5678 and r8==1;assert uc.reg_read(UC_X86_REG_XMM1)==0x3f19999a and uc.reg_read(UC_X86_REG_XMM3)==0x3e4ccccd
     elif api==0x859d10:assert dx in [0,1];priority.append((objects[cx][0],dx));uc.mem_write(cx+0x58,b'\1')
     elif api==0x1483f40:result=transforms[cx]
     elif api==0x49b97c0:result=parents[cx]
     elif api==0x14382d0:
      assert cx in [M+0x2000,M+0x40400];result=M+(0x41100 if cx==M+0x40400 else 0x41000)
     elif api==0xa52040:
      assert (cx==M+0x41000 and dx in [16,23,24]) or (cx==M+0x41100 and dx==22),(hex(cx),dx)
      result=M+(0x40400 if dx==16 else 0x40300 if dx==22 else 0x40000 if dx==24 else 0x40100)
     elif api==0x49b9970:assert cx in parents and dx==M+0x40300 and r8==0;parents[cx]=dx;reparent.append(cx)
     elif api==0x49b9b50:
      values=struct.unpack('<7f',bytes(uc.mem_read(dx,12))+bytes(uc.mem_read(r8,16)))
      if cx in parents:assert unit==PLACTHA and parents[cx]==M+0x40300;poses.append(cx);assert abs(values[6]+0.6087614290087207)<1e-6 and abs(values[4]+0.7933533402912352)<1e-6 and abs(values[2]+.0239774811)<1e-6 and abs(values[3])<1e-6 and abs(values[5])<1e-6
      else:poses.append(cx);assert cx in [M+0x40000,M+0x40100];assert values[6] in [.5,-.5]
     elif api==0x49b9760:assert cx in parents and tuple(struct.unpack('<3f',uc.mem_read(dx,12)))==(1.,1.,1.);scales.append(cx)
     elif api==0x85a380:assert cx in objects and dx==1 and r8==M+0x1020
     for reg in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(reg,0xdead)
     for reg in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(reg,0xdead)
     uc.reg_write(UC_X86_REG_RAX,result);ret=q(uc,sp);uc.reg_write(UC_X86_REG_RSP,sp+8);uc.reg_write(UC_X86_REG_RIP,ret)
    u.hook_add(UC_HOOK_CODE,hook);u.emu_start(BASE+d['rva'],M)
    mask,flags=R.get(unit,(0,0));allowed=own and unit in R;actionmask=1 if action in [1140284739,1869551551] else 2 if action in [1182208632,509790102] else 0;grip=allowed and active and bool(mask&actionmask)
    wanted=[]
    if allowed:
     if unit==CORNERIA:wanted=[(111,0),(5556147928660424636,0)]
     elif unit==IZANA:wanted=[(5613428897339619584,0)]
     elif unit==VALERIA:wanted=[(6077184422392484576,int(bool(grip))),(4850540953527110161,int(bool(grip)))]
     elif unit==PLACTHA:wanted=[(4843832934721704947,int(bool(grip)))]
    assert priority==wanted,(unit,own,action,active,priority,wanted)
    expected=2 if unit==VALERIA else 0 if unit in [IZANA,CORNERIA] else 1
    assert len(poses)==(expected if grip else 0),(unit,own,action,active,poses)
    assert len(reparent)==(1 if grip and unit==PLACTHA else 0);assert not rootreset
    assert len(scales)==(2 if grip and unit==VALERIA else 1 if grip and unit==PLACTHA else 0)
    for j,reg in enumerate(NONVOL):assert u.reg_read(reg)==0xabc000+j
    assert u.reg_read(UC_X86_REG_RSP)==STACK+8;count+=1
print('PASS',count,'field/battle, two-hand, running/standing, prop suppression, book reparent, volatile-clobber and ABI cases at',hex(BASE))
