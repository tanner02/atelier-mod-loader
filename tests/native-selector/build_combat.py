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

NEW=0x6710000;LOAD=NEW+0x7000;WEAPON=NEW+0x7400;PREWARM=NEW+0x8000
from combat_variants import choice
variant=choice(sys.argv[1] if len(sys.argv)>1 else 'marie-rias')
SYNTHETIC=variant['synthetic'];RIAS=variant['weapon_model'];DONOR=variant['donor_character']
testroot=pathlib.Path(__file__).resolve().parent; allowed=variant['allowed']
assert len(allowed)==9 and len(set(allowed))==9
a=A(LOAD)
# This helper replaces only the sole load call inside BattleUnit.BMNCDGALOIF.
# Its preserved RDI is the BattleUnit owner. No unit state is written.
a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0x88')
a.many('mov r12,rcx;mov r13,rdx;mov r14,r8;mov r15,r9')
a.many('test rdi,rdi');a.j('je','dispatch')
a.many('test rcx,rcx');a.j('je','dispatch')
a.many('cmp dword ptr [rdi+0xbc],5');a.j('ja','dispatch')
a.many(f'cmp dword ptr [rdi+0xe0],{DONOR}');a.j('jne','dispatch')
a.many('cmp qword ptr [rdi+0x48],rcx');a.j('jne','dispatch')
a.many('cmp qword ptr [rdi+0x258],0');a.j('jne','dispatch')
a.many('cmp dword ptr [rdi+0x260],0');a.j('jne','dispatch')
for model in allowed:
 a.ins(f'mov rax,{model}');a.ins('cmp rdx,rax');a.j('je','replace')
a.j('jmp','dispatch')
a.label('replace')
# Never introduce a cold asynchronous model into the original one-frame load.
a.rip('lea rcx,[rip+REL]',0x5ca9878);a.ins('call 0x34a4f0');a.rip('mov rcx,qword ptr [rip+REL]',0x5ca9878);a.ins('call 0x33090a0');a.ins('test rax,rax');a.j('je','dispatch')
a.many('mov rcx,rax');a.ins(f'mov rdx,{SYNTHETIC}');a.many('xor r8d,r8d;call 0x1a1da40;test rax,rax');a.j('je','dispatch');a.ins('cmp qword ptr [rax+0x18],0');a.j('je','dispatch');a.ins(f'mov r13,{SYNTHETIC}')
a.label('dispatch');a.many('mov rcx,r12;mov rdx,r13;mov r8,r14;mov r9,r15;add rsp,0x88;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp');a.ins('jmp 0x27dc6f0');load=a.done()
a=A(WEAPON)
# A synthetic ID has no native weapon master row. Only this model's weapon
# setup call is normalized to Rias, retaining her native equipment behavior.
a.ins(f'mov rax,{SYNTHETIC}');a.ins('cmp rdx,rax');a.j('jne','dispatch');a.ins(f'mov rdx,{RIAS}')
a.label('dispatch');a.ins('jmp 0x27e34b0');weapon=a.done()
a=A(PREWARM)
# This exact DelayFramePromise.Create is awaited before EBC starts any actor.
# Compose its existing delay/cancellation with the native synthetic load task.
a.many('push rbp;push rbx;push r12;push r13;push r14;push r15;sub rsp,0xc8;mov r15,r9')
a.many('mov rax,qword ptr [rsp+0x120];mov qword ptr [rsp+0x20],rax')
a.ins('call 0x41ced80')
a.many('mov qword ptr [rsp+0x40],rax;xor eax,eax;mov qword ptr [rsp+0x48],rax;movzx eax,word ptr [r15];mov word ptr [rsp+0x48],ax')
a.rip('lea rcx,[rip+REL]',0x5ca9878);a.ins('call 0x34a4f0');a.rip('mov rcx,qword ptr [rip+REL]',0x5ca9878);a.ins('call 0x33090a0');a.many('mov r14,rax;test r14,r14');a.j('je','delay')
a.many('mov rcx,r14');a.ins(f'mov rdx,{SYNTHETIC}');a.many('xor r8d,r8d;call 0x1a1da40;test rax,rax');a.j('je','cold');a.ins('cmp qword ptr [rax+0x18],0');a.j('jne','delay')
a.label('cold');a.many('lea rcx,[rsp+0x50];mov rdx,r14');a.ins(f'mov r8,{SYNTHETIC}');a.many('xor r9d,r9d;call 0x1a1c980')
a.rip('lea rcx,[rip+REL]',0x5d21720);a.ins('call 0x34a4f0');a.rip('mov r13,qword ptr [rip+REL]',0x5d21720)
a.many('test r13,r13');a.j('je','delay');a.ins('test r13b,1');a.j('jne','delay')
a.many('mov rcx,r13;mov edx,2;call 0x2a0a30;mov rbx,rax;test rbx,rbx');a.j('je','delay')
a.ins('cmp qword ptr [rbx],r13');a.j('jne','delay');a.ins('cmp qword ptr [rbx+0x10],0');a.j('jne','delay');a.ins('cmp qword ptr [rbx+0x18],2');a.j('jne','delay')
a.many('movdqu xmm0,xmmword ptr [rsp+0x40];movdqu xmmword ptr [rbx+0x20],xmm0;mov rcx,rbx;lea rdx,[rbx+0x20];mov r8,qword ptr [rsp+0x40];call 0x2a1df0')
a.many('movdqu xmm0,xmmword ptr [rsp+0x50];movdqu xmmword ptr [rbx+0x30],xmm0;mov rcx,rbx;lea rdx,[rbx+0x30];mov r8,qword ptr [rsp+0x50];call 0x2a1df0')
a.many('lea rcx,[rsp+0x60];mov rdx,rbx;xor r8d,r8d;call 0x41cc070;mov rax,qword ptr [rsp+0x60];movzx edx,word ptr [rsp+0x68]');a.j('jmp','out')
a.label('delay');a.many('mov rax,qword ptr [rsp+0x40];movzx edx,word ptr [rsp+0x48]')
a.label('out');a.many('mov word ptr [r15],dx;add rsp,0xc8;pop r15;pop r14;pop r13;pop r12;pop rbx;pop rbp;ret');prewarm=a.done()
fixups=[]
for start,code in [(LOAD,load),(WEAPON,weapon),(PREWARM,prewarm)]:
 for ins in md.disasm(code,start):
  if ins.mnemonic in ['call','jmp'] and ins.operands[0].type==2:
   target=ins.operands[0].imm
   if not NEW<=target<NEW+0xe000:fixups.append(ins.address-NEW+ins.imm_offset)
  if ins.disp_size and any(op.type==3 and op.mem.base==41 for op in ins.operands):
   target=ins.address+ins.size+ins.disp
   if not NEW<=target<NEW+0xe000:fixups.append(ins.address-NEW+ins.disp_offset)
