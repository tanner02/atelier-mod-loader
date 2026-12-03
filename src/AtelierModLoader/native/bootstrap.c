// x64 VERSION proxy: only a one-shot entry-point redirect is installed in DllMain.
// All process creation, waiting, and managed work happen after DLL initialization.
#include "winmini.h"
#include "redirection.h"
void *memcpy(void *target, const void *source, SIZE_T length) {
 volatile BYTE *to=(volatile BYTE*)target; const volatile BYTE *from=(const volatile BYTE*)source;
 for(SIZE_T i=0;i<length;i++) to[i]=from[i]; return target;
}
static BYTE saved[14];
static BYTE *entry;
static WCHAR worker[32768], folder[32768], command[32768];
static void copy(WCHAR *to, const WCHAR *from) { while ((*to++ = *from++) != 0) {} }
static unsigned int len(const WCHAR *s) { unsigned int n=0; while(s[n]) n++; return n; }
static void append(WCHAR *s, const WCHAR *v) { copy(s+len(s),v); }
static void number(WCHAR *s, DWORD value) {
 WCHAR b[16]; unsigned int i=0; do { b[i++]=L'0'+value%10; value/=10; } while(value);
 unsigned int at=len(s); while(i) s[at++]=b[--i]; s[at]=0;
}
static void failure(void) {
 MessageBoxW(0,L"Mod redirection could not start. Original assets were not replaced by mod files. Open Atelier Mod Loader and check View log.",L"Atelier Mod Loader",0x10);
 ExitProcess(1);
}
static void startup(void) {
 WCHAR base[128]=L"Local\\AtelierLoader-";
 number(base,GetCurrentProcessId()); append(base,L"-"); number(base,GetTickCount());
 WCHAR ready[144], failed[144]; copy(ready,base); append(ready,L"-ready"); copy(failed,base); append(failed,L"-failed");
 HANDLE handles[3];
 handles[0]=CreateEventW(0,1,0,ready); handles[1]=CreateEventW(0,1,0,failed);
 if (!handles[0] || !handles[1]) failure();
 copy(command,L"\""); append(command,worker); append(command,L"\" --startup "); number(command,GetCurrentProcessId()); append(command,L" \""); append(command,base); append(command,L"\"");
 STARTUPINFO si={0}; PROCESSINFO pi={0}; si.cb=sizeof(si);
 if(!CreateProcessW(worker,command,0,0,0,0x08000000,0,folder,&si,&pi)) failure();
 handles[2]=pi.process; CloseHandle(pi.thread);
 DWORD result=WaitForMultipleObjects(3,handles,0,600000);
 for(unsigned int i=0;i<3;i++) CloseHandle(handles[i]);
 if(result!=0) failure();
}
static void entry_wrapper(void) {
 DWORD old;
 // Restore the entry bytes before managed work; the module is never patched on disk.
 if(!VirtualProtect(entry,14,0x40,&old)) failure();
 for(unsigned int i=0;i<14;i++) entry[i]=saved[i];
 FlushInstructionCache(GetCurrentProcess(),entry,14); VirtualProtect(entry,14,old,&old);
 startup();
 if(!initialize_redirection(folder))failure();
 ((void (*)(void))entry)();
}
void *resolve_version(unsigned int index);
extern const char *version_names[];
static HMODULE real_version;
void *resolve_version(unsigned int index) {
 // Absolute System32 search; never resolve the proxy recursively.
 if(!real_version) {
  WCHAR system[300]; DWORD count=GetSystemDirectoryW(system,260);
  if(!count || count>=260) ExitProcess(2);
  append(system,L"\\version.dll"); real_version=LoadLibraryExW(system,0,0x00000800);
 }
 void *address=real_version ? GetProcAddress(real_version,version_names[index]) : 0;
 if(!address) ExitProcess(2);
 return address;
}
BOOL DllMain(HMODULE self, DWORD reason, void *reserved) {
 if(reason!=1) return 1;
 DisableThreadLibraryCalls(self);
 WCHAR skip[8]; if(GetEnvironmentVariableW(L"ATELIER_LOADER_MANAGED",skip,8)==1 && skip[0]==L'1') return 1;
 DWORD count=GetModuleFileNameW(0,folder,32768); if(!count || count>32000) return 0;
 // Other executables beside the game may also load VERSION; never hook them.
 unsigned int cut=count; while(cut && folder[cut-1]!=L'\\') cut--;
 const WCHAR *name=L"AtelierReslerianaRW.exe"; unsigned int j=0;
 while(name[j]) {
  WCHAR actual=folder[cut+j], expected=name[j];
  if(actual>=L'A' && actual<=L'Z') actual+=32;
  if(expected>=L'A' && expected<=L'Z') expected+=32;
  if(actual!=expected) break; j++;
 }
 if(name[j] || folder[cut+j]) return 1;
 folder[cut]=0; copy(worker,folder); append(worker,L".atelier-loader\\AtelierModLoader.exe");
 BYTE *image=(BYTE*)GetModuleHandleW(0);
 DWORD pe=*(DWORD*)(image+0x3c);
 if(*(DWORD*)(image+pe)!=0x4550 || *(WORD*)(image+pe+24)!=0x20b) return 0;
 entry=image+*(DWORD*)(image+pe+24+16);
 DWORD old; if(!VirtualProtect(entry,14,0x40,&old)) return 0;
 for(unsigned int i=0;i<14;i++) saved[i]=entry[i];
 // RIP-relative indirect jump preserves the entire entry register state.
 entry[0]=0xff; entry[1]=0x25; for(unsigned int i=2;i<6;i++) entry[i]=0;
 *(void**)(entry+6)=(void*)entry_wrapper;
 FlushInstructionCache(GetCurrentProcess(),entry,14); VirtualProtect(entry,14,old,&old);
 return 1;
}
