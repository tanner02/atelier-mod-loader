"""Offline native-state/ABI tests for follow-R3 core, fixtures or actual exports."""
import pathlib,json,struct,sys,itertools
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE,UC_PROT_READ
from unicorn.x86_const import *
p=pathlib.Path(sys.argv[1]);BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0
fixture=json.loads(pathlib.Path(__file__).with_name('auto-combat-code.json').read_text());d=fixture
if p.is_dir():
 name=next((x.split('=',1)[1] for x in sys.argv if x.startswith('name=')),('follow-r3-combined' if 'combined' in sys.argv else 'follow-r3'));blob=(p/(name+'.bin')).read_bytes();layout=json.loads((p/(name+'.json')).read_text());records={r[0]:r for r in layout['runtime_functions_relative']}
 blocks=[dict(b,hex=blob[b['offset']:records[b['offset']][1]].hex()) for b in fixture['blocks']];d=dict(fixture,blocks=blocks,fixups=[f for f in layout['external_rel32_fixups'] if any(b['offset']<=f<records[b['offset']][1] for b in blocks)],data=blob[0x10000:0x14000].hex())
else:d=json.loads(p.read_text())
NEW=d['new_rva'];ALLOC=BASE+NEW+DELTA;STATE=ALLOC+0x15000;M=0x10000000;OWNER=M+0x1000;UNIT=M+0x2000;CTRL=M+0x3000;CACHE=M+0x4000;GO=M+0x5000;LOADER=M+0x6000;SM=M+0x7000;SP=M+0x18008;TOKEN=M+0x19000;ARRAY=M+0x10000;CLASS=M+0x11000;A=M+0x12000;B=M+0x13000;JOIN=M+0x14000;INFO=M+0x15000
NV=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15];ARGS=[UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9];API=[0x34a4f0,0x33090a0,0x1a1da40,0x1a1c980,0x41ced80,0x2a0a30,0x2a1df0,0x41cc070,0x27dc6f0,0x27e34b0,0x30899a0]
rows=d['rows'];byindex={r['guest_roster_id']:r for r in rows}
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def q(u,p):return struct.unpack('<Q',u.mem_read(p,8))[0]
def wi(u,p,v):u.mem_write(p,struct.pack('<I',v&0xffffffff))
def ri(u,p):return struct.unpack('<I',u.mem_read(p,4))[0]
def frozen(u,index,actor=0):wi(u,STATE+8,index);w(u,STATE+0x10,OWNER);w(u,STATE+0x18,actor)
def make(index,cache='warm',getter_model=0,original=A,joined=JOIN,actual_getter=None):
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x20000);u.mem_map(ALLOC,0x20000);u.mem_write(ALLOC+0x10000,bytes.fromhex(d['data']));wi(u,STATE,d['magic']);wi(u,STATE+4,index);wi(u,STATE+8,0xffffffff);w(u,SM+0x18,OWNER)
 for b in d['blocks']:
  code=bytearray.fromhex(b['hex'])
  for f in d['fixups']:
   i=f-b['offset']
   if 0<=i<=len(code)-4:struct.pack_into('<i',code,i,struct.unpack_from('<i',code,i)[0]-DELTA)
  u.mem_write(ALLOC+b['offset'],bytes(code))
 # Prepared capture target can be B00 or the actual outfit wrapper4000.
 target=actual_getter or ALLOC+0xb00
 if p.is_dir():target=ALLOC+d['getter_call_fixup']+4+struct.unpack('<i',u.mem_read(ALLOC+d['getter_call_fixup'],4))[0]
 u.mem_write(target,b'\xc3')
 for page in {BASE+(a&~4095) for a in API}|{BASE+(0x5ca9878&~4095),BASE+(0x5d21720&~4095)}:u.mem_map(page,4096)
 for a in API:u.mem_write(BASE+a,b'\xc3')
 w(u,BASE+0x5ca9878,M+0x8000);w(u,BASE+0x5d21720,CLASS);w(u,CACHE+0x18,GO if cache=='warm' else 0);w(u,ARRAY,CLASS);w(u,ARRAY+0x18,2);w(u,UNIT+0x10,OWNER);w(u,UNIT+0x48,CTRL);w(u,INFO+0xb0,UNIT)
 for i,r in enumerate(NV):u.reg_write(r,0xabc000+i)
 for r,v in zip(ARGS,[CTRL,123,456,789]):u.reg_write(r,v)
 u.mem_write(SP,bytes(range(160)));w(u,SP,M+0x1f000);u.reg_write(UC_X86_REG_RSP,SP);calls=[];barriers=[];row=byindex.get(index)
 def mock(uc,addr,size,_):
  if addr==target:
   assert uc.reg_read(UC_X86_REG_RSP)%16==8
   calls.append(('getter',[uc.reg_read(r) for r in ARGS]));value=getter_model
  elif addr-BASE in API:
   api=addr-BASE
   if api in [0x27dc6f0,0x27e34b0,0x30899a0]:return
   sp=uc.reg_read(UC_X86_REG_RSP);assert sp%16==8;cx,dx,r8,r9=[uc.reg_read(r) for r in ARGS];calls.append(api);value=0
   if api==0x34a4f0:assert cx in [BASE+0x5ca9878,BASE+0x5d21720]
   elif api==0x33090a0:value=0 if cache=='no-singleton' else LOADER
   elif api==0x1a1da40:assert cx==LOADER and row and dx==row['synthetic'];value=0 if cache=='cold' else CACHE
   elif api==0x41ced80:assert (cx,dx,r8)==(1,8,0xc0ffee) and q(uc,sp+0x28)==M+0x1234;uc.mem_write(r9,struct.pack('<H',0xfedc));value=original
   elif api==0x1a1c980:assert row and dx==LOADER and r8==row['synthetic'];w(uc,cx,B);w(uc,cx+8,0x4321);value=cx
   elif api==0x2a0a30:assert cx==CLASS and dx==2;value=ARRAY
   elif api==0x2a1df0:assert cx==ARRAY and dx in [ARRAY+0x20,ARRAY+0x30];barriers.append((dx,r8))
   elif api==0x41cc070:
    assert dx==ARRAY and (q(uc,ARRAY+0x20),q(uc,ARRAY+0x28),q(uc,ARRAY+0x30),q(uc,ARRAY+0x38))==(original,0xfedc,B,0x4321);assert barriers==[(ARRAY+0x20,original),(ARRAY+0x30,B)];w(uc,cx,joined);w(uc,cx+8,0x89ab);value=cx
  else:return
  for r in ARGS+[UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdeadcafe)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
  uc.reg_write(UC_X86_REG_RAX,value)
 u.hook_add(UC_HOOK_CODE,mock);u.calls=calls;return u
