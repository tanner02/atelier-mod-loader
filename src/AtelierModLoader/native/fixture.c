#include "winmini.h"
API HANDLE CreateFileW(const WCHAR *,DWORD,DWORD,void *,DWORD,DWORD,HANDLE);
API BOOL ReadFile(HANDLE,void *,DWORD,DWORD *,void *);
API BOOL WriteFile(HANDLE,const void *,DWORD,DWORD *,void *);
API void Sleep(DWORD);
API DWORD GetFileVersionInfoSizeW(const WCHAR *,DWORD *);
API BOOL GetFileVersionInfoW(const WCHAR *,DWORD,DWORD,void *);
API BOOL VerQueryValueW(const void *,const WCHAR *,void **,unsigned int *);
static BYTE info[65536];
void main_entry(void) {
 DWORD ignored=0, size=GetFileVersionInfoSizeW(L"C:\\Windows\\System32\\kernel32.dll",&ignored);
 if(!size || size>sizeof(info) || !GetFileVersionInfoW(L"C:\\Windows\\System32\\kernel32.dll",0,size,info)) ExitProcess(3);
 void *value=0; unsigned int length=0;
 if(!VerQueryValueW(info,L"\\",&value,&length) || length<4 || *(DWORD*)value!=0xfeef04bd) ExitProcess(4);
 BYTE data[128]; DWORD count=0;
 HANDLE asset=CreateFileW(L"AtelierReslerianaRW_Data\\StreamingAssets\\test.txt",0x80000000,1,0,3,0,0);
 if(asset==(HANDLE)-1 || !ReadFile(asset,data,sizeof(data),&count,0)) ExitProcess(5);
 CloseHandle(asset);
 HANDLE observed=CreateFileW(L"fixture-observed.txt",0x40000000,1,0,2,0,0);
 if(observed==(HANDLE)-1 || !WriteFile(observed,data,count,&ignored,0)) ExitProcess(6);
 CloseHandle(observed); Sleep(2500); ExitProcess(0);
}
