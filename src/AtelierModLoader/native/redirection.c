// Read-only process-local file overlay. Maps only exact validated asset paths.
#include "winmini.h"
typedef long NTSTATUS;
typedef struct {WORD Length,MaximumLength;WCHAR *Buffer;} USTRING;
typedef struct {DWORD Length;HANDLE RootDirectory;USTRING *ObjectName;DWORD Attributes;void *SecurityDescriptor,*SecurityQualityOfService;} ATTR;
typedef struct {USTRING original,replacement;DWORD hash;volatile long open_logged,query_logged;} MAPENTRY;
typedef NTSTATUS (*CREATE)(HANDLE *,DWORD,ATTR *,void *,void *,DWORD,DWORD,DWORD,DWORD,void *,DWORD);
typedef NTSTATUS (*OPEN)(HANDLE *,DWORD,ATTR *,void *,DWORD,DWORD);
typedef NTSTATUS (*QUERY)(ATTR *,void *);
typedef NTSTATUS (*QUERYNAME)(ATTR *,void *,void *,DWORD,DWORD);
typedef NTSTATUS (*QUERYOBJECT)(HANDLE,DWORD,void *,DWORD,DWORD *);
typedef NTSTATUS (*HASH)(USTRING *,BYTE,DWORD,DWORD *);
typedef BYTE (*EQUAL)(USTRING *,USTRING *,BYTE);
static CREATE real_create;
static OPEN real_open;
static QUERY real_basic,real_full;
static QUERYNAME real_by_name;
static QUERYOBJECT query_object;
static HASH hash_string;
static EQUAL equal_string;
static MAPENTRY *entries;
static DWORD *index_table,index_mask,count;
static HANDLE trace;
static WCHAR scratch[32768];
static unsigned int length(const WCHAR *s){unsigned int n=0;while(s[n])n++;return n;}
static void copy(WCHAR *d,const WCHAR *s){while((*d++=*s++)!=0){}}
static void append(WCHAR *d,const WCHAR *s){copy(d+length(d),s);}
static void number(WCHAR *d,DWORD v){WCHAR b[16];unsigned int n=0,at=length(d);do{b[n++]=L'0'+v%10;v/=10;}while(v);while(n)d[at++]=b[--n];d[at]=0;}
static void write_trace(MAPENTRY *entry,BOOL query,BOOL failed){
 if(!trace||trace==(HANDLE)-1)return;
 volatile long *logged=query?&entry->query_logged:&entry->open_logged;
 if(__sync_lock_test_and_set(logged,1))return;
 const WCHAR *prefix=failed?L"FAIL ":query?L"STAT ":L"OPEN ";
 DWORD prefix_bytes=length(prefix)*2,bytes=prefix_bytes+entry->original.Length+4,written;
 WCHAR *line=VirtualAlloc(0,bytes,0x3000,4);if(!line)return;
 for(DWORD i=0;i<prefix_bytes/2;i++)line[i]=prefix[i];
 for(DWORD i=0;i<entry->original.Length/2;i++)line[prefix_bytes/2+i]=entry->original.Buffer[i];
 line[(bytes-4)/2]=13;line[(bytes-2)/2]=10;
 WriteFile(trace,line,bytes,&written,0);VirtualFree(line,0,0x8000);
}
static MAPENTRY *lookup(USTRING *name){
 DWORD hash;if(!name||!name->Buffer||hash_string(name,1,0,&hash)<0)return 0;
 DWORD slot=hash&index_mask;
 for(DWORD tries=0;tries<=index_mask;tries++,slot=(slot+1)&index_mask){
  DWORD value=index_table[slot];if(!value)return 0;MAPENTRY *entry=entries+value-1;
  if(entry->hash==hash&&equal_string(name,&entry->original,1))return entry;
 }
 return 0;
}
static MAPENTRY *resolve(ATTR *attributes){
 if(!attributes||!attributes->ObjectName||!attributes->ObjectName->Buffer||!attributes->ObjectName->Length||(attributes->ObjectName->Length&1))return 0;
 USTRING *name=attributes->ObjectName;
 if(!attributes->RootDirectory||name->Buffer[0]==L'\\')return lookup(name);
 // Relative NT opens use a directory handle, not the current working directory.
 // NtQueryObject obtains that handle's physical path without opening any file.
 BYTE *memory=VirtualAlloc(0,0x20000,0x3000,4);if(!memory)return 0;
 DWORD returned;MAPENTRY *result=0;
 if(query_object(attributes->RootDirectory,1,memory,0x10000,&returned)>=0){
  USTRING *root=(USTRING*)memory;
  DWORD bytes=root->Length+2+name->Length;
  if(bytes<65534){
   WCHAR *full=(WCHAR*)(memory+0x10000);
   for(DWORD i=0;i<root->Length/2;i++)full[i]=root->Buffer[i];
   full[root->Length/2]=L'\\';
   for(DWORD i=0;i<name->Length/2;i++)full[root->Length/2+1+i]=name->Buffer[i];
   USTRING combined={(WORD)bytes,(WORD)bytes,full};result=lookup(&combined);
  }
 }
 VirtualFree(memory,0,0x8000);return result;
}
static ATTR redirect(ATTR *original,MAPENTRY *entry){ATTR value=*original;value.RootDirectory=0;value.ObjectName=&entry->replacement;return value;}
static BOOL writable(DWORD access){return (access&(0x40000000u|0x10000000u|0x00010000u|0x00040000u|0x00080000u|2u|4u|16u|256u))!=0;}
static NTSTATUS hook_create(HANDLE *file,DWORD access,ATTR *attributes,void *status,void *allocation,DWORD flags,DWORD share,DWORD disposition,DWORD options,void *ea,DWORD ea_length){
 MAPENTRY *entry=resolve(attributes);
 if(!entry)return real_create(file,access,attributes,status,allocation,flags,share,disposition,options,ea,ea_length);
 if(writable(access)||disposition!=1){write_trace(entry,0,1);return (NTSTATUS)0xc0000022;}
 ATTR mapped=redirect(attributes,entry);NTSTATUS result=real_create(file,access,&mapped,status,allocation,flags,share,disposition,options,ea,ea_length);write_trace(entry,0,result<0);return result;
}
static NTSTATUS hook_open(HANDLE *file,DWORD access,ATTR *attributes,void *status,DWORD share,DWORD options){
 MAPENTRY *entry=resolve(attributes);if(!entry)return real_open(file,access,attributes,status,share,options);
 if(writable(access)){write_trace(entry,0,1);return (NTSTATUS)0xc0000022;}
 ATTR mapped=redirect(attributes,entry);NTSTATUS result=real_open(file,access,&mapped,status,share,options);write_trace(entry,0,result<0);return result;
}
static NTSTATUS hook_basic(ATTR *attributes,void *info){MAPENTRY *entry=resolve(attributes);if(!entry)return real_basic(attributes,info);ATTR mapped=redirect(attributes,entry);NTSTATUS result=real_basic(&mapped,info);write_trace(entry,1,result<0);return result;}
static NTSTATUS hook_full(ATTR *attributes,void *info){MAPENTRY *entry=resolve(attributes);if(!entry)return real_full(attributes,info);ATTR mapped=redirect(attributes,entry);NTSTATUS result=real_full(&mapped,info);write_trace(entry,1,result<0);return result;}
static NTSTATUS hook_by_name(ATTR *attributes,void *status,void *info,DWORD size,DWORD type){MAPENTRY *entry=resolve(attributes);if(!entry)return real_by_name(attributes,status,info,size,type);ATTR mapped=redirect(attributes,entry);NTSTATUS result=real_by_name(&mapped,status,info,size,type);write_trace(entry,1,result<0);return result;}
static BOOL load_map(const WCHAR *folder){
 copy(scratch,folder);append(scratch,L".atelier-loader\\redirect-");number(scratch,GetCurrentProcessId());append(scratch,L".bin");
 HANDLE file=CreateFileW(scratch,0x80000000,1,0,3,0,0);if(file==(HANDLE)-1)return 0;
 long long size=0;DWORD got=0;BYTE *data=0;BOOL ok=0;
 if(GetFileSizeEx(file,&size)&&size>=12&&size<=32*1024*1024){data=VirtualAlloc(0,(SIZE_T)size,0x3000,4);if(data&&ReadFile(file,data,(DWORD)size,&got,0)&&got==(DWORD)size)ok=1;}
 CloseHandle(file);if(!ok)return 0;
 const char *magic="ATLRMAP1";for(int i=0;i<8;i++)if(data[i]!=(BYTE)magic[i])return 0;
 count=*(DWORD*)(data+8);if(count>8192)return 0;
 entries=VirtualAlloc(0,(count?count:1)*sizeof(MAPENTRY),0x3000,4);if(!entries)return 0;
 DWORD capacity=1;while(capacity<count*2)capacity*=2;index_mask=capacity-1;
 index_table=VirtualAlloc(0,capacity*4,0x3000,4);if(!index_table)return 0;
 SIZE_T cursor=12;
 for(DWORD i=0;i<count;i++){
  if(cursor+8>(SIZE_T)size)return 0;DWORD original=*(DWORD*)(data+cursor),replacement=*(DWORD*)(data+cursor+4);cursor+=8;
  if(!original||!replacement||original>65532||replacement>65532||(original&1)||(replacement&1)||cursor+original+replacement+4>(SIZE_T)size)return 0;
  entries[i].original.Length=(WORD)original;entries[i].original.MaximumLength=(WORD)(original+2);entries[i].original.Buffer=(WCHAR*)(data+cursor);cursor+=original;
  if(*(WORD*)(data+cursor))return 0;cursor+=2;
  entries[i].replacement.Length=(WORD)replacement;entries[i].replacement.MaximumLength=(WORD)(replacement+2);entries[i].replacement.Buffer=(WCHAR*)(data+cursor);cursor+=replacement;
  if(*(WORD*)(data+cursor))return 0;cursor+=2;
  if(hash_string(&entries[i].original,1,0,&entries[i].hash)<0)return 0;
  DWORD slot=entries[i].hash&index_mask;while(index_table[slot]){if(equal_string(&entries[index_table[slot]-1].original,&entries[i].original,1))return 0;slot=(slot+1)&index_mask;}index_table[slot]=i+1;
 }
 return cursor==(SIZE_T)size;
}
BOOL initialize_redirection(const WCHAR *folder){
 HMODULE nt=GetModuleHandleW(L"ntdll.dll");
 hash_string=(HASH)GetProcAddress(nt,"RtlHashUnicodeString");equal_string=(EQUAL)GetProcAddress(nt,"RtlEqualUnicodeString");query_object=(QUERYOBJECT)GetProcAddress(nt,"NtQueryObject");
 if(!hash_string||!equal_string||!query_object||!load_map(folder))return 0;
 copy(scratch,folder);append(scratch,L".atelier-loader\\redirect-");number(scratch,GetCurrentProcessId());append(scratch,L".log");
 trace=CreateFileW(scratch,0x40000000,3,0,2,0,0);
 copy(scratch,folder);append(scratch,L".atelier-loader\\minhook.x64.dll");
 HMODULE mh=LoadLibraryExW(scratch,0,0x00000800);if(!mh)return 0;
 int (*initialize)(void)=GetProcAddress(mh,"MH_Initialize");
 int (*create)(void*,void*,void**)=GetProcAddress(mh,"MH_CreateHook");
 int (*queue)(void*)=GetProcAddress(mh,"MH_QueueEnableHook");
 int (*apply)(void)=GetProcAddress(mh,"MH_ApplyQueued");
 if(!initialize||!create||!queue||!apply||initialize()!=0)return 0;
 const char *names[]={"NtCreateFile","NtOpenFile","NtQueryAttributesFile","NtQueryFullAttributesFile","NtQueryInformationByName"};
 void *hooks[]={hook_create,hook_open,hook_basic,hook_full,hook_by_name};
 void **originals[]={(void**)&real_create,(void**)&real_open,(void**)&real_basic,(void**)&real_full,(void**)&real_by_name};
 for(unsigned int i=0;i<5;i++){void *target=GetProcAddress(nt,names[i]);if(!target){if(i==4)continue;return 0;}if(create(target,hooks[i],originals[i])!=0||queue(target)!=0)return 0;}
 return apply()==0;
}
