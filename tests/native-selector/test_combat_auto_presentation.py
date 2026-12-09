"""Dynamic presentation contract tests: generated code or actual C# auto payload, no live target."""
import json,pathlib,struct,sys
sys.path.insert(0,r'C:/Users/Tanner/Documents/Codex/2026-10-22/i-x20/work/pylibs')
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE,UC_PROT_READ,UC_PROT_EXEC
from unicorn.x86_const import *
p=pathlib.Path(__file__).parent;spec=json.loads((p/'combat-auto-spec.json').read_text());data=json.loads((p/'combat-auto-presentation.json').read_text());BASE=int(sys.argv[2],0) if len(sys.argv)>2 else 0;DELTA=int(sys.argv[3],0) if len(sys.argv)>3 else 0;RO=None
if len(sys.argv)>1 and pathlib.Path(sys.argv[1]).is_dir():
 q=pathlib.Path(sys.argv[1]);name=sys.argv[4] if len(sys.argv)>4 else 'auto';blob=(q/(name+'.bin')).read_bytes();layout=json.loads((q/(name+'.json')).read_text());data={'new_rva':layout['new_rva'],'blocks':[{'offset':r[0],'hex':blob[r[0]:r[1]].hex()} for r in layout['runtime_functions_relative'] if 0x9000<=r[0]<0xbe00],'fixups':[x for x in layout['external_rel32_fixups'] if 0x9000<=x<0xbe00]};RO=blob[0x10000:0x14000]