count=0
# Exact final field-getter output/ABI, all27 choices and native/costume/invalid fallbacks.
for row in rows+[dict(guest_roster_id=0,source_model=6925989070529186645),dict(guest_roster_id=5,source_model=2983273590568902321),dict(guest_roster_id=-1,source_model=2606800282379437444),dict(guest_roster_id=-1,source_model=0)]:
 idx=row['guest_roster_id'];u=make(8,getter_model=row['source_model']);beforeargs=[u.reg_read(r) for r in ARGS];nv={r:u.reg_read(r) for r in NV};u.emu_start(ALLOC+0x7800,M+0x1f000,count=1000);assert u.reg_read(UC_X86_REG_RAX)==row['source_model'] and ri(u,STATE+4)==(idx if idx in byindex else 0xffffffff);assert u.calls[0]==('getter',beforeargs) and all(u.reg_read(r)==v for r,v in nv.items());count+=1
for row in rows:
 idx=row['guest_roster_id'];donor=row['donor_character'];models=[struct.unpack_from('<q',bytes.fromhex(d['data']),row['row_offset']-0x10000+0x18)[0],row['donor_model']]
 # Frozen descriptor remains stable even if the free-roam selection changes later.
 u=make(idx);frozen(u,idx,UNIT);wi(u,STATE+4,0xffffffff);u.emu_start(ALLOC+0xd400,M+0x1f000,count=200);assert u.reg_read(UC_X86_REG_RAX)==ALLOC+row['row_offset'] and u.reg_read(UC_X86_REG_RDX)==UNIT;count+=1
 for cache in ['warm','cold','invalid-go','no-singleton']:
  for slot,char,receiver,proxy,poly,owner in [(0,donor,CTRL,0,0,OWNER),(5,donor,CTRL,0,0,OWNER),(6,donor,CTRL,0,0,OWNER),(0,1 if donor!=1 else 0,CTRL,0,0,OWNER),(0,donor,0,0,0,OWNER),(0,donor,CTRL,1,0,OWNER),(0,donor,CTRL,0,1,OWNER),(0,donor,CTRL,0,0,OWNER+8)]:
   u=make(idx,cache);frozen(u,idx);wi(u,UNIT+0xbc,slot);wi(u,UNIT+0xe0,char);wi(u,UNIT+0x260,poly);w(u,UNIT+0x258,proxy);w(u,UNIT+0x10,owner);u.reg_write(UC_X86_REG_RDI,UNIT);u.reg_write(UC_X86_REG_RCX,receiver);u.reg_write(UC_X86_REG_RDX,row['donor_model']);snapshot=bytes(u.mem_read(UNIT,0x1000));nv={r:u.reg_read(r) for r in NV};stack=bytes(u.mem_read(SP,160));u.mem_protect(UNIT,0x1000,UC_PROT_READ);u.emu_start(ALLOC+0x7000,BASE+0x27dc6f0,count=1000)
   eligible=cache=='warm' and 0<=slot<=5 and char==donor and receiver==CTRL and not proxy and not poly and owner==OWNER
   assert u.reg_read(UC_X86_REG_RDX)==(row['synthetic'] if eligible else row['donor_model']) and q(u,STATE+0x18)==(UNIT if eligible else 0);assert bytes(u.mem_read(UNIT,0x1000))==snapshot and bytes(u.mem_read(SP,160))==stack and all(u.reg_read(r)==v for r,v in nv.items());count+=1
 # All nine owned donor outfits remain eligible without altering equipment/identity.
 row_at=row['row_offset']-0x10000;relative=struct.unpack_from('<i',bytes.fromhex(d['data']),row_at+0x3c)[0]
 for costume in struct.unpack_from('<9q',bytes.fromhex(d['data']),row_at+relative):
  u=make(idx);frozen(u,idx);wi(u,UNIT+0xe0,donor);u.reg_write(UC_X86_REG_RDI,UNIT);u.reg_write(UC_X86_REG_RDX,costume);u.emu_start(ALLOC+0x7000,BASE+0x27dc6f0,count=1000);assert u.reg_read(UC_X86_REG_RDX)==row['synthetic'];count+=1
 for key,expect in [(row['synthetic'],row['donor_model']),(row['donor_model'],row['donor_model']),(1234,1234)]:
  u=make(idx);frozen(u,idx,UNIT);u.reg_write(UC_X86_REG_RDX,key);stack=bytes(u.mem_read(SP,160));u.emu_start(ALLOC+0x7400,BASE+0x27e34b0,count=1000);assert u.reg_read(UC_X86_REG_RDX)==expect and bytes(u.mem_read(SP,160))==stack;count+=1
 # Every private normal map, unmatched IDs, wrong actor and untouched generic-load stack arguments.
 for original,private in row['normal_maps']+[(1234,1234)]:
  for actor in [0,UNIT,UNIT+8]:
   u=make(idx);frozen(u,idx,actor);wi(u,UNIT+0xe0,donor);u.reg_write(UC_X86_REG_RDI,INFO);u.reg_write(UC_X86_REG_RDX,original);stack=bytes(u.mem_read(SP,160));nv={r:u.reg_read(r) for r in NV};u.emu_start(ALLOC+0x7500,BASE+0x30899a0,count=1000);assert [u.reg_read(r) for r in [UC_X86_REG_RCX,UC_X86_REG_R8,UC_X86_REG_R9]]==[CTRL,456,789];assert u.reg_read(UC_X86_REG_RDX)==(private if actor in [0,UNIT] else original) and bytes(u.mem_read(SP,160))==stack and all(u.reg_read(r)==v for r,v in nv.items());count+=1
 # Early preload has no bound actor yet, so all owner/donor/hostility/proxy guards are required.
 for original,private in row['normal_maps']:
  for slot,char,owner,proxy,poly in [(6,donor,OWNER,0,0),(0,1,OWNER,0,0),(0,donor,OWNER+8,0,0),(0,donor,OWNER,1,0),(0,donor,OWNER,0,1)]:
   u=make(idx);frozen(u,idx,0);wi(u,UNIT+0xbc,slot);wi(u,UNIT+0xe0,char);w(u,UNIT+0x10,owner);w(u,UNIT+0x258,proxy);wi(u,UNIT+0x260,poly);u.reg_write(UC_X86_REG_RDI,INFO);u.reg_write(UC_X86_REG_RDX,original);u.emu_start(ALLOC+0x7500,BASE+0x30899a0,count=1000);assert u.reg_read(UC_X86_REG_RDX)==original;count+=1
 for cache,original,joined in itertools.product(['warm','cold','invalid-go','no-singleton'],[A,0],[JOIN,0]):
  u=make(idx,cache,original=original,joined=joined);u.reg_write(UC_X86_REG_R15,SM);u.reg_write(UC_X86_REG_RCX,1);u.reg_write(UC_X86_REG_RDX,8);u.reg_write(UC_X86_REG_R8,0xc0ffee);u.reg_write(UC_X86_REG_R9,TOKEN);w(u,SP+0x28,M+0x1234);u.mem_write(TOKEN-4,b'\xa5'*12);nv={r:u.reg_read(r) for r in NV};u.emu_start(ALLOC+0x8000,M+0x1f000,count=2000);cold=cache in ['cold','invalid-go'];assert u.reg_read(UC_X86_REG_RAX)==(joined if cold else original);assert struct.unpack('<H',u.mem_read(TOKEN,2))[0]==(0x89ab if cold else 0xfedc);assert ri(u,STATE+8)==idx and q(u,STATE+0x10)==OWNER and q(u,STATE+0x18)==0;assert u.mem_read(TOKEN-4,4)==b'\xa5'*4 and u.mem_read(TOKEN+2,6)==b'\xa5'*6 and all(u.reg_read(r)==v for r,v in nv.items());count+=1
 # Whole original Clear instruction replay and state invalidation before native disposal.
 for target in [OWNER,OWNER+8]:
  u=make(idx);frozen(u,idx,UNIT);u.reg_write(UC_X86_REG_RCX,target);u.emu_start(ALLOC+0x7d00,BASE+0x1b56455,count=1000);assert q(u,SP+8)==target and u.reg_read(UC_X86_REG_RSP)==SP and u.reg_read(UC_X86_REG_RCX)==target
  if target==OWNER:
   assert ri(u,STATE+8)==0xffffffff and q(u,STATE+0x10)==q(u,STATE+0x18)==0 and ri(u,STATE+4)==idx;u.reg_write(UC_X86_REG_RSP,SP);u.emu_start(ALLOC+0xd400,M+0x1f000,count=1000);assert u.reg_read(UC_X86_REG_RAX)==u.reg_read(UC_X86_REG_RDX)==0
  else:assert ri(u,STATE+8)==idx and q(u,STATE+0x18)==UNIT
  count+=1
