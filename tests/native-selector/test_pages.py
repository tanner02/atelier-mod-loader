import pathlib,sys,json,struct
from unicorn import *
from unicorn.x86_const import *
ROOT=pathlib.Path(__file__).resolve().parents[2]
x=json.loads((ROOT/'src/AtelierModLoader/support/runtime/layout.json').read_text());ex=json.loads((pathlib.Path(__file__).parent/'symbols.json').read_text());roster=json.loads((pathlib.Path(__file__).parent/'roster.json').read_text());BASE=int(sys.argv[1],0) if len(sys.argv)>1 else 0
u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(BASE,0x6800000);u.mem_map(0x10000000,0x500000);u.mem_write(BASE+x['new_rva'],(ROOT/'src/AtelierModLoader/support/runtime/selector.bin').read_bytes())
for p in x['patches']:u.mem_write(BASE+p['rva'],bytes.fromhex(p['after']))
cls,ctxcls,arrcls,statics,mgr,user,player,field,flags,quest,out,stop=range(0x10001000,0x1000d000,0x1000);stack=0x104f0008
refs=dict(zip(x['metadata'],[cls,ctxcls,arrcls,0x5550,0x5558,0x6660,0x7770,0x8880,0x9990]));s={}
def wq(a,v):u.mem_write(a,struct.pack('<Q',v))
def rq(a):return struct.unpack('<Q',u.mem_read(a,8))[0]
def ri(a):return struct.unpack('<I',u.mem_read(a,4))[0]
for a,v in refs.items():wq(BASE+a,v)
scene=0x1000d000
wq(cls+0xb8,statics);wq(mgr+0x40,user);wq(field+0x38,flags);wq(flags+0x18,51)
def alloc(n):a=s['heap'];s['heap']=(a+n+15)&~15;u.mem_write(a,b'\0'*n);return a
volatile=[UC_X86_REG_RAX,UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9,UC_X86_REG_R10,UC_X86_REG_R11]
def ret(v=0):
 sp=u.reg_read(UC_X86_REG_RSP);dest=rq(sp)
 for r in volatile:u.reg_write(r,0xcacacaca)
 u.reg_write(UC_X86_REG_RAX,v);u.reg_write(UC_X86_REG_RSP,sp+8);u.reg_write(UC_X86_REG_RIP,dest)
