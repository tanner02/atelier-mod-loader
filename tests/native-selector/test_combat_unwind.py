import ctypes as C,json,pathlib,struct
k=C.WinDLL('kernel32');nt=C.WinDLL('ntdll');k.VirtualAlloc.restype=C.c_void_p;k.VirtualAlloc.argtypes=[C.c_void_p,C.c_size_t,C.c_uint,C.c_uint];k.VirtualFree.argtypes=[C.c_void_p,C.c_size_t,C.c_uint]
base=k.VirtualAlloc(None,0x10000,0x3000,0x40);assert base
info=json.loads((pathlib.Path(__file__).resolve().parent/'combat-code.json').read_text());load=bytes.fromhex(info['load']);weapon=bytes.fromhex(info['weapon']);prewarm=bytes.fromhex(info['prewarm'])
C.memmove(base+0x7000,load,len(load));C.memmove(base+0x7400,weapon,len(weapon));C.memmove(base+0x8000,prewarm,len(prewarm));C.memmove(base+0x7e00,bytes.fromhex(info['leaf_unwind']),4);C.memmove(base+0x7e10,bytes.fromhex(info['load_unwind']),20);C.memmove(base+0x8f00,bytes.fromhex(info['prewarm_unwind']),20)
records=struct.pack('<9I',0x7000,0x7000+len(load),0x7e10,0x7400,0x7400+len(weapon),0x7e00,0x8000,0x8000+len(prewarm),0x8f00);C.memmove(base+0xe000,records,len(records))
nt.RtlAddFunctionTable.argtypes=[C.c_void_p,C.c_uint,C.c_ulonglong];assert nt.RtlAddFunctionTable(base+0xe000,3,base)
nt.RtlDeleteFunctionTable.argtypes=[C.c_void_p]
nt.RtlLookupFunctionEntry.argtypes=[C.c_ulonglong,C.POINTER(C.c_ulonglong),C.c_void_p];nt.RtlLookupFunctionEntry.restype=C.c_void_p
nt.RtlVirtualUnwind.argtypes=[C.c_uint,C.c_ulonglong,C.c_ulonglong,C.c_void_p,C.c_void_p,C.POINTER(C.c_ulonglong),C.POINTER(C.c_ulonglong),C.c_void_p]
def w(addr,val):C.memmove(addr,struct.pack('<Q',val),8)
def q(addr):return struct.unpack('<Q',C.string_at(addr,8))[0]
registers=[0x90,0xa0,0xa8,0xb0,0xd8,0xe0,0xe8,0xf0];saved=[0xa0,0x90,0xd8,0xe0,0xe8,0xf0];count=0
try:
 for begin,code,frame in [(0x7000,load,0x88),(0x7400,weapon,0),(0x8000,prewarm,0xc8)]:
  offsets=[0,5,len(code)//2,len(code)-5,len(code)-1] if frame==0 else [0,1,2,4,6,8,10,17,25,100,len(code)-5 if begin==0x7000 else len(code)-1]
  for offset in offsets:
   stack=C.create_string_buffer(4096);ctx=C.create_string_buffer(1232);initial=C.addressof(stack)+2048;pc=base+begin+offset;image=C.c_ulonglong();entry=nt.RtlLookupFunctionEntry(pc,C.byref(image),None);assert entry and image.value==base
   w(initial,0x123456789);w(C.addressof(ctx)+0xf8,pc)
   for i,reg in enumerate(registers):w(C.addressof(ctx)+reg,0xabc000+i)
   sp=initial
   if frame and offset<len(code)-8:
    completed=sum(offset>=end for end in [1,2,4,6,8,10])
    for reg in saved[:completed]:sp-=8;w(sp,0xabc000+registers.index(reg));w(C.addressof(ctx)+reg,0xdead000+registers.index(reg))
    if offset>=17:sp-=frame
   w(C.addressof(ctx)+0x98,sp)
   hd=C.c_ulonglong();ef=C.c_ulonglong();nt.RtlVirtualUnwind(0,base,pc,entry,ctx,C.byref(hd),C.byref(ef),None)
   assert q(C.addressof(ctx)+0x98)==initial+8 and q(C.addressof(ctx)+0xf8)==0x123456789,(hex(begin),offset)
   for i,reg in enumerate(registers):assert q(C.addressof(ctx)+reg)==0xabc000+i,(hex(begin),offset,hex(reg))
   count+=1
 print('PASS',count,'Windows RtlLookupFunctionEntry/RtlVirtualUnwind combat prologue, frame and epilogue cases: return, stack and all nonvolatile GPRs')
finally:
 assert nt.RtlDeleteFunctionTable(base+0xe000);assert k.VirtualFree(base,0,0x8000)
