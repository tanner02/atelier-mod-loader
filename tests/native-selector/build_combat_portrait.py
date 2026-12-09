import json,pathlib,struct,sys
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from capstone import Cs,CS_ARCH_X86,CS_MODE_64
from keystone import Ks,KS_ARCH_X86,KS_MODE_64
ks=Ks(KS_ARCH_X86,KS_MODE_64)
from combat_variants import choice
variant=choice(sys.argv[1] if len(sys.argv)>1 else 'marie-rias')
BASE=0x6710000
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
 def external_call(self,op,addr):
  self.b.extend(b'\xe8' if op=='call' else b'\xe9');self.external.append(self.pc-BASE);self.b.extend(struct.pack('<i',addr-self.pc-4))
 def done(self):
  for p,s in self.fix:self.b[p:p+4]=struct.pack('<i',self.labels[s]-(self.base+p+4))
  return bytes(self.b)

blocks=[]
for off,reg in [(0x9000,'rsi'),(0x9020,'r15'),(0x9040,'rbp')]:
 a=A(off);a.many('mov r10,'+reg);a.ins('jmp '+hex(BASE+0x9100));blocks.append({'offset':off,'hex':a.done().hex(),'unwind':0x9e00})
a=A(0x9100)
a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0x88')
a.many('mov r12,rcx;mov r13,rdx;mov r14,r8;mov r15,r9;mov rbx,r10')
# Only known Rias portrait keys are eligible, never element/weakness/timeline overlays.
for key in variant['portrait_keys']:
 a.many('mov rax,'+str(key)+';cmp r13,rax');a.j('je','actor')
a.j('jmp','dispatch');a.label('actor')
a.many('test rbx,rbx');a.j('je','dispatch')
a.many('cmp dword ptr [rbx+0xbc],5');a.j('ja','dispatch')
a.many(f'cmp dword ptr [rbx+0xe0],{variant["donor_character"]}');a.j('jne','dispatch')
a.many('cmp qword ptr [rbx+0x258],0');a.j('jne','dispatch')
a.many('cmp dword ptr [rbx+0x260],0');a.j('jne','dispatch')
a.many('mov rax,[rbx+0x48];test rax,rax');a.j('je','dispatch')
a.many('cmp byte ptr [rax+0x91],0');a.j('je','dispatch')
a.many('mov rcx,[rax+0x28];test rcx,rcx');a.j('je','dispatch')
a.many('cmp qword ptr [rcx+0x10],0');a.j('je','dispatch')
a.many('xor edx,edx');a.external_call('call',0x49ab550)
a.many('test rax,rax');a.j('je','dispatch')
# Object.get_name on the loaded CharacterObject resolves its actual owning root object.
# Require the unique synthetic prefab name, with optional standard Unity clone suffix.
name=variant['root_name']
a.many(f'cmp dword ptr [rax+0x10],{len(name)}');a.j('je','name')
a.many(f'cmp dword ptr [rax+0x10],{len(name)+7}');a.j('jne','dispatch')
for n,c in enumerate('(Clone)'):
 a.many(f'cmp word ptr [rax+{0x14+2*(len(name)+n)}],{ord(c)}');a.j('jne','dispatch')
a.label('name')
for n,c in enumerate(name):
 a.many(f'cmp word ptr [rax+{0x14+n*2}],{ord(c)}');a.j('jne','dispatch')
a.many(f'mov r13,{variant["portrait"]}')
a.label('dispatch')
a.many('mov rcx,r12;mov rdx,r13;mov r8,r14;mov r9,r15;add rsp,0x88;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp')
a.external_call('jmp',0x980000)
blocks.append({'offset':0x9100,'hex':a.done().hex(),'unwind':0x9e10})
assert 0x9100+len(a.b)<0x9e00
result={'new_rva':BASE,'blocks':blocks,'fixups':a.external,'unwind':{'40448':'01000000','40464':'01110800110111000af008e006d004c002300150'},'patches':[
 {'rva':0x21f0c21,'before':'e8daf378fe','offset':0x9000},
 {'rva':0x1c71177,'before':'e884eed0fe','offset':0x9020},
 {'rva':0x1c71877,'before':'e884e7d0fe','offset':0x9020},
 {'rva':0x1c746a2,'before':'e859b9d0fe','offset':0x9040},
 {'rva':0x1c74758,'before':'e8a3b8d0fe','offset':0x9040}]}
root=pathlib.Path(__file__).resolve().parents[2]
result.update(variant)
filename='combat-portrait-code.json' if variant['stem']=='Marie' else 'combat-portrait-code-'+variant['key']+'.json'
(root/'tests/native-selector'/filename).write_text(json.dumps(result,indent=2))
class_name='CombatPortraitCode' if variant['stem']=='Marie' else 'CombatPortraitCode'+variant['stem']
lines=['namespace AtelierModLoader { internal static class '+class_name+' {']
for i,b in enumerate(blocks):lines.append(f'internal const string block{i}="{b["hex"]}";')
lines.append('internal static readonly int[] fixups=new int[]{'+','.join(str(v) for v in a.external)+'};')
lines.append('} }')
(root/'src/AtelierModLoader'/(class_name+'.cs')).write_text('\n'.join(lines)+'\n')
print('PASS generated',len(a.b),'bytes portrait helper; external fixups',a.external)