def readstr(p):return bytes(u.mem_read(p+0x14,ri(p+0x10)*2)).decode('utf-16le')
mock=[0x33087f0,0x1600110,0x34a4f0,0x2ef340,0x33090a0,ex['il2cpp_object_new'],ex['il2cpp_array_new_specific'],ex['il2cpp_string_new'],ex['il2cpp_gc_wbarrier_set_field'],0x12e5770,0x1ba4850,0x1ba50d0,0x11b0f80,0x6a70,0x41e810,0x1253330,0x41d9ca0,x['new_rva']+0xd00]
def hook(uc,a,size,data):
 a-=BASE
 if a not in mock:return
 sp=u.reg_read(UC_X86_REG_RSP);assert sp%16==8,('alignment',hex(a),hex(sp));cx,dx,r8,r9=[u.reg_read(r) for r in [UC_X86_REG_RCX,UC_X86_REG_RDX,UC_X86_REG_R8,UC_X86_REG_R9]]
 if a==0x34a4f0:assert cx-BASE in refs;ret()
 elif a==0x2ef340:assert cx==cls;ret(cls)
 elif a==0x33090a0:assert cx in (0x6660,0x7770,0x8880);ret({0x6660:mgr,0x7770:field,0x8880:quest}[cx])
 elif a==0x33087f0:assert cx==0x9990;ret(scene)
 elif a==0x1600110:assert cx==scene and dx in (0,1) and r8==0;u.mem_write(scene+0x4c,bytes([dx]));s['camera_calls'].append(dx);ret()
 elif a==ex['il2cpp_object_new']:p=alloc(0x50);wq(p,cx);ret(p)
 elif a==ex['il2cpp_array_new_specific']:p=alloc(0x20+dx*8);wq(p,cx);wq(p+0x18,dx);ret(p)
 elif a==ex['il2cpp_string_new']:
  chars=[]
  while u.mem_read(cx+len(chars),1)[0]:chars.append(u.mem_read(cx+len(chars),1)[0])
  text=bytes(chars).decode();p=alloc(0x16+2*len(text));u.mem_write(p+0x10,struct.pack('<I',len(text)));u.mem_write(p+0x14,text.encode('utf-16le'));ret(p)
 elif a==ex['il2cpp_gc_wbarrier_set_field']:wq(dx,r8);ret()
 elif a==0x12e5770:assert cx==field and dx==14 and r8 in (0,1) and r9==1 and rq(sp+0x28)==0;u.mem_write(flags+0x2e,bytes([r8]));s['guards'].append(r8);ret()
 elif a==0x1ba4850:assert cx==quest and not u.mem_read(quest+0x40,1)[0];s['goal_visible']=False;s['goals'].append('close');ret()
 elif a==0x1ba50d0:assert cx==quest and u.mem_read(quest+0x40,1)[0];s['goal_visible']=True;s['goals'].append('open');ret()
 elif a==0x11b0f80:
  assert not u.mem_read(scene+0x4c,1)[0], 'Camera input must be disabled before menu display'
  ar=rq(sp+0x30);names=[readstr(rq(ar+0x20+i*8)) for i in range(ri(ar+0x18))];assert rq(sp+0x28)==0 and rq(sp+0x38)==1 and rq(sp+0x40)==0 and dx==0x12345678;assert u.mem_read(flags+0x2e,1)[0] and not u.mem_read(quest+0x40,1)[0] and not s['goal_visible'];assert u.mem_read(player+0x290,1)[0]==0, 'Menu must permit the normal idle transition';s['menus'].append({'names':names,'default':r8,'title':readstr(r9)});assert 0<=r8<len(names);p=alloc(0x20);u.mem_write(cx,struct.pack('<QQQ',p,0,0xfefefefefefe4567));s['status']=0;ret(cx)
 elif a==0x6a70:assert dx==0x5558 and struct.unpack('<H',u.mem_read(cx+16,2))[0]==0x4567;ret(s['status'])
 elif a==0x41e810:assert r8==0x5550 and s['status']==1;u.mem_write(dx,struct.pack('<II',s['result'] is not None,s['result'] or 0));ret()
 elif a==0x1253330:
  assert dx==player and r8==0x12345678 and r9==0 and not u.mem_read(player+0x290,1)[0]
  hero,idx,marker=u.mem_read(user+0x88,3);assert marker==0xa7;u.mem_write(user+0x88,bytes([hero^1]));u.mem_write(player+0x290,b'\1');s['switches'].append(idx);u.mem_write(cx,struct.pack('<QQ',0x123456,0x3456));ret(cx)
 elif a==0x41d9ca0:assert rq(cx)==0x123456 and dx==0;s['forget']+=1;ret()
 else:s['fallback']=True;ret(roster[u.mem_read(user+0x88,1)[0]*5]['id'])
u.hook_add(UC_HOOK_CODE,hook)
nonvol=[UC_X86_REG_RBP,UC_X86_REG_RBX,UC_X86_REG_RDI,UC_X86_REG_RSI,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15]
func={r['name']:r['rva'] for r in x['functions']}
def run(name):
 for i,r in enumerate(nonvol):u.reg_write(r,0xabb000+i)
 u.reg_write(UC_X86_REG_RSP,stack);wq(stack,stop);u.reg_write(UC_X86_REG_RCX,out if name=='open' else player);u.reg_write(UC_X86_REG_RDX,player);u.reg_write(UC_X86_REG_R8,0x12345678);u.emu_start(BASE+func[name],stop,count=20000)
 assert u.reg_read(UC_X86_REG_RSP)==stack+8
 for i,r in enumerate(nonvol):assert u.reg_read(r)==0xabb000+i,(name,r)
 return u.reg_read(UC_X86_REG_RAX)
def reset(hero,idx,marker=0xa7,guard=0,goal=1,camera=1):
 s.update(heap=0x10010000,menus=[],status=0,result=None,switches=[],forget=0,guards=[],goals=[],goal_visible=bool(goal),fallback=False,camera_calls=[]);u.mem_write(scene+0x4c,bytes([camera]));wq(statics,0);u.mem_write(user+0x88,bytes([hero,idx,marker]));u.mem_write(player+0x290,b'\0');u.mem_write(flags+0x20,b'\0'*51);u.mem_write(flags+0x2e,bytes([guard]));u.mem_write(quest+0x40,bytes([goal]))
def poll(result=None,status=1):s['status']=status;s['result']=result;run('poll')
def pagecheck():
 pg=ri(rq(statics)+0x38);expected=[r['label'] for r in roster[pg*6:pg*6+6]]+(['Previous page'] if pg else [])+(['Next page'] if pg<4 else ['First Page']);assert s['menus'][-1]['names']==expected
