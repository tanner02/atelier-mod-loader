import json,pathlib,sys,struct
from unicorn import Uc,UC_ARCH_X86,UC_MODE_64,UC_HOOK_CODE
from unicorn.x86_const import *
ROOT=pathlib.Path(__file__).resolve().parent
info=json.loads((ROOT/'outfit-code.json').read_text()); rows=info['catalog']
B=0x180000000;NEW=0x6710000; COUNT=0
EXPORT=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else None
PAYLOAD=None;LAYOUT=None
def test(delta,index,mode,owned=True,equipped_valid=True,marker=True,missing=None):
 global COUNT
 u=Uc(UC_ARCH_X86,UC_MODE_64);u.mem_map(B,0x6800000);p=B+NEW+delta
 if p>=B+0x6800000:u.mem_map(p,0x6000)
 u.mem_map(0x70000000,0x10000);u.mem_map(0x71000000,0x10000)
 def q(a,v):u.mem_write(a,struct.pack('<Q',v))
 def d(a,v):u.mem_write(a,struct.pack('<I',v))
 code=bytearray.fromhex(info['code']) if PAYLOAD is None else bytearray(PAYLOAD[0x4000:0x4000+len(bytes.fromhex(info['code']))])
 assert code==bytes.fromhex(info['code']), 'C# exported helper differs from generated code'
 fixes=info['fixups'] if LAYOUT is None else [x-0x4000 for x in LAYOUT['external_rel32_fixups'] if 0x4000<=x<0x5000]
 assert fixes==info['fixups']
 for at in fixes:struct.pack_into('<i',code,at,struct.unpack_from('<i',code,at)[0]-delta)
 u.mem_write(p+0x4000,bytes(code));q(B+0x5d20d80,0x71000100)
 manager,user,characters,character,costume=0x71000200,0x71000300,0x71000500,0x71000600,0x71000700
 q(manager+0x40,0 if missing=='user' else user);q(user+0x40,0 if missing=='list' else characters);q(user+0xd0,0 if missing=='costume' else costume)
 u.mem_write(user+0x88,bytes([1 if index==5 else 0,index if index<256 else 255,0xa7 if marker else 0]))
 current=index if marker else (5 if index==5 else 0)
 variants0=[r for r in rows if r['model']=='P_BM_HEROINE' or r['model'].startswith('P_BM_HEROINE_')]
 variants5=[r for r in rows if r['model']=='P_BM_HERO' or r['model'].startswith('P_BM_HERO_')]
 for i,r in enumerate(variants0+variants5):q(p+0x5300+i*8,r['model_id'])
 variants=variants5 if current==5 else variants0;fallback=variants[0]['model_id'];chosen=variants[3];equipped=variants[4]['model_id'] if equipped_valid else 123
 q(character+0x60,equipped)
 if current<29:d(p+0x5000+current*24,mode);d(p+0x5004+current*24,chosen['costume_id']);q(p+0x5008+current*24,chosen['model_id'])
 for a in [B+0x33090a0,B+0x1e033e0,B+0x18ddd10,p+0xb00]:u.mem_write(a,b'\xc3')
 q(0x70008008,B+0x500);u.reg_write(UC_X86_REG_RSP,0x70008008)
 regs=[UC_X86_REG_RBP,UC_X86_REG_RBX,UC_X86_REG_R12,UC_X86_REG_R13,UC_X86_REG_R14,UC_X86_REG_R15,UC_X86_REG_RSI,UC_X86_REG_RDI]
 saved={r:0x12345000+r for r in regs}
 for r,v in saved.items():u.reg_write(r,v)
 calls=[]
 def hook(u,address,size,data):
  if address==B+0x500:u.emu_stop();return
  if address==p+0xb00:u.reg_write(UC_X86_REG_RAX,fallback);return
  if address==B+0x33090a0:u.reg_write(UC_X86_REG_RAX,0 if missing=='manager' else manager);return
  if address==B+0x1e033e0:
   assert u.reg_read(UC_X86_REG_RCX)==costume
   assert u.reg_read(UC_X86_REG_EDX)==chosen['costume_id'];calls.append('owned');u.reg_write(UC_X86_REG_RAX,int(owned));return
  if address==B+0x18ddd10:
   assert u.reg_read(UC_X86_REG_RCX)==characters
   assert u.reg_read(UC_X86_REG_EDX)==current;calls.append('equipped');u.reg_write(UC_X86_REG_RAX,0 if missing=='character' else character);return
 u.hook_add(UC_HOOK_CODE,hook);u.emu_start(p+0x4000,B+0x501,count=2000)
 expected=fallback
 if current in [0,5] and missing not in ['manager','user']:
  if mode==1 and equipped_valid and missing not in ['list','character']:expected=equipped
  if mode==2 and owned and missing!='costume':expected=chosen['model_id']
 assert u.reg_read(UC_X86_REG_RAX)==expected,(delta,index,mode,owned,equipped_valid,marker,missing,hex(u.reg_read(UC_X86_REG_RAX)),hex(expected))
 assert u.reg_read(UC_X86_REG_RSP)==0x70008010
 for r,v in saved.items():assert u.reg_read(r)==v
 COUNT+=1
for B in [0,0x180000000]:
 for variant in (['outfit','outfit-equipment'] if EXPORT else ['generated']):
  if EXPORT:
   PAYLOAD=(EXPORT/(variant+'.bin')).read_bytes();LAYOUT=json.loads((EXPORT/(variant+'.json')).read_text());assert len(PAYLOAD)==0x6000 and LAYOUT['new_rva']==NEW
  for delta in [0,0x40000000,0x10000]:
   for index in [0,5,1,7,28,29,255]:
    for mode in [0,1,2,3]:
     for owned in [False,True]:
      for equipped_valid in [False,True]:test(delta,index,mode,owned,equipped_valid)
   for index in [0,5]:
    for mode in [0,1,2]:
     for missing in ['manager','user','list','character','costume']:test(delta,index,mode,missing=missing)
     test(delta,index,mode,marker=False)
print('PASS',COUNT,'outfit helper cases: ownership, equipped model whitelist, missing data, ASLR, stack and nonvolatile registers')
