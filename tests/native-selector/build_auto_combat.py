"""Generate follow-R3 combat helpers and immutable descriptors. No process access."""
import pathlib,json,struct,hashlib,sys
from capstone import Cs,CS_ARCH_X86,CS_MODE_64,CS_OP_IMM,CS_OP_MEM
from keystone import Ks,KS_ARCH_X86,KS_MODE_64
from combat_variants import ROOT,sources
ks=Ks(KS_ARCH_X86,KS_MODE_64);md=Cs(CS_ARCH_X86,CS_MODE_64);md.detail=True
NEW=0x6710000;STATE=NEW+0x15000;TABLE=NEW+0x10000;COUNT=NEW+0x13fe0;GET=NEW+0xd400;MAGIC=0x31545541
class A:
 def __init__(self,off):self.base=NEW+off;self.b=bytearray();self.labels={};self.fix=[]
 @property
 def pc(self):return self.base+len(self.b)
 def ins(self,s):self.b.extend(ks.asm(s,self.pc)[0])
 def many(self,s):
  for l in s.split(';'):
   if l.strip():self.ins(l.strip())
 def rip(self,s,t):
  n=len(ks.asm(s.replace('REL','0'),self.pc)[0]);self.ins(s.replace('REL',str(t-self.pc-n)))
 def label(self,s):self.labels[s]=self.pc
 def j(self,op,s):
  self.b.extend({'jmp':b'\xe9','je':b'\x0f\x84','jne':b'\x0f\x85','ja':b'\x0f\x87','jae':b'\x0f\x83','jb':b'\x0f\x82'}[op]);self.fix.append((len(self.b),s));self.b.extend(b'\0'*4)
 def done(self):
  for p,s in self.fix:self.b[p:p+4]=struct.pack('<i',self.labels[s]-(self.base+p+4))
  return bytes(self.b)
def begin(a,frame=0x88):a.many(f'push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,{frame}')
def restore(a,frame=0x88):a.many(f'add rsp,{frame};pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp')
def saveargs(a):a.many('mov r12,rcx;mov r13,rdx;mov r14,r8;mov r15,r9')
def argsback(a):a.many('mov rcx,r12;mov rdx,r13;mov r8,r14;mov r9,r15')
def singleton(a):
 a.rip('lea rcx,[rip+REL]',0x5ca9878);a.ins('call 0x34a4f0');a.rip('mov rcx,qword ptr [rip+REL]',0x5ca9878);a.ins('call 0x33090a0')
def model_scope(a,unit,desc,fail):
 a.many(f'test {unit},{unit}');a.j('je',fail)
 a.rip('mov r10,qword ptr [rip+REL]',STATE+0x10);a.many(f'cmp [{unit}+0x10],r10');a.j('jne',fail)
 a.many(f'cmp dword ptr [{unit}+0xbc],5');a.j('ja',fail)
 a.many(f'mov eax,[{desc}+4];cmp [{unit}+0xe0],eax');a.j('jne',fail)
 a.many(f'cmp qword ptr [{unit}+0x258],0');a.j('jne',fail)
 a.many(f'cmp dword ptr [{unit}+0x260],0');a.j('jne',fail)
spec=json.loads((pathlib.Path(__file__).parent/'combat-auto-spec.json').read_text());rows=spec['choices'];assert len(rows)==27 and {r['guest_roster_id'] for r in rows}==set(range(29))-{0,5}
values,roster,costumes=sources();assets=json.loads((ROOT.parents[1]/'work/combat-roster/auto/auto-asset-descriptor.json').read_text());data=bytearray(0x4000);cursor=27*0x50;dedup={};resolved=[]
def enum(t,n):return values[t,n]
def alloc(raw,align=4):
 global cursor
 if raw in dedup:return dedup[raw]
 cursor=(cursor+align-1)//align*align;at=cursor;data[at:at+len(raw)]=raw;cursor+=len(raw);assert cursor<0x3fe0;dedup[raw]=at;return at
