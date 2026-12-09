import json, pathlib, sys, struct
from capstone import Cs,CS_ARCH_X86,CS_MODE_64
md=Cs(CS_ARCH_X86,CS_MODE_64);md.detail=True
import sys,pathlib,struct,json
from keystone import Ks,KS_ARCH_X86,KS_MODE_64
ks=Ks(KS_ARCH_X86,KS_MODE_64)
class A:
 def __init__(self,base):self.base=base;self.b=bytearray();self.labels={};self.fix=[]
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
  codes={'jmp':b'\xe9','je':b'\x0f\x84','jne':b'\x0f\x85','jae':b'\x0f\x83','jb':b'\x0f\x82','ja':b'\x0f\x87','js':b'\x0f\x88'};self.b.extend(codes[op]);self.fix.append((len(self.b),s));self.b.extend(b'\0'*4)
 def done(self):
  for p,s in self.fix:self.b[p:p+4]=struct.pack('<i',self.labels[s]-(self.base+p+4))
  return bytes(self.b)

NEW=0x6710000; START=NEW+0x4000; TABLE=NEW+0x5000; ALLOWED=NEW+0x5300
a=A(START)
a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0x88')
a.ins(f'call {NEW+0xb00}');a.ins('mov r12,rax')
a.rip('mov rcx,qword ptr [rip+REL]',0x5d20d80);a.ins('call 0x33090a0');a.ins('test rax,rax');a.j('je','fallback')
a.many('mov r14,qword ptr [rax+0x40];test r14,r14');a.j('je','fallback')
a.many('movzx ebx,byte ptr [r14+0x89];cmp byte ptr [r14+0x8a],0xa7');a.j('je','index')
a.many('movzx ebx,byte ptr [r14+0x88];imul ebx,ebx,5')
a.label('index');a.many('cmp ebx,0');a.j('je','supported');a.ins('cmp ebx,5');a.j('jne','fallback')
a.label('supported');a.rip('lea r13,[rip+REL]',TABLE);a.many('imul eax,ebx,24;add r13,rax;mov eax,dword ptr [r13];test eax,eax');a.j('je','fallback');a.ins('cmp eax,1');a.j('je','equipped');a.ins('cmp eax,2');a.j('jne','fallback')
# Only an owned costume is selected. The host has already validated exact model/character pairs.
a.many('mov rcx,qword ptr [r14+0xd0];test rcx,rcx');a.j('je','fallback');a.many('mov edx,dword ptr [r13+4];xor r8d,r8d');a.ins('call 0x1e033e0');a.ins('test al,al');a.j('je','fallback');a.many('mov rax,qword ptr [r13+8]');a.j('jmp','out')
# Reading the native equipped model preserves the game's costume ownership and save state.
a.label('equipped');a.many('mov rcx,qword ptr [r14+0x40];test rcx,rcx');a.j('je','fallback');a.many('mov edx,ebx;xor r8d,r8d');a.ins('call 0x18ddd10');a.ins('test rax,rax');a.j('je','fallback');a.many('mov rax,qword ptr [rax+0x60]')
a.rip('lea rdx,[rip+REL]',ALLOWED);a.ins('cmp ebx,0');a.j('je','check');a.ins('add rdx,72');a.label('check');a.ins('mov ecx,9');a.label('loop');a.ins('cmp rax,qword ptr [rdx]');a.j('je','out');a.many('add rdx,8;dec ecx');a.j('jne','loop')
a.label('fallback');a.ins('mov rax,r12');a.label('out');a.many('add rsp,0x88;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp;ret')
code=a.done();fix=[]
for i in md.disasm(code,START):
 if i.mnemonic=='call':
  target=i.operands[0].imm
  if not NEW<=target<NEW+0x6000:fix.append(i.address-START+i.imm_offset)
 if i.disp_size and any(op.type==3 and op.mem.base==41 for op in i.operands):
  target=i.address+i.size+i.disp
  if not NEW<=target<NEW+0x6000:fix.append(i.address-START+i.disp_offset)
assert len(code)<0x1000
testroot=pathlib.Path(__file__).resolve().parent
root=testroot.parents[1]/'src/AtelierModLoader'
root.joinpath('OutfitOptionCode.cs').write_text('namespace AtelierModLoader { internal static class OutfitOptionCode {\n internal const string code="'+code.hex()+'";\n internal static readonly int[] fixups={'+','.join(map(str,fix))+'};\n} }\n')
catalog=json.loads((testroot/'outfit-code.json').read_text())['catalog']
(testroot/'outfit-code.json').write_text(json.dumps({'code':code.hex(),'fixups':fix,'start':START,'table':TABLE,'allowed':ALLOWED,'labels':a.labels,'catalog':catalog},indent=2))
print('Outfit helper',len(code),'bytes; external fixups',fix)
