import ctypes as C,json,pathlib,struct,sys
k=C.WinDLL('kernel32');nt=C.WinDLL('ntdll');k.VirtualAlloc.restype=C.c_void_p;k.VirtualAlloc.argtypes=[C.c_void_p,C.c_size_t,C.c_uint,C.c_uint]
base=k.VirtualAlloc(None,0x8000,0x3000,0x40);assert base
info=json.loads((pathlib.Path(__file__).resolve().parent/'outfit-code.json').read_text());code=bytes.fromhex(info['code'])
if len(sys.argv)>1:
 root=pathlib.Path(sys.argv[1]);blob=(root/'outfit-equipment.bin').read_bytes();layout=json.loads((root/'outfit-equipment.json').read_text());assert blob[0x4000:0x4000+len(code)]==code;C.memmove(base,blob,len(blob));records=b''.join(struct.pack('<III',*r) for r in layout['runtime_functions_relative']);count=len(records)//12
else:
 C.memmove(base+0x4000,code,len(code));unwind=bytes.fromhex('01110800110111000af008e006d004c002300150');C.memmove(base+0x1ff0,unwind,len(unwind));records=struct.pack('<III',0x4000,0x4000+len(code),0x1ff0);count=1
C.memmove(base+0x6000,records,len(records))
nt.RtlAddFunctionTable.argtypes=[C.c_void_p,C.c_uint,C.c_ulonglong];assert nt.RtlAddFunctionTable(base+0x6000,count,base)
nt.RtlDeleteFunctionTable.argtypes=[C.c_void_p]
nt.RtlLookupFunctionEntry.argtypes=[C.c_ulonglong,C.POINTER(C.c_ulonglong),C.c_void_p];nt.RtlLookupFunctionEntry.restype=C.c_void_p
nt.RtlVirtualUnwind.argtypes=[C.c_uint,C.c_ulonglong,C.c_ulonglong,C.c_void_p,C.c_void_p,C.POINTER(C.c_ulonglong),C.POINTER(C.c_ulonglong),C.c_void_p]
def w(addr,val):C.memmove(addr,struct.pack('<Q',val),8)
def q(addr):return struct.unpack('<Q',C.string_at(addr,8))[0]
stack=C.create_string_buffer(4096);ctx=C.create_string_buffer(1232);initial=C.addressof(stack)+2048;pc=base+0x4020;image=C.c_ulonglong();entry=nt.RtlLookupFunctionEntry(pc,C.byref(image),None);assert entry and image.value==base
w(initial,0x123456789);sp=initial
registers=[0xa0,0x90,0xd8,0xe0,0xe8,0xf0]
for i,reg in enumerate(registers):sp-=8;w(sp,0xabc000+i)
sp-=0x88;w(C.addressof(ctx)+0x98,sp);w(C.addressof(ctx)+0xf8,pc);hd=C.c_ulonglong();ef=C.c_ulonglong();nt.RtlVirtualUnwind(0,base,pc,entry,ctx,C.byref(hd),C.byref(ef),None)
assert q(C.addressof(ctx)+0x98)==initial+8 and q(C.addressof(ctx)+0xf8)==0x123456789
for i,reg in enumerate(registers):assert q(C.addressof(ctx)+reg)==0xabc000+i,(hex(reg),hex(q(C.addressof(ctx)+reg)))
assert nt.RtlDeleteFunctionTable(base+0x6000)
print('PASS Windows RtlLookupFunctionEntry / RtlVirtualUnwind: outfit helper restores stack, return address, six saved nonvolatile registers')