for i,r in enumerate(rows):
 at=i*0x50;idx=r['guest_roster_id'];donor=r['donor_character'];src=enum('UnitTypeID',r['source_enum']);assert src==roster[idx];dn='P_BM_HEROINE' if donor==0 else 'P_BM_HERO';base=enum('UnitTypeID',dn);portrait=enum('StillID',r['portrait_enum']);name=r['root_name'];assert name.isascii() and len(name)<=64
 struct.pack_into('<IIqqqq',data,at,idx,donor,r['synthetic'],base,src,portrait)
 root=alloc(name.encode('utf-16le'),2);struct.pack_into('<iI',data,at+0x28,root-at,len(name))
 cues=r['combat_voice_groups'];assert len(cues)<=512 and len(set(cues))==len(cues);cue=alloc(struct.pack('<'+'I'*len(cues),*cues)) if cues else 0
 models=alloc(struct.pack('<9q',*costumes[donor]),8);pk=[enum('StillID','STL_'+dn+'_FACE_'+s) for s in ['S','M','BATTLE','BATTLE_ANGRY']];portraits=alloc(struct.pack('<4q',*pk),8)
 maps=[x for x in assets['private_normals'] if x['key']==r['key']];maps.sort(key=lambda x:x['segment']);assert [int(x['private_asset_id']) for x in maps]==r['private_timeline_ids']
 normal=alloc(b''.join(struct.pack('<qq',int(x['original_asset_id']),int(x['private_asset_id'])) for x in maps),8) if maps else 0
 struct.pack_into('<IIiiiiII',data,at+0x30,r['voice_chara_id'],len(cues),cue-at if cues else 0,models-at,portraits-at,normal-at if maps else 0,len(maps),r['hud_key']);assert r['hud_key']==100+idx
 resolved.append(dict(r,source_model=src,donor_model=base,portrait=portrait,row_offset=0x10000+at,normal_maps=[(int(x['original_asset_id']),int(x['private_asset_id'])) for x in maps]))
struct.pack_into('<I',data,0x3fe0,len(rows))
blocks=[]
def finish(a,name,unwind):
 code=a.done();blocks.append({'name':name,'offset':a.base-NEW,'hex':code.hex(),'unwind':unwind});return code
# Shared frozen lookup. Only unmanaged primitive state is read until a validated row is found.
a=A(0xd400);a.rip('cmp dword ptr [rip+REL],'+str(MAGIC),STATE);a.j('jne','none');a.rip('mov rax,qword ptr [rip+REL]',STATE+0x10);a.many('test rax,rax');a.j('je','none');a.rip('mov r10d,dword ptr [rip+REL]',STATE+8);a.rip('mov r8d,dword ptr [rip+REL]',COUNT);a.many('test r8d,r8d');a.j('je','none');a.many('cmp r8d,27');a.j('ja','none');a.rip('lea rax,[rip+REL]',TABLE);a.label('scan');a.many('cmp [rax],r10d');a.j('je','found');a.many('add rax,0x50;dec r8d');a.j('jne','scan');a.label('none');a.many('xor eax,eax;xor edx,edx;ret');a.label('found');a.rip('mov rdx,qword ptr [rip+REL]',STATE+0x18);a.ins('ret');finish(a,'frozen',0x7e00);assert a.pc<=NEW+0xd500
# Actor model bridge.
a=A(0x7000);begin(a);saveargs(a);a.ins(f'call {GET}');a.many('mov rbx,rax;test rbx,rbx');a.j('je','dispatch');model_scope(a,'rdi','rbx','dispatch');a.many('test r12,r12');a.j('je','dispatch');a.many('cmp [rdi+0x48],r12');a.j('jne','dispatch');a.many('movsxd r10,dword ptr [rbx+0x3c];add r10,rbx;mov ecx,9');a.label('model');a.many('cmp [r10],r13');a.j('je','warm');a.many('add r10,8;dec ecx');a.j('jne','model');a.j('jmp','dispatch');a.label('warm');singleton(a);a.many('test rax,rax');a.j('je','dispatch');a.many('mov rcx,rax;mov rdx,[rbx+8];xor r8d,r8d;call 0x1a1da40;test rax,rax');a.j('je','dispatch');a.many('cmp qword ptr [rax+0x18],0');a.j('je','dispatch');a.many('mov r13,[rbx+8]');a.rip('mov qword ptr [rip+REL],rdi',STATE+0x18);a.label('dispatch');argsback(a);restore(a);a.ins('jmp 0x27dc6f0');finish(a,'load',0x7e10);assert a.pc<=NEW+0x7400
# Exact synthetic-only weapon alias, preserving native donor equipment.
a=A(0x7400);begin(a);saveargs(a);a.ins(f'call {GET}');a.many('test rax,rax');a.j('je','out');a.many('cmp [rax+8],r13');a.j('jne','out');a.many('mov r13,[rax+0x10]');a.label('out');argsback(a);restore(a);a.ins('jmp 0x27e34b0');finish(a,'weapon',0x7e10);assert a.pc<=NEW+0x7500
# Change only the address argument at the scoped SkillTimelineAssetLoader load call.
a=A(0x7500);begin(a);saveargs(a);a.ins(f'call {GET}');a.many('mov rbx,rax;test rbx,rbx');a.j('je','out');a.many('test rdi,rdi');a.j('je','out');a.many('mov rbp,[rdi+0xb0]');model_scope(a,'rbp','rbx','out');a.many('test rdx,rdx');a.j('je','address_scope');a.many('cmp rbp,rdx');a.j('jne','out');a.label('address_scope');a.many('mov ecx,[rbx+0x48];test ecx,ecx');a.j('je','out');a.many('cmp ecx,3');a.j('ja','out');a.many('movsxd r10,dword ptr [rbx+0x44];add r10,rbx');a.label('alias');a.many('cmp [r10],r13');a.j('je','found');a.many('add r10,16;dec ecx');a.j('jne','alias');a.j('jmp','out');a.label('found');a.many('mov r13,[r10+8]');a.label('out');argsback(a);restore(a);a.ins('jmp 0x30899a0');finish(a,'timeline',0x7e10);assert a.pc<=NEW+0x7800
# Wrap the final prepared field getter. Its exact internal target is patched by C# Prepare.
a=A(0x7800);begin(a);getter_fix=a.pc-NEW+1;a.ins(f'call {NEW+0xb00}');a.many('mov r12,rax');a.rip('cmp dword ptr [rip+REL],'+str(MAGIC),STATE);a.j('jne','out');a.rip('mov ecx,dword ptr [rip+REL]',COUNT);a.many('cmp ecx,27');a.j('ja','out');a.rip('lea r10,[rip+REL]',TABLE);a.many('mov edx,0xffffffff;test ecx,ecx');a.j('je','store');a.label('map');a.many('cmp [r10+0x18],r12');a.j('je','found');a.many('add r10,0x50;dec ecx');a.j('jne','map');a.j('jmp','store');a.label('found');a.many('mov edx,[r10]');a.label('store');a.rip('mov dword ptr [rip+REL],edx',STATE+4);a.label('out');a.many('mov rax,r12');restore(a);a.ins('ret');finish(a,'capture',0x7e10);assert a.pc<=NEW+0x7c00
# Before the game's release paths invalidate any unit, invalidate only this owner's state.
native=pathlib.Path('C:/Users/Tanner/Downloads/AtelierReslerianaRW/GameAssembly.dll').read_bytes();assert hashlib.sha256(native).hexdigest()=='3ebf4417ffd2a4f886c5530e1c87bd0aac738822c1d52d4b2f07818cece1ba12';pe=struct.unpack_from('<I',native,60)[0];cnt=struct.unpack_from('<H',native,pe+6)[0];sh=pe+24+struct.unpack_from('<H',native,pe+20)[0];secs=[struct.unpack_from('<IIII',native,sh+j*40+8) for j in range(cnt)]
def raw(rva,n):
 vs,va,size,off=next(s for s in secs if s[1]<=rva<s[1]+s[2]);return native[off+rva-va:off+rva-va+n]
