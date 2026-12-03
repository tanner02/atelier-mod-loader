#include "winmini.h"
API HANDLE CreateFileW(const WCHAR *,DWORD,DWORD,void *,DWORD,DWORD,HANDLE);
API BOOL ReadFile(HANDLE,void *,DWORD,DWORD *,void *);
API BOOL WriteFile(HANDLE,const void *,DWORD,DWORD *,void *);
API void Sleep(DWORD);
API DWORD GetFileVersionInfoSizeW(const WCHAR *,DWORD *);
API BOOL GetFileVersionInfoW(const WCHAR *,DWORD,DWORD,void *);
API BOOL VerQueryValueW(const void *,const WCHAR *,void **,unsigned int *);
API BOOL GetFileAttributesExW(const WCHAR *,DWORD,void *);
API HANDLE CreateFileMappingW(HANDLE,void *,DWORD,DWORD,DWORD,const WCHAR *);
API void *MapViewOfFile(HANDLE,DWORD,DWORD,DWORD,SIZE_T);
API BOOL UnmapViewOfFile(const void *);
API BOOL GetOverlappedResult(HANDLE,void *,DWORD *,BOOL);
static BYTE info[65536];
static BYTE reference[128];
static void check_data(HANDLE file,DWORD expected){BYTE data[128];DWORD count=0;if(!ReadFile(file,data,sizeof(data),&count,0)||count!=expected)ExitProcess(10);for(DWORD i=0;i<count;i++)if(data[i]!=reference[i])ExitProcess(11);CloseHandle(file);}
void main_entry(void) {
 DWORD ignored=0, size=GetFileVersionInfoSizeW(L"C:\\Windows\\System32\\kernel32.dll",&ignored);
 if(!size || size>sizeof(info) || !GetFileVersionInfoW(L"C:\\Windows\\System32\\kernel32.dll",0,size,info)) ExitProcess(3);
 void *value=0; unsigned int length=0;
 if(!VerQueryValueW(info,L"\\",&value,&length) || length<4 || *(DWORD*)value!=0xfeef04bd) ExitProcess(4);
 BYTE data[128]; DWORD count=0;
 HANDLE asset=CreateFileW(L"AtelierReslerianaRW_Data\\StreamingAssets\\test.txt",0x80000000,1,0,3,0,0);
 if(asset==(HANDLE)-1 || !ReadFile(asset,data,sizeof(data),&count,0)) ExitProcess(5);
 for(DWORD i=0;i<count;i++)reference[i]=data[i];
 DWORD attributes[9];if(!GetFileAttributesExW(L"AtelierReslerianaRW_Data\\StreamingAssets\\test.txt",0,attributes)||attributes[7]||attributes[8]!=count)ExitProcess(12);
 HANDLE mapping=CreateFileMappingW(asset,0,2,0,0,0);if(!mapping)ExitProcess(13);
 BYTE *mapped=MapViewOfFile(mapping,4,0,0,0);if(!mapped)ExitProcess(14);for(DWORD i=0;i<count;i++)if(mapped[i]!=data[i])ExitProcess(15);UnmapViewOfFile(mapped);CloseHandle(mapping);
 CloseHandle(asset);
 HANDLE upper=CreateFileW(L"ATELIERRESLERIANARW_DATA\\STREAMINGASSETS\\TEST.TXT",0x80000000,1,0,3,0,0);if(upper==(HANDLE)-1)ExitProcess(16);check_data(upper,count);
 HANDLE directory=CreateFileW(L"AtelierReslerianaRW_Data\\StreamingAssets",1,7,0,3,0x02000000,0);if(directory==(HANDLE)-1)ExitProcess(17);
 typedef struct {WORD Length,MaximumLength;WCHAR *Buffer;} USTRING;
 typedef struct {DWORD Length;HANDLE RootDirectory;USTRING *ObjectName;DWORD Attributes;void *security,*quality;} ATTR;
 USTRING name={16,18,L"test.txt"};ATTR object={sizeof(ATTR),directory,&name,0x40,0,0};long long status[2];HANDLE relative;
 long (*ntopen)(HANDLE*,DWORD,ATTR*,void*,DWORD,DWORD)=GetProcAddress(GetModuleHandleW(L"ntdll.dll"),"NtOpenFile");
 if(!ntopen||ntopen(&relative,0x80100000,&object,status,1,0x20)<0)ExitProcess(18);check_data(relative,count);CloseHandle(directory);
 typedef struct {SIZE_T internal,high;DWORD low_offset,high_offset;HANDLE event;} OVERLAP;
 OVERLAP ov={0};ov.event=CreateEventW(0,1,0,0);
 HANDLE async=CreateFileW(L"AtelierReslerianaRW_Data\\StreamingAssets\\test.txt",0x80000000,1,0,3,0x40000000,0);if(async==(HANDLE)-1)ExitProcess(19);
 BYTE async_data[128];DWORD async_count=0;ReadFile(async,async_data,sizeof(async_data),0,&ov);if(!GetOverlappedResult(async,&ov,&async_count,1)||async_count!=count)ExitProcess(20);for(DWORD i=0;i<count;i++)if(async_data[i]!=data[i])ExitProcess(21);CloseHandle(async);CloseHandle(ov.event);
 BOOL extra=GetFileAttributesExW(L"AtelierReslerianaRW_Data\\StreamingAssets\\only-in-mod.txt",0,attributes);WCHAR expected[8];
 if(GetEnvironmentVariableW(L"ATELIER_REDIRECT_EXPECT_EXTRA",expected,8)&&!extra)ExitProcess(22);
 if(extra){BYTE content[32];DWORD length=0;HANDLE file=CreateFileW(L"AtelierReslerianaRW_Data\\StreamingAssets\\only-in-mod.txt",0x80000000,1,0,3,0,0);if(file==(HANDLE)-1||!ReadFile(file,content,32,&length,0)||length!=12)ExitProcess(23);const char *correct="overlay-only";for(DWORD i=0;i<length;i++)if(content[i]!=(BYTE)correct[i])ExitProcess(24);CloseHandle(file);}
 HANDLE observed=CreateFileW(L"fixture-observed.txt",0x40000000,1,0,2,0,0);
 if(observed==(HANDLE)-1 || !WriteFile(observed,data,count,&ignored,0)) ExitProcess(6);
 CloseHandle(observed); Sleep(2500); ExitProcess(0);
}
