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
 def call(self,addr):self.b.extend(b'\xe8');self.external.append(self.pc-BASE);self.b.extend(struct.pack('<i',addr-self.pc-4))
 def done(self):
  for p,s in self.fix:self.b[p:p+4]=struct.pack('<i',self.labels[s]-(self.base+p+4))
  return bytes(self.b)
blocks=[]
a=A(0xa000);a.ins('mov r10d,0x3e41e20c');a.ins('jmp '+hex(BASE+0xa100));blocks.append({'offset':0xa000,'hex':a.done().hex(),'unwind':0xbe00})
a=A(0xa020);a.many('xor r10d,r10d;test rbx,rbx');a.j('je','dispatch');a.ins('mov r10d,[rbx+0x14]');a.label('dispatch');a.ins('jmp '+hex(BASE+0xa100));blocks.append({'offset':0xa020,'hex':a.done().hex(),'unwind':0xbe00})
a=A(0xa100);a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0x88')
a.many('mov rbx,rdx;mov r12d,r10d');a.call(0x1cd5350);a.many('mov r13d,eax')
# Immutable per-mode config is local to the same relocated allocation.
a.ins('lea r14,[rip+'+str(BASE+0xb800-(a.pc+7))+']')
a.many('cmp eax,[r14+8]');a.j('jne','done')
a.many('test rbx,rbx');a.j('je','done')
a.many('cmp dword ptr [rbx+0xbc],5');a.j('ja','done')
a.many('mov eax,[r14+4];cmp [rbx+0xe0],eax');a.j('jne','done')
a.many('cmp qword ptr [rbx+0x258],0');a.j('jne','done')
a.many('cmp dword ptr [rbx+0x260],0');a.j('jne','done')
a.many('mov ecx,[r14+16];test ecx,ecx');a.j('je','done');a.many('cmp ecx,64');a.j('ja','done');a.many('lea r15,[r14+0x100]')
a.label('cue');a.many('cmp [r15],r12d');a.j('je','actor');a.many('add r15,4;dec ecx');a.j('jne','cue');a.j('jmp','done')
a.label('actor');a.many('mov rax,[rbx+0x48];test rax,rax');a.j('je','done');a.many('cmp byte ptr [rax+0x91],0');a.j('je','done')
a.many('mov rcx,[rax+0x28];test rcx,rcx');a.j('je','done');a.many('cmp qword ptr [rcx+0x10],0');a.j('je','done')
a.many('xor edx,edx');a.call(0x49ab550);a.many('test rax,rax');a.j('je','done')
a.many('mov ecx,[r14+12];test ecx,ecx');a.j('je','done');a.many('cmp ecx,80');a.j('ja','done')
a.many('cmp [rax+0x10],ecx');a.j('je','name');a.many('lea edx,[rcx+7];cmp [rax+0x10],edx');a.j('jne','done')
for i,c in enumerate('(Clone)'):a.many(f'cmp word ptr [rax+rcx*2+{0x14+2*i}],{ord(c)}');a.j('jne','done')
a.label('name');a.many('lea rdx,[rax+0x14];lea r15,[r14+24]')
a.label('char');a.many('movzx eax,word ptr [r15];cmp [rdx],ax');a.j('jne','done');a.many('add rdx,2;add r15,2;dec ecx');a.j('jne','char');a.many('mov r13d,[r14]')
a.label('done');a.many('mov eax,r13d;add rsp,0x88;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp;ret')
blocks.append({'offset':0xa100,'hex':a.done().hex(),'unwind':0xbe10});assert a.pc<BASE+0xb800
root=pathlib.Path(__file__).resolve().parents[2]
# Export only groups whose complete actual AudioClip chain was verified.
audit=json.loads((root/'tests/native-selector/combat-voice-cues.json').read_text())
cues={r['chara_id']:sorted({c['id'] for c in r['groups']}) for r in audit['characters']}
result={'new_rva':BASE,'blocks':blocks,'fixups':a.external,'unwind':{'48640':'01000000','48656':'01110800110111000af008e006d004c002300150'},'cue_groups':cues,'patches':[{'rva':0x1cd9bff,'offset':0xa000,'before':'e84cb7ffff'},{'rva':0x1ce5eca,'offset':0xa020,'before':'e881f4feff'}]}
(root/'tests/native-selector/combat-voice-code.json').write_text(json.dumps(result,indent=2))
lines=['namespace AtelierModLoader { internal static class CombatVoiceCode {']
for i,b in enumerate(blocks):lines.append(f'internal const string block{i}="{b["hex"]}";')
lines.append('internal static readonly int[] fixups={'+','.join(str(v) for v in a.external)+'};')
for char,ids in cues.items():lines.append('internal static readonly int[] cues'+str(char)+'={'+','.join(str(v) for v in ids)+'};')
lines.append('} }');(root/'src/AtelierModLoader/CombatVoiceCode.cs').write_text('\n'.join(lines)+'\n')
print('PASS generated',len(a.b),'bytes voicehelper',a.external,'cue counts', {k:len(v) for k,v in cues.items()})