cleanup=[]
for off,site,name in [(0x7d00,0x1b56450,'clear')]:
 before=raw(site,5);ins=list(md.disasm(before,site));assert sum(i.size for i in ins)==5 and all(not i.disp_size or not any(o.type==CS_OP_MEM and o.mem.base==41 for o in i.operands) for i in ins)
 a=A(off);a.rip('cmp dword ptr [rip+REL],'+str(MAGIC),STATE);a.j('jne','original');a.rip('cmp qword ptr [rip+REL],rcx',STATE+0x10);a.j('jne','original');a.rip('mov dword ptr [rip+REL],0xffffffff',STATE+8);a.rip('mov qword ptr [rip+REL],0',STATE+0x18);a.rip('mov qword ptr [rip+REL],0',STATE+0x10);a.label('original');a.b.extend(before);a.ins(f'jmp {site+5}');finish(a,name,0x7e00);cleanup.append((site,off,before.hex()));assert a.pc<=NEW+off+0x100
# Awaited prewarm adapter, frozen once at the original initial LoadUnit delay.
a=A(0x8000);begin(a,0xc8);a.rip('cmp dword ptr [rip+REL],'+str(MAGIC),STATE);a.j('jne','frozen');a.many('xor r10d,r10d;test r15,r15');a.j('je','snapshot');a.many('mov r10,[r15+0x18];test r10,r10');a.j('je','snapshot');a.rip('cmp qword ptr [rip+REL],r10',STATE+0x10);a.j('je','frozen');a.label('snapshot');a.rip('mov eax,dword ptr [rip+REL]',STATE+4);a.rip('mov dword ptr [rip+REL],eax',STATE+8);a.rip('mov qword ptr [rip+REL],0',STATE+0x18);a.rip('mov qword ptr [rip+REL],r10',STATE+0x10);a.label('frozen');a.many('mov r15,r9;mov rax,[rsp+0x120];mov [rsp+0x20],rax;call 0x41ced80;mov [rsp+0x40],rax;xor eax,eax;mov [rsp+0x48],rax;movzx eax,word ptr [r15];mov [rsp+0x48],ax');a.ins(f'call {GET}');a.many('mov rbp,rax;test rbp,rbp');a.j('je','delay');singleton(a);a.many('mov r14,rax;test r14,r14');a.j('je','delay');a.many('mov rcx,r14;mov rdx,[rbp+8];xor r8d,r8d;call 0x1a1da40;test rax,rax');a.j('je','cold');a.many('cmp qword ptr [rax+0x18],0');a.j('jne','delay');a.label('cold');a.many('lea rcx,[rsp+0x50];mov rdx,r14;mov r8,[rbp+8];xor r9d,r9d;call 0x1a1c980');a.rip('lea rcx,[rip+REL]',0x5d21720);a.ins('call 0x34a4f0');a.rip('mov r13,qword ptr [rip+REL]',0x5d21720);a.many('test r13,r13');a.j('je','delay');a.many('test r13b,1');a.j('jne','delay');a.many('mov rcx,r13;mov edx,2;call 0x2a0a30;mov rbx,rax;test rbx,rbx');a.j('je','delay');a.many('cmp [rbx],r13');a.j('jne','delay');a.many('cmp qword ptr [rbx+0x10],0');a.j('jne','delay');a.many('cmp qword ptr [rbx+0x18],2');a.j('jne','delay');a.many('movdqu xmm0,[rsp+0x40];movdqu [rbx+0x20],xmm0;mov rcx,rbx;lea rdx,[rbx+0x20];mov r8,[rsp+0x40];call 0x2a1df0;movdqu xmm0,[rsp+0x50];movdqu [rbx+0x30],xmm0;mov rcx,rbx;lea rdx,[rbx+0x30];mov r8,[rsp+0x50];call 0x2a1df0;lea rcx,[rsp+0x60];mov rdx,rbx;xor r8d,r8d;call 0x41cc070;mov rax,[rsp+0x60];movzx edx,word ptr [rsp+0x68]');a.j('jmp','out');a.label('delay');a.many('mov rax,[rsp+0x40];movzx edx,word ptr [rsp+0x48]');a.label('out');a.many('mov [r15],dx');restore(a,0xc8);a.ins('ret');finish(a,'prewarm',0x8f00);assert a.pc<=NEW+0x8f00
fixups=[]
for b in blocks:
 for i in md.disasm(bytes.fromhex(b['hex']),NEW+b['offset']):
  if i.mnemonic in ['call','jmp'] and i.operands[0].type==CS_OP_IMM and not NEW<=i.operands[0].imm<NEW+0x20000:fixups.append(i.address-NEW+i.imm_offset)
  if i.disp_size and any(o.type==CS_OP_MEM and o.mem.base==41 for o in i.operands):
   t=i.address+i.size+i.disp
   if not NEW<=t<NEW+0x20000:fixups.append(i.address-NEW+i.disp_offset)