assert len(load)<0x400 and len(weapon)<0x100 and len(prewarm)<0xf00
patches=[]
for site,target,expected in [(0x2529b1f,LOAD,0x27dc6f0),(0x27db87a,WEAPON,0x27e34b0),(0x27dd4ce,WEAPON,0x27e34b0),(0x1b63ee2,PREWARM,0x41ced80)]:
 before=bytes.fromhex({0x2529b1f:'e8cc2b2b00',0x27db87a:'e8317c0000',0x27dd4ce:'e8dd5f0000',0x1b63ee2:'e899ae6602'}[site]);ins=list(md.disasm(before,site));assert len(ins)==1 and ins[0].mnemonic=='call' and ins[0].operands[0].imm==expected,(hex(site),before.hex(),[(i.mnemonic,i.op_str) for i in ins])
 after=b'\xe8'+struct.pack('<i',target-site-5);patches.append({'rva':site,'before':before.hex(),'after':after.hex()})
root=testroot.parents[1]/'src/AtelierModLoader'
class_name='CombatOptionCode' if variant['stem']=='Marie' else 'CombatOptionCode'+variant['stem']
root.joinpath(class_name+'.cs').write_text('namespace AtelierModLoader { internal static class '+class_name+' {\n internal const string load="'+load.hex()+'";\n internal const string weapon="'+weapon.hex()+'";\n internal const string prewarm="'+prewarm.hex()+'";\n internal static readonly int[] fixups={'+','.join(map(str,fixups))+'};\n} }\n')
info={'load':load.hex(),'weapon':weapon.hex(),'prewarm':prewarm.hex(),'load_start':LOAD,'weapon_start':WEAPON,'prewarm_start':PREWARM,'fixups':fixups,'synthetic':SYNTHETIC,'rias':RIAS,'allowed':allowed,'patches':patches,'leaf_unwind':'01000000','load_unwind':'01110800110111000af008e006d004c002300150','prewarm_unwind':'01110800110119000af008e006d004c002300150'}
info.update(variant)
filename='combat-code.json' if variant['stem']=='Marie' else 'combat-code-'+variant['key']+'.json'
(testroot/filename).write_text(json.dumps(info,indent=2));print('Combat helpers',len(load),len(weapon),len(prewarm),'externalfixups',fixups,'patches',patches)
