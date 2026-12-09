"""Run the equipment assertions against the actual combined outfit+rod fixture.

Usage: python test_outfits_combined.py <self-test export dir> [ASLR base] [allocation delta]
The managed self-test exports all 29 character rod preferences plus a Slade outfit.
This reuses the same field/battle, grip, query, volatile-clobber, and ABI assertions
as test_options.py rather than maintaining a second implementation of them.
"""
import pathlib

path=pathlib.Path(__file__).with_name('test_options.py')
source=path.read_text()
changes={
 "for mode in ['rod','none','grip']:":"for mode in ['rod']:",
 "(mode+'.bin')":"('outfit-equipment.bin')",
 "(mode+'.json')":"('outfit-equipment.json')",
 "u.mem_map(LOCATION,0x4000)":"u.mem_map(LOCATION,(len(payload)+4095)&~4095)",
}
for before,after in changes.items():
 assert before in source, 'Equipment test changed; review combined-fixture adapter: '+before
 source=source.replace(before,after)
exec(compile(source,str(path),'exec'),{'__file__':str(path),'__name__':'__main__'})
