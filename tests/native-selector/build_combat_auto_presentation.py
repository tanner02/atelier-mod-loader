import json,pathlib,struct,sys
sys.path.insert(0,r'C:/Users/Tanner/Documents/Codex/2026-10-22/i-x20/work/pylibs')
from keystone import Ks,KS_ARCH_X86,KS_MODE_64
ks=Ks(KS_ARCH_X86,KS_MODE_64);BASE=0x6710000
class A:
 def __init__(self,off):self.base=BASE+off;self.b=bytearray();self.labels={};self.fix=[];self.external=[]
 @property
 def pc(self):return self.base+len(self.b)
 def ins(self,s):self.b.extend(ks.asm(s,self.pc)[0])
 def many(self,s):
  for l in s.split(';'):
   if l.strip():self.ins(l.strip())
 def label(self,s):self.labels[s]=self.pc
 def j(self,op,s):
  self.b.extend({'jmp':b'\xe9','je':b'\x0f\x84','jne':b'\x0f\x85','ja':b'\x0f\x87'}[op]);self.fix.append((len(self.b),s));self.b.extend(b'\0'*4)
 def ext(self,op,addr):self.b.extend(b'\xe8' if op=='call' else b'\xe9');self.external.append(self.pc-BASE);self.b.extend(struct.pack('<i',addr-self.pc-4))
 def call(self,offset):self.ins('call '+hex(BASE+offset))
 def done(self):
  for p,s in self.fix:self.b[p:p+4]=struct.pack('<i',self.labels[s]-(self.base+p+4))
  return bytes(self.b)
blocks=[];fix=[]
def block(a,unwind):blocks.append({'offset':a.base-BASE,'hex':a.done().hex(),'unwind':unwind});fix.extend(a.external)
def pro(a):a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0x88')
def epi(a):a.many('add rsp,0x88;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp')
# Actual CharacterObject root proof, only after the core confirms a live frozen battle owner.
a=A(0xb800);a.many('push rbx;push rbp;sub rsp,0x28;mov rbx,rax;mov rbp,rdx;test rbx,rbx');a.j('je','no');a.many('test rbp,rbp');a.j('je','no')
a.ins('lea rcx,[rip+'+str(BASE+0x15010-(a.pc+7))+']');a.many('mov rcx,[rcx];test rcx,rcx');a.j('je','no');a.many('cmp [rbp+0x10],rcx');a.j('jne','no')
a.many('cmp dword ptr [rbp+0xbc],5');a.j('ja','no');a.many('mov eax,[rbx+4];cmp [rbp+0xe0],eax');a.j('jne','no')
a.many('cmp qword ptr [rbp+0x258],0');a.j('jne','no');a.many('cmp dword ptr [rbp+0x260],0');a.j('jne','no')
a.many('mov rax,[rbp+0x48];test rax,rax');a.j('je','no');a.many('cmp byte ptr [rax+0x91],0');a.j('je','no')
a.many('mov rcx,[rax+0x28];test rcx,rcx');a.j('je','no');a.many('cmp qword ptr [rcx+0x10],0');a.j('je','no');a.many('xor edx,edx');a.ext('call',0x49ab550);a.many('test rax,rax');a.j('je','no')
a.many('mov ecx,[rbx+0x2c];test ecx,ecx');a.j('je','no');a.many('cmp ecx,80');a.j('ja','no');a.many('cmp [rax+0x10],ecx');a.j('je','name');a.many('lea edx,[rcx+7];cmp [rax+0x10],edx');a.j('jne','no')
for i,c in enumerate('(Clone)'):a.many(f'cmp word ptr [rax+rcx*2+{0x14+2*i}],{ord(c)}');a.j('jne','no')
a.label('name');a.many('movsxd r10,dword ptr [rbx+0x28];add r10,rbx;lea rdx,[rax+0x14]')
a.label('char');a.many('movzx eax,word ptr [r10];cmp [rdx],ax');a.j('jne','no');a.many('add rdx,2;add r10,2;dec ecx');a.j('jne','char');a.many('mov rax,rbx');a.j('jmp','done');a.label('no');a.many('xor eax,eax');a.label('done');a.many('add rsp,0x28;pop rbp;pop rbx;ret');block(a,0xbe70)
# Five existing addressed Still4K portrait paths.
for off,reg in [(0x9000,'rsi'),(0x9020,'r15'),(0x9040,'rbp')]:
 a=A(off);a.ins('mov r10,'+reg);a.ins('jmp '+hex(BASE+0x9100));block(a,0x9e00)
