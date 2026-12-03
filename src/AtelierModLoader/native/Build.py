"""Build the small x64 bootstrap using WSL clang/lld; no Windows SDK or CRT."""
from pathlib import Path
import subprocess
p=Path(__file__).resolve().parent
names='GetFileVersionInfoA GetFileVersionInfoByHandle GetFileVersionInfoExA GetFileVersionInfoExW GetFileVersionInfoSizeA GetFileVersionInfoSizeExA GetFileVersionInfoSizeExW GetFileVersionInfoSizeW GetFileVersionInfoW VerFindFileA VerFindFileW VerInstallFileA VerInstallFileW VerLanguageNameA VerLanguageNameW VerQueryValueA VerQueryValueW'.split()
(p/'version.def').write_text('LIBRARY version\nEXPORTS\n'+''.join(f' {n}=proxy_{i} @{i+1}\n' for i,n in enumerate(names)))
(p/'names.c').write_text('const char *version_names[] = {'+','.join('"'+n+'"' for n in names)+'};\n')
# Version APIs use integer/pointer parameters. Preserve volatile argument registers
# and original stack arguments across lazy resolution, then tail-jump to Windows.
assembly='.text\n'
for i in range(len(names)):
    assembly+=f'''.globl proxy_{i}
.def proxy_{i}; .scl 2; .type 32; .endef
.seh_proc proxy_{i}
proxy_{i}:
 subq $72, %rsp
 .seh_stackalloc 72
 .seh_endprologue
 movq %rcx, 32(%rsp)
 movq %rdx, 40(%rsp)
 movq %r8, 48(%rsp)
 movq %r9, 56(%rsp)
 movl ${i}, %ecx
 call resolve_version
 movq 32(%rsp), %rcx
 movq 40(%rsp), %rdx
 movq 48(%rsp), %r8
 movq 56(%rsp), %r9
 addq $72, %rsp
 jmp *%rax
 .seh_endproc
'''
(p/'exports.s').write_text(assembly)
kernel='GetModuleHandleW GetModuleFileNameW GetSystemDirectoryW GetCurrentProcessId GetTickCount GetEnvironmentVariableW GetCurrentProcess VirtualProtect FlushInstructionCache DisableThreadLibraryCalls CreateEventW WaitForMultipleObjects CloseHandle ExitProcess LoadLibraryExW GetProcAddress CreateProcessW CreateFileW ReadFile WriteFile Sleep VirtualAlloc VirtualFree GetFileSizeEx GetFileAttributesExW CreateFileMappingW MapViewOfFile UnmapViewOfFile GetOverlappedResult'.split()
for dll,functions in [('kernel32',kernel),('user32',['MessageBoxW'])]:
    (p/(dll+'.def')).write_text('LIBRARY '+dll+'.dll\nEXPORTS\n'+'\n'.join(functions)+'\n')
path='/mnt/'+str(p)[0].lower()+str(p)[2:].replace('\\','/')
script=f'''set -eu
cd '{path}'
llvm-dlltool-21 -m i386:x86-64 -d kernel32.def -l kernel32.lib
llvm-dlltool-21 -m i386:x86-64 -d user32.def -l user32.lib
clang --target=x86_64-pc-windows-msvc -fshort-wchar -O2 -fno-stack-protector -ffreestanding -c bootstrap.c redirection.c names.c exports.s
lld-link /dll /entry:DllMain /nodefaultlib /machine:x64 /dynamicbase /nxcompat /out:version.dll /def:version.def bootstrap.o redirection.o names.o exports.o kernel32.lib user32.lib
clang --target=x86_64-pc-windows-msvc -fshort-wchar -O2 -fno-stack-protector -ffreestanding -c fixture.c
lld-link /entry:main_entry /subsystem:windows /nodefaultlib /machine:x64 /dynamicbase /nxcompat /out:LoaderNativeFixture.exe fixture.o kernel32.lib version.lib
'''
subprocess.run(['wsl','-e','sh','-c',script],check=True)
print(p/'version.dll')
