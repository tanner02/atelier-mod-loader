"""Ask Windows to unwind the actual personalized equipment helper (no game execution)."""
import ctypes as C,json,pathlib,struct,sys
root=pathlib.Path(sys.argv[1]);blob=(root/'rod.bin').read_bytes();layout=json.loads((root/'rod.json').read_text())
k=C.WinDLL('kernel32');nt=C.WinDLL('ntdll');k.VirtualAlloc.restype=C.c_void_p;k.VirtualAlloc.argtypes=[C.c_void_p,C.c_size_t,C.c_uint,C.c_uint];k.VirtualFree.argtypes=[C.c_void_p,C.c_size_t,C.c_uint]
base=k.VirtualAlloc(None,0x10000,0x3000,0x40);assert base
C.memmove(base,blob,len(blob));records=b''.join(struct.pack('<III',*r) for r in layout['runtime_functions_relative']);C.memmove(base+0xe000,records,len(records))
nt.RtlAddFunctionTable.argtypes=[C.c_void_p,C.c_uint,C.c_ulonglong];nt.RtlDeleteFunctionTable.argtypes=[C.c_void_p];assert nt.RtlAddFunctionTable(base+0xe000,len(records)//12,base)
nt.RtlLookupFunctionEntry.argtypes=[C.c_ulonglong,C.POINTER(C.c_ulonglong),C.c_void_p];nt.RtlLookupFunctionEntry.restype=C.c_void_p
nt.RtlVirtualUnwind.argtypes=[C.c_uint,C.c_ulonglong,C.c_ulonglong,C.c_void_p,C.c_void_p,C.POINTER(C.c_ulonglong),C.POINTER(C.c_ulonglong),C.c_void_p]
def w(addr,value):C.memmove(addr,struct.pack('<Q',value),8)
def q(addr):return struct.unpack('<Q',C.string_at(addr,8))[0]
try:
 stack=C.create_string_buffer(4096);ctx=C.create_string_buffer(1232);initial=C.addressof(stack)+2048;pc=base+0x2430;image=C.c_ulonglong();entry=nt.RtlLookupFunctionEntry(pc,C.byref(image),None);assert entry and image.value==base
 w(initial,0x123456789);sp=initial
 for i in range(8):sp-=8;w(sp,0xabc000+i)
 sp-=0x68;w(C.addressof(ctx)+0x98,sp);w(C.addressof(ctx)+0xf8,pc);hd=C.c_ulonglong();ef=C.c_ulonglong();nt.RtlVirtualUnwind(0,base,pc,entry,ctx,C.byref(hd),C.byref(ef),None)
 assert q(C.addressof(ctx)+0x98)==initial+8 and q(C.addressof(ctx)+0xf8)==0x123456789
 for i,reg in enumerate([0x90,0xa0,0xa8,0xb0,0xd8,0xe0,0xe8,0xf0]):assert q(C.addressof(ctx)+reg)==0xabc000+i
 print('PASS Windows unwind: personalized helper, relocated registration table, stack, return address, all eight nonvolatile registers')
finally:nt.RtlDeleteFunctionTable(base+0xe000);k.VirtualFree(base,0,0x8000)