a=A(0x9100);pro(a);a.many('mov r12,rcx;mov r13,rdx;mov r14,r8;mov r15,r9;mov rbx,r10');a.call(0xd400);a.many('test rax,rax');a.j('je','done');a.many('test rbx,rbx');a.j('je','done');a.many('cmp rbx,rdx');a.j('jne','done');a.call(0xb800);a.many('test rax,rax');a.j('je','done');a.many('mov rbp,rax;movsxd rdx,dword ptr [rbp+0x40];add rdx,rbp;mov ecx,4')
a.label('key');a.many('cmp [rdx],r13');a.j('je','replace');a.many('add rdx,8;dec ecx');a.j('jne','key');a.j('jmp','done');a.label('replace');a.many('mov r13,[rbp+0x20]');a.label('done');a.many('mov rcx,r12;mov rdx,r13;mov r8,r14;mov r9,r15');epi(a);a.ext('jmp',0x980000);block(a,0x9e10)
# Both voice identity seams; the per-battle descriptor owns the verified cue list.
a=A(0xa000);a.ins('mov r10d,0x3e41e20c');a.ins('jmp '+hex(BASE+0xa100));block(a,0xbe00)
a=A(0xa020);a.many('xor r10d,r10d;test rbx,rbx');a.j('je','dispatch');a.ins('mov r10d,[rbx+0x14]');a.label('dispatch');a.ins('jmp '+hex(BASE+0xa100));block(a,0xbe00)
a=A(0xa100);pro(a);a.many('mov rbx,rdx;mov r12d,r10d');a.ext('call',0x1cd5350);a.many('mov r13d,eax');a.call(0xd400);a.many('test rax,rax');a.j('je','done');a.many('cmp rbx,rdx');a.j('jne','done');a.many('cmp dword ptr [rax+0x30],0');a.j('je','done');a.many('cmp dword ptr [rax+4],0');a.j('je','rias');a.many('cmp dword ptr [rax+4],5');a.j('jne','done');a.many('cmp r13d,2146417845');a.j('jne','done');a.j('jmp','actor');a.label('rias');a.many('cmp r13d,955696985');a.j('jne','done');a.label('actor');a.call(0xb800);a.many('test rax,rax');a.j('je','done');a.many('mov ecx,[rax+0x34];test ecx,ecx');a.j('je','done');a.many('cmp ecx,2048');a.j('ja','done');a.many('movsxd rdx,dword ptr [rax+0x38];add rdx,rax')
a.label('cue');a.many('cmp [rdx],r12d');a.j('je','replace');a.many('add rdx,4;dec ecx');a.j('jne','cue');a.j('jmp','done');a.label('replace');a.many('mov r13d,[rax+0x30]');a.label('done');a.many('mov eax,r13d');epi(a);a.ins('ret');block(a,0xbe10)
# Seven GenericImageList.Find calls. Never modify caller/native keys.
a=A(0xb000);a.many('xor r10d,r10d');a.ins('jmp '+hex(BASE+0xb100));block(a,0xbe40)
a=A(0xb020);a.many('xor r10d,r10d;test rdi,rdi');a.j('je','dispatch');a.many('mov r10,[rdi+0x60]');a.label('dispatch');a.ins('jmp '+hex(BASE+0xb100));block(a,0xbe40)
a=A(0xb040);a.many('mov r10,rbp');a.ins('jmp '+hex(BASE+0xb100));block(a,0xbe40)
a=A(0xb100);pro(a);a.many('mov r12,rcx;mov r13,rdx;mov r14,r8;mov r15,r9;mov rbx,r10;test r13,r13');a.j('je','original');a.call(0xd400);a.many('test rax,rax');a.j('je','original');a.many('test rbx,rbx');a.j('je','verify');a.many('cmp rbx,rdx');a.j('jne','original');a.label('verify');a.call(0xb800);a.many('test rax,rax');a.j('je','original');a.many('mov ecx,[rax+4];cmp [r13],ecx');a.j('jne','original');a.many('mov ecx,[rax];add ecx,100;mov [rsp+0x40],ecx;lea rdx,[rsp+0x40];mov rcx,r12;mov r8,r14;mov r9,r15');a.ext('call',0x364be80);a.many('test rax,rax');a.j('jne','done')
a.label('original');a.many('mov rcx,r12;mov rdx,r13;mov r8,r14;mov r9,r15');a.ext('call',0x364be80);a.label('done');epi(a);a.ins('ret');block(a,0xbe50)
assert all(x['offset']+len(bytes.fromhex(x['hex']))<0xbe00 for x in blocks)
root=pathlib.Path(__file__).resolve().parents[2]
patches=[(0x21f0c21,0x9000,'e8daf378fe'),(0x1c71177,0x9020,'e884eed0fe'),(0x1c71877,0x9020,'e884e7d0fe'),(0x1c746a2,0x9040,'e859b9d0fe'),(0x1c74758,0x9040,'e8a3b8d0fe'),(0x1cd9bff,0xa000,'e84cb7ffff'),(0x1ce5eca,0xa020,'e881f4feff'),(0x1017348,0xb000,'e8334b6302'),(0x10175ca,0xb000,'e8b1486302'),(0x1018f24,0xb000,'e8572f6302'),(0x1019567,0xb000,'e814296302'),(0x25e9322,0xb020,'e8592b0601'),(0x1c747bf,0xb040,'e8bc769d01'),(0x1c748eb,0xb040,'e890759d01')]
unwind={0x9e00:'01000000',0x9e10:'01110800110111000af008e006d004c002300150',0xbe00:'01000000',0xbe10:'01110800110111000af008e006d004c002300150',0xbe40:'01000000',0xbe50:'01110800110111000af008e006d004c002300150',0xbe70:'010603000642025001300000'}
result={'new_rva':BASE,'blocks':blocks,'fixups':fix,'unwind':unwind,'patches':[{'rva':s,'offset':o,'before':h} for s,o,h in patches]};(root/'tests/native-selector/combat-auto-presentation.json').write_text(json.dumps(result,indent=2))
lines=['namespace AtelierModLoader { internal static class AutoCombatPresentationCode {']
for i,b in enumerate(blocks):lines.append(f'internal const string block{i}="{b["hex"]}";')
lines.append('internal static readonly int[] offsets={'+','.join(str(b['offset']) for b in blocks)+'};');lines.append('internal static readonly int[] unwinds={'+','.join(str(b['unwind']) for b in blocks)+'};');lines.append('internal static readonly int[] fixups={'+','.join(str(f) for f in fix)+'};');lines.append('} }');(root/'src/AtelierModLoader/AutoCombatPresentationCode.cs').write_text('\n'.join(lines)+'\n');print('PASSgenerated12dynamicpresentationblocks',[(hex(b['offset']),len(bytes.fromhex(b['hex']))) for b in blocks])