cases=0
for hero in (0,1):
 for idx in range(29):
  for target in range(29):
   reset(hero,idx);assert run('getter')==roster[idx]['id'];run('open');pagecheck();assert s['menus'][-1]['default']==idx%6 and rq(out)==0 and rq(out+8)==0
   n=len(s['menus']);run('open');assert len(s['menus'])==n;poll(status=0);assert rq(statics)
   while ri(rq(statics)+0x38)!=target//6:
    pg=ri(rq(statics)+0x38);poll(s['menus'][-1]['names'].index('Next page' if pg<target//6 else 'Previous page'));pagecheck()
   poll(target%6);assert not rq(statics);assert s['camera_calls']==[0,1] and u.mem_read(scene+0x4c,1)[0]==1;assert s['switches']==([] if target==idx else [target]);assert s['guards']==[1,0] and s['goals']==['close','open'];assert run('getter')==roster[target]['id'];cases+=1
for hero in (0,1):
 for idx in range(29):
  reset(hero,idx);run('open')
  while ri(rq(statics)+0x38)<4:poll(s['menus'][-1]['names'].index('Next page'))
  poll(s['menus'][-1]['names'].index('First Page'));pagecheck();assert ri(rq(statics)+0x38)==0 and s['guards']==[1] and s['goals']==['close'];assert s['camera_calls']==[0] and u.mem_read(scene+0x4c,1)[0]==0;poll(None);assert s['camera_calls']==[0,1];cases+=1
for guard in (0,1):
 for goal in (0,1):
  for status in (1,2,3):
   reset(0,12,guard=guard,goal=goal);run('open');poll(None,status);assert not rq(statics) and not s['switches'];assert u.mem_read(flags+0x2e,1)[0]==guard and u.mem_read(quest+0x40,1)[0]==goal and s['goal_visible']==bool(goal);cases+=1
for hero in (0,1):
 for idx in range(29):
  reset(hero,idx,marker=0);assert run('getter')==roster[hero*5]['id'] and s['fallback'];run('open');assert ri(rq(statics)+0x38)==(hero*5)//6 and s['menus'][-1]['default']==(hero*5)%6;poll(None);cases+=1
for idx in range(29,256):
 reset(0,idx);assert run('getter')==roster[0]['id'] and s['fallback'];cases+=1
# Stale player cleanup and initial tagged metadata.
reset(0,0);run('open');ctx=rq(statics);wq(ctx+0x40,player+0x100);u.mem_write(player+0x390,b'\1');poll(status=0);assert not rq(statics) and not u.mem_read(player+0x390,1)[0] and s['guards']==[1,0];cases+=1
reset(0,0);wq(BASE+META if False else BASE+x['metadata'][0],1);run('poll');wq(BASE+x['metadata'][0],cls);cases+=1
# Preserve a pre-existing camera lock and restore across all final exits.
for camera in (0,1):
 for status in (1,2,3):
  for guard in (0,1):
   for goal in (0,1):
    reset(0,12,guard=guard,goal=goal,camera=camera);run('open');pagecheck()
    assert u.mem_read(scene+0x4c,1)[0]==0 and s['camera_calls']==[0]
    poll(None,status);assert not rq(statics) and s['camera_calls']==[0,camera] and u.mem_read(scene+0x4c,1)[0]==camera
    assert u.mem_read(flags+0x2e,1)[0]==guard and u.mem_read(quest+0x40,1)[0]==goal;cases+=1
# Idle updates and unrelated/foreign roots do not touch the camera.
reset(0,0);run('poll');assert not s['camera_calls'];cases+=1
reset(0,0);wq(statics,player);run('poll');assert not s['camera_calls'];cases+=1
# Ownership cleanup restores the prior disabled state too.
reset(0,0,camera=0);run('open');ctx=rq(statics);wq(ctx+0x40,player+0x100);poll(status=0);assert not rq(statics) and s['camera_calls']==[0,0];cases+=1
(pathlib.Path(__file__).parent/('validation'+('-aslr' if BASE else '')+'.json')).write_text(json.dumps({'cases_passed':cases,'module_base':hex(BASE),'selections':1682,'first_page':58,'default_protagonist_cases':58,'corrupt_indices_guarded':227,'prior_guard_quest_states':12,'windows_abi_stack_alignment_and_nonvolatile_registers':True,'volatile_registers_clobbered_by_mocks':True,'camera_previous_states_cancel_error_and_ownership_cleanup_verified':True,'camera_remains_disabled_between_pages':True,'console_or_pc_game_runtime_tested':False},indent=2));print('PASS Windows selector',cases)

