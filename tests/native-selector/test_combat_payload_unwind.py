"""Verify bounds and Windows unwind of actual C# combat/composed payload exports."""
import ctypes as C,json,pathlib,struct,sys
from capstone import Cs,CS_ARCH_X86,CS_MODE_64
root=pathlib.Path(sys.argv[1]);md=Cs(CS_ARCH_X86,CS_MODE_64)
k=C.WinDLL('kernel32');nt=C.WinDLL('ntdll');k.VirtualAlloc.restype=C.c_void_p;k.VirtualAlloc.argtypes=[C.c_void_p,C.c_size_t,C.c_uint,C.c_uint];k.VirtualFree.argtypes=[C.c_void_p,C.c_size_t,C.c_uint]
nt.RtlAddFunctionTable.argtypes=[C.c_void_p,C.c_uint,C.c_ulonglong];nt.RtlDeleteFunctionTable.argtypes=[C.c_void_p]
nt.RtlLookupFunctionEntry.argtypes=[C.c_ulonglong,C.POINTER(C.c_ulonglong),C.c_void_p];nt.RtlLookupFunctionEntry.restype=C.c_void_p
nt.RtlVirtualUnwind.argtypes=[C.c_uint,C.c_ulonglong,C.c_ulonglong,C.c_void_p,C.c_void_p,C.POINTER(C.c_ulonglong),C.POINTER(C.c_ulonglong),C.c_void_p]
registers={'rbx':0x90,'rbp':0xa0,'rsi':0xa8,'rdi':0xb0,'r12':0xd8,'r13':0xe0,'r14':0xe8,'r15':0xf0}
def w(addr,value):C.memmove(addr,struct.pack('<Q',value),8)
def q(addr):return struct.unpack('<Q',C.string_at(addr,8))[0]
count=0
for name in (sys.argv[2:] or ['combat','combat-equipment-outfit']):
 blob=(root/(name+'.bin')).read_bytes();layout=json.loads((root/(name+'.json')).read_text());rows=layout['runtime_functions_relative'];assert len(blob)<=0x14000
 assert rows==sorted(rows) and all(0<=a<b<=len(blob) and 0<=c<len(blob)-3 for a,b,c in rows)
 assert all(rows[i][1]<=rows[i+1][0] for i in range(len(rows)-1))
 assert all(0<=at<len(blob)-3 for at in layout['external_rel32_fixups']) and len(set(layout['external_rel32_fixups']))==len(layout['external_rel32_fixups'])
 assert len(rows)*12<=0x1000
 base=k.VirtualAlloc(None,0x20000,0x3000,0x40);assert base
 C.memmove(base,blob,len(blob));records=b''.join(struct.pack('<III',*row) for row in rows);C.memmove(base+0x14000,records,len(records));assert nt.RtlAddFunctionTable(base+0x14000,len(rows),base)
 try:
  for begin,end,unwind in rows:
   prolog=blob[unwind+1];assert begin+prolog<end
   insns=list(md.disasm(blob[begin:end],base+begin))
   body=next(i for i in insns if i.address>=base+begin+prolog)
   # A legacy original-function trampoline jumps into the game's own body.
   # Its meaningful local sample is the last prologue instruction, before that jump.
   offset=(next(i.address for i in reversed(insns) if i.address<base+begin+prolog) if prolog and body.mnemonic=='jmp' else body.address)-(base+begin)
   # Simulate the ACTUAL emitted prologue on a valid Windows stack buffer.
   stack=C.create_string_buffer(8192);ctx=C.create_string_buffer(1232);initial=C.addressof(stack)+4096;sp=initial;w(initial,0x123456789)
   values={name:0xabc000+i for i,name in enumerate(registers)}
   consumed=0
   for ins in md.disasm(blob[begin:begin+offset],base+begin):
    consumed+=ins.size
    if ins.mnemonic=='push' and ins.op_str in values:sp-=8;w(sp,values[ins.op_str])
    elif ins.mnemonic=='sub' and ins.op_str.startswith('rsp, '):sp-=int(ins.op_str.split(', ')[1],0)
    elif ins.mnemonic=='mov' and ins.op_str=='rbp, rsp':values['rbp']=sp
    else:raise AssertionError(('unhandled prologue instruction',name,hex(begin),ins.mnemonic,ins.op_str))
   assert consumed==offset
   # Windows reports an instruction boundary, never the trailing byte of an opcode.
   # A mid-instruction C3 byte can otherwise be mistaken for an epilogue RET.
   pc=base+begin+offset;image=C.c_ulonglong();entry=nt.RtlLookupFunctionEntry(pc,C.byref(image),None);assert entry and image.value==base
   w(C.addressof(ctx)+0x98,sp);w(C.addressof(ctx)+0xf8,pc)
   for reg,at in registers.items():w(C.addressof(ctx)+at,values[reg])
   hd=C.c_ulonglong();ef=C.c_ulonglong();nt.RtlVirtualUnwind(0,base,pc,entry,ctx,C.byref(hd),C.byref(ef),None)
   assert q(C.addressof(ctx)+0x98)==initial+8 and q(C.addressof(ctx)+0xf8)==0x123456789,(name,hex(begin),hex(pc),hex(q(C.addressof(ctx)+0x98)),hex(q(C.addressof(ctx)+0xf8)))
   for i,at in enumerate(registers.values()):assert q(C.addressof(ctx)+at)==0xabc000+i,(name,hex(begin),hex(at))
   count+=1
  print('PASS',name,len(rows),'actual payload functions: sorted/nonoverlapping code bounds, unique fixups, 14000 table capacity, real Windows unwind of actual prologues and all preserved GPRs')
 finally:assert nt.RtlDeleteFunctionTable(base+0x14000);assert k.VirtualFree(base,0,0x8000)
print('PASS',count,'total actual combat/composed function unwind records')