patches=[(0x2529b1f,0x7000,'e8cc2b2b00','call'),(0x27db87a,0x7400,'e8317c0000','call'),(0x27dd4ce,0x7400,'e8dd5f0000','call'),(0x1b63ee2,0x8000,'e899ae6602','call'),(0x2350af3,0x7500,'e8a88ed300','call')]+[(s,o,b,'jmp') for s,o,b in cleanup]
for site,off,before,op in patches:assert raw(site,len(bytes.fromhex(before))).hex()==before
info={'new_rva':NEW,'magic':MAGIC,'state_offset':0x15000,'table_offset':0x10000,'count_offset':0x13fe0,'getter_call_fixup':getter_fix,'blocks':blocks,'fixups':fixups,'data':data.hex(),'data_used':cursor,'rows':resolved,'patches':[{'rva':s,'offset':o,'before':b,'opcode':0xe8 if op=='call' else 0xe9} for s,o,b,op in patches]}
out=pathlib.Path(__file__).with_name('auto-combat-code.json');out.write_text(json.dumps(info,indent=2));lines=['namespace AtelierModLoader { internal static class AutoCombatCode {']
for b in blocks:lines.append('internal const string '+b['name']+'="'+b['hex']+'";')
lines.append('internal const string Data="'+data.hex()+'";');lines.append('internal const int GetterFixup='+str(getter_fix)+';');lines.append('internal static readonly int[] Fixups={'+','.join(map(str,fixups))+'};');lines.append('} }');(ROOT/'src/AtelierModLoader/AutoCombatCode.cs').write_text('\n'.join(lines)+'\n');print('PASS Auto core generated',[(b['name'],len(bytes.fromhex(b['hex']))) for b in blocks],'RO used',cursor,'rows',len(rows),'cleanup',cleanup)