# Same-owner waves retain the frozen choice/actor; new owners and Clear recapture LastIndex.
for row in rows:
 idx=row['guest_roster_id'];other=rows[(rows.index(row)+1)%len(rows)]['guest_roster_id']
 for mode in ['same','new','cleared']:
  u=make(idx if mode=='same' else other);frozen(u,idx,UNIT);wi(u,STATE+4,other)
  if mode=='new':w(u,SM+0x18,OWNER+0x100)
  if mode=='cleared':u.reg_write(UC_X86_REG_RCX,OWNER);u.emu_start(ALLOC+0x7d00,BASE+0x1b56455,count=1000)
  u.reg_write(UC_X86_REG_RSP,SP);u.reg_write(UC_X86_REG_R15,SM);u.reg_write(UC_X86_REG_RCX,1);u.reg_write(UC_X86_REG_RDX,8);u.reg_write(UC_X86_REG_R8,0xc0ffee);u.reg_write(UC_X86_REG_R9,TOKEN);w(u,SP+0x28,M+0x1234);u.emu_start(ALLOC+0x8000,M+0x1f000,count=1000)
  assert ri(u,STATE+8)==(idx if mode=='same' else other) and q(u,STATE+0x18)==(UNIT if mode=='same' else 0)
  assert q(u,STATE+0x10)==(OWNER+0x100 if mode=='new' else OWNER) and ri(u,STATE+4)==other;count+=1
# Native0/5 passthrough must not enqueue guest load; invalid frozen rows must not expose an actor.
for idx in [0,5,0xffffffff,29,500]:
 u=make(idx);u.reg_write(UC_X86_REG_R15,SM);u.reg_write(UC_X86_REG_RCX,1);u.reg_write(UC_X86_REG_RDX,8);u.reg_write(UC_X86_REG_R8,0xc0ffee);u.reg_write(UC_X86_REG_R9,TOKEN);w(u,SP+0x28,M+0x1234);u.emu_start(ALLOC+0x8000,M+0x1f000,count=1000);assert u.calls==[0x41ced80] and u.reg_read(UC_X86_REG_RAX)==A;count+=1
print('PASS',count,'Auto core capture/freeze,27choices,donor scope/cache fallback,private timeline address only,await composition,Clear lifetime+wholeprologue ABI; base',hex(BASE),'delta',hex(DELTA),'actualexports',p.is_dir())