NEW=BASE+data['new_rva']+DELTA;M=0x10000000;UNIT=M+0x1000;CTRL=M+0x2000;OBJ=M+0x3000;NAME=M+0x4000;VIEW=M+0x5000;OWNER=M+0x6000;KEY=M+0x7000;CLOSURE=M+0x7800;SP=M+0xc000;STOP=M+0xf000
NV=[UC_X86_REG_RBX,UC_X86_REG_RBP,UC_X86_REG_RSI,UC_X86_REG_RDI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15];ARGS=[UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9]
DONORKEYS={0:[2037890332964171439,8127925893649622812,3349376878508150149,5676678550637621922],5:[2917781439605833351,210957418649255509,3823850989541282628,5445664563463950868]}
def w(u,p,v):u.mem_write(p,struct.pack('<Q',v))
def i32(u,p,v):u.mem_write(p,struct.pack('<i',v))
def run(c,kind='find',off=None,key=None,group=None,active=True,actor=True,foreign=False,slot=0,char=None,proxy=0,poly=0,control=True,loaded=True,obj=True,native=True,owner=True,name='auto',missing=False,last_roam=0):
 donor=c['donor_character'];roster=c['guest_roster_id'];root=c['root_name'];char=donor if char is None else char;name=root+'(Clone)' if name=='auto' else name;groups=c['combat_voice_groups'];group=(groups[0] if groups else 2116863512) if group is None else group
 if off is None:off={'find':0xb000,'still':0x9000,'voice':0xa020}[kind]
 key=(donor if kind=='find' else DONORKEYS[donor][0]) if key is None else key
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(M,0x10000);u.mem_map(NEW+0x9000,0xd000)
 for rva in [0x49ab550,0x1cd5350,0x364be80,0x980000]:u.mem_map(BASE+(rva&~4095),4096);u.mem_write(BASE+rva,b'\xc3')
 for b in data['blocks']:
  code=bytearray.fromhex(b['hex'])
  for f in data['fixups']:
   at=f-b['offset']
   if 0<=at<=len(code)-4:struct.pack_into('<i',code,at,struct.unpack_from('<i',code,at)[0]-DELTA)
  u.mem_write(NEW+b['offset'],bytes(code))
 if RO is None:
  row=NEW+0x10000;portrait=1000000+roster;i32(u,row,roster);i32(u,row+4,donor);w(u,row+0x20,portrait);i32(u,row+0x28,0x1000);i32(u,row+0x2c,len(root));u.mem_write(row+0x1000,root.encode('utf-16le'));i32(u,row+0x30,c['voice_chara_id']);i32(u,row+0x34,len(groups));i32(u,row+0x38,0x2000)
  if groups:u.mem_write(row+0x2000,struct.pack('<'+'i'*len(groups),*groups))
  i32(u,row+0x40,0x3000);u.mem_write(row+0x3000,struct.pack('<4q',*DONORKEYS[donor]))
 else:
  u.mem_write(NEW+0x10000,RO);count=struct.unpack_from('<I',RO,0x3fe0)[0];row=next(NEW+0x10000+n*0x50 for n in range(count) if struct.unpack_from('<i',RO,n*0x50)[0]==roster);portrait=struct.unpack('<Q',u.mem_read(row+0x20,8))[0]
 i32(u,NEW+0x15004,last_roam);i32(u,NEW+0x15008,roster if active else -1);w(u,NEW+0x15010,OWNER if active else 0);w(u,NEW+0x15018,UNIT if actor else 0)
 for n,r in enumerate(NV):u.reg_write(r,0xabc000+n)
 actualactor=UNIT+0x100 if foreign else UNIT
 if kind=='voice':u.reg_write(UC_X86_REG_RBX,CLOSURE)
 if off==0xb020:u.reg_write(UC_X86_REG_RDI,VIEW);w(u,VIEW+0x60,actualactor)
 if off in [0xb040,0x9040]:u.reg_write(UC_X86_REG_RBP,actualactor)
 if off==0x9000:u.reg_write(UC_X86_REG_RSI,actualactor)
 if off==0x9020:u.reg_write(UC_X86_REG_R15,actualactor)
 nv={r:u.reg_read(r) for r in NV};i32(u,KEY,key if kind=='find' else 0);i32(u,CLOSURE+0x14,group)
 args=[M+0x8000,UNIT if kind=='voice' else KEY if kind=='find' else key,0 if kind=='find' else M+0x8100,0xdeadbeef]
 for r,v in zip(ARGS,args):u.reg_write(r,v)
 u.mem_write(SP,bytes(range(160)));w(u,SP-8,STOP);u.reg_write(UC_X86_REG_RSP,SP-8);w(u,UNIT+0x10,OWNER if owner else OWNER+8);w(u,UNIT+0x48,CTRL if control else 0);i32(u,UNIT+0xbc,slot);i32(u,UNIT+0xe0,char);w(u,UNIT+0x258,proxy);i32(u,UNIT+0x260,poly);u.mem_write(CTRL+0x91,bytes([int(loaded)]));w(u,CTRL+0x28,OBJ if obj else 0);w(u,OBJ+0x10,M+0x9000 if native else 0)
 if name is not None:i32(u,NAME+0x10,len(name));u.mem_write(NAME+0x14,name.encode('utf-16le'))
 calls=[];donorvoice=955696985 if donor==0 else 2146417845
 def clobber(uc):
  for r in ARGS+[UC_X86_REG_R10,UC_X86_REG_R11]:uc.reg_write(r,0xdeadcafe)
  for r in [UC_X86_REG_XMM0,UC_X86_REG_XMM1,UC_X86_REG_XMM2,UC_X86_REG_XMM3,UC_X86_REG_XMM4,UC_X86_REG_XMM5]:uc.reg_write(r,0xdead)
 def hook(uc,addr,size,_):
  if addr==NEW+0xd400:
   clobber(uc);uc.reg_write(UC_X86_REG_RAX,row if active else 0);uc.reg_write(UC_X86_REG_RDX,UNIT if active and actor else 0);uc.reg_write(UC_X86_REG_RIP,struct.unpack('<Q',uc.mem_read(uc.reg_read(UC_X86_REG_RSP),8))[0]);uc.reg_write(UC_X86_REG_RSP,uc.reg_read(UC_X86_REG_RSP)+8);return
  if addr not in [BASE+v for v in [0x49ab550,0x1cd5350,0x364be80,0x980000]]:return
  assert uc.reg_read(UC_X86_REG_RSP)%16==8
  if addr==BASE+0x49ab550:assert uc.reg_read(UC_X86_REG_RCX)==OBJ;value=NAME if name is not None else 0;calls.append(('name',0))
  elif addr==BASE+0x1cd5350:assert [uc.reg_read(r) for r in ARGS[:3]]==args[:3];value=donorvoice;calls.append(('voice',donorvoice))
  elif addr==BASE+0x364be80:
   assert [uc.reg_read(r) for r in [UC_X86_REG_RCX,UC_X86_REG_R8,UC_X86_REG_R9]]==[args[0],args[2],args[3]];k=struct.unpack('<i',uc.mem_read(uc.reg_read(UC_X86_REG_RDX),4))[0];calls.append(('find',k));value=0 if missing and k==100+roster else 0xface0000+k
  else:
   assert [uc.reg_read(r) for r in [UC_X86_REG_RCX,UC_X86_REG_R8,UC_X86_REG_R9]]==[args[0],args[2],args[3]];calls.append(('still',uc.reg_read(UC_X86_REG_RDX)));value=0xabc
  clobber(uc);uc.reg_write(UC_X86_REG_RAX,value)
 u.hook_add(UC_HOOK_CODE,hook);before=[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]];caller=bytes(u.mem_read(SP-8,168))
 for x in [UNIT,CTRL,OBJ]:u.mem_protect(x,0x1000,UC_PROT_READ)
 u.mem_protect(NEW+0x10000,0x4000,UC_PROT_READ)
 u.emu_start(NEW+off,STOP,count=10000)
 provenance=active and actor and (not foreign or kind=='voice' or off==0xb000) and owner and 0<=slot<=5 and char==donor and not proxy and not poly and control and loaded and obj and native and name in [root,root+'(Clone)']
 if kind=='find':
  eligible=provenance and key==donor;expected=[100+roster,key] if eligible and missing else [100+roster] if eligible else [key];assert [v for k,v in calls if k=='find']==expected,(c['key'],off,calls,expected)
  assert struct.unpack('<i',u.mem_read(KEY,4))[0]==key
 elif kind=='still':assert [v for k,v in calls if k=='still']==[portrait if provenance and key in DONORKEYS[donor] else key],(c['key'],calls)
 else:
  effective=0x3e41e20c if off==0xa000 else group;eligible=provenance and c['voice_chara_id']!=0 and effective in groups;assert u.reg_read(UC_X86_REG_RAX)==(c['voice_chara_id'] if eligible else donorvoice),(c['key'],calls,effective)
 assert all(u.reg_read(r)==v for r,v in nv.items());assert u.reg_read(UC_X86_REG_RSP)==SP and bytes(u.mem_read(SP-8,168))==caller;assert before==[bytes(u.mem_read(x,0x1000)) for x in [UNIT,CTRL,OBJ]]
count=0
for c in spec['choices']:
 for kind,offsets in [('find',[0xb000,0xb020,0xb040]),('still',[0x9000,0x9020,0x9040]),('voice',[0xa000,0xa020])]:
  for off in offsets:
   for kw in [{},{'active':False},{'actor':False},{'owner':False},{'slot':-1},{'slot':6},{'char':7},{'proxy':1},{'poly':1},{'control':False},{'loaded':False},{'obj':False},{'native':False},{'name':None},{'name':c['root_name'].lower()},{'name':c['root_name']},{'last_roam':28},{'foreign':True}]:run(c,kind,off,**kw);count+=1
 for off in [0xb000,0xb020,0xb040]:
  for key in range(8):run(c,'find',off,key=key,missing=True);count+=1
 for group in c['combat_voice_groups']+[0,123,1044505100]:run(c,'voice',group=group);count+=1
 for key in DONORKEYS[c['donor_character']]+[0,123]:run(c,'still',key=key);count+=1
print('PASS',count,'dynamic presentation cases27rows:7Find/5Still/2voice,missingportrait retry, cue fallback, frozen-roam, owner/provenance, clobbers/stack/nonvolatile/readonly actor+table; base',hex(BASE),'delta',hex(DELTA))

