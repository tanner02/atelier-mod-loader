using System;using System.Collections.Generic;using System.Diagnostics;using System.Runtime.InteropServices;using System.Threading;
public static class ReslerianaRuntime {
 [DllImport("kernel32",SetLastError=true)]static extern IntPtr OpenProcess(uint a,bool inherit,int id);
 [DllImport("kernel32",SetLastError=true)]static extern bool ReadProcessMemory(IntPtr p,IntPtr a,byte[] b,int n,out IntPtr read);
 [DllImport("kernel32",SetLastError=true)]static extern bool WriteProcessMemory(IntPtr p,IntPtr a,byte[] b,int n,out IntPtr written);
 [DllImport("kernel32",SetLastError=true)]static extern IntPtr VirtualAllocEx(IntPtr p,IntPtr a,UIntPtr n,uint type,uint protect);
 [DllImport("kernel32",SetLastError=true)]static extern bool VirtualProtectEx(IntPtr p,IntPtr a,UIntPtr n,uint protect,out uint old);
 [DllImport("kernel32")]static extern bool FlushInstructionCache(IntPtr p,IntPtr a,UIntPtr n);
 [DllImport("kernel32")]static extern bool CloseHandle(IntPtr p);
 [DllImport("kernel32",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string n);
 [DllImport("kernel32",CharSet=CharSet.Ansi)]static extern IntPtr GetProcAddress(IntPtr m,string n);
 [DllImport("kernel32",SetLastError=true)]static extern IntPtr CreateRemoteThread(IntPtr p,IntPtr sa,UIntPtr stack,IntPtr start,IntPtr arg,uint flags,out uint tid);
 [DllImport("kernel32")]static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport("kernel32")]static extern bool GetExitCodeThread(IntPtr t,out uint code);
 [DllImport("kernel32",SetLastError=true)]static extern IntPtr OpenThread(uint a,bool inherit,int id);
 [DllImport("kernel32",SetLastError=true)]static extern bool GetThreadContext(IntPtr t,IntPtr context);
 [DllImport("ntdll")]static extern int NtSuspendProcess(IntPtr p);
 [DllImport("ntdll")]static extern int NtResumeProcess(IntPtr p);
 static byte[] Read(IntPtr p,long a,int n){byte[] b=new byte[n];IntPtr got;if(!ReadProcessMemory(p,new IntPtr(a),b,n,out got)||got.ToInt64()!=n)throw new Exception("Read failed at "+a.ToString("X"));return b;}
 static void Write(IntPtr p,long a,byte[] b){IntPtr done;if(!WriteProcessMemory(p,new IntPtr(a),b,b.Length,out done)||done.ToInt64()!=b.Length)throw new Exception("Write failed at "+a.ToString("X"));FlushInstructionCache(p,new IntPtr(a),new UIntPtr((uint)b.Length));}
 static bool Equal(byte[] a,byte[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
 static byte[] I32(long v){if(v<Int32.MinValue||v>Int32.MaxValue)throw new Exception("Code allocation out of relative range");return BitConverter.GetBytes((int)v);}
 static void HookWrite(IntPtr p,long a,byte[] b){uint old;if(!VirtualProtectEx(p,new IntPtr(a),new UIntPtr((uint)b.Length),0x40,out old))throw new Exception("Hook protection failed");try{Write(p,a,b);}finally{uint ignored;VirtualProtectEx(p,new IntPtr(a),new UIntPtr((uint)b.Length),old,out ignored);}}
 static bool InsideHook(int id,long[] starts,byte[][] bytes){
  IntPtr raw=Marshal.AllocHGlobal(1250);long aligned=(raw.ToInt64()+15)&~15L;IntPtr ctx=new IntPtr(aligned);
  try{foreach(ProcessThread pt in Process.GetProcessById(id).Threads){IntPtr th=OpenThread(0x48,false,pt.Id);if(th==IntPtr.Zero)continue;try{Marshal.WriteInt32(ctx,0x30,0x100001);if(!GetThreadContext(th,ctx))continue;long ip=Marshal.ReadInt64(ctx,0xf8);for(int i=0;i<starts.Length;i++)if(ip>starts[i]&&ip<starts[i]+bytes[i].Length)return true;}finally{CloseHandle(th);}}}finally{Marshal.FreeHGlobal(raw);}return false;
 }
 public static bool FieldReady(int id,long gameBase,long typeRva){IntPtr p=OpenProcess(0x410,false,id);if(p==IntPtr.Zero)return false;try{long cl=BitConverter.ToInt64(Read(p,gameBase+typeRva,8),0);if(cl==0||(cl&1)!=0)return false;long parent=BitConverter.ToInt64(Read(p,cl+0x58,8),0);long fields=BitConverter.ToInt64(Read(p,parent+0xb8,8),0);long manager=BitConverter.ToInt64(Read(p,fields,8),0);if(manager==0)return false;long player=BitConverter.ToInt64(Read(p,manager+0x78,8),0);if(player==0)return false;return BitConverter.ToInt64(Read(p,player+0x10,8),0)!=0&&BitConverter.ToInt64(Read(p,player+0x28,8),0)!=0;}catch{return false;}finally{CloseHandle(p);}}
 static long Existing(IntPtr p,long gameBase,long oldRva,byte[] payload,int[] fixups,long[] sites,long[] hookRvas,byte[][] originals,byte[][] templates){bool normal=true;for(int i=0;i<sites.Length;i++)if(!Equal(Read(p,sites[i],originals[i].Length),originals[i]))normal=false;if(normal)return 0;byte[] first=Read(p,sites[0],templates[0].Length);if(first[0]!=templates[0][0])throw new Exception("Conflicting hook opcode");long delta=(long)BitConverter.ToInt32(first,1)-BitConverter.ToInt32(templates[0],1);long allocation=gameBase+oldRva+delta;for(int i=0;i<sites.Length;i++){byte[] expected=(byte[])templates[i].Clone();Buffer.BlockCopy(I32((long)BitConverter.ToInt32(expected,1)+delta),0,expected,1,4);if(!Equal(Read(p,sites[i],expected.Length),expected))throw new Exception("Mixed or conflicting native hooks; restart before enabling");}byte[] expectedCode=(byte[])payload.Clone();foreach(int at in fixups)Buffer.BlockCopy(I32((long)BitConverter.ToInt32(expectedCode,at)-delta),0,expectedCode,at,4);if(!Equal(Read(p,allocation,expectedCode.Length),expectedCode))throw new Exception("A different selector version is active. Restart the game before upgrading.");return allocation;}
 public static long Activate(int id,long gameBase,long oldRva,byte[] payload,int[] fixups,uint[] runtimeRecords,long[] hookRvas,byte[][] originals,byte[][] templates,byte[] mutableState=null){
  if(payload.Length>0x14000)throw new Exception("Runtime payload exceeds its reserved code area");
  if(mutableState!=null&&mutableState.Length>0x1000)throw new Exception("Runtime state exceeds its reserved writable page");
  if(runtimeRecords.Length%3!=0||runtimeRecords.Length*4>0x1000)throw new Exception("Runtime unwind table exceeds its reserved area");
  if(hookRvas.Length!=originals.Length||originals.Length!=templates.Length)throw new Exception("Hook buffer count mismatch");
  IntPtr p=OpenProcess(0x1f0fff,false,id);if(p==IntPtr.Zero)throw new Exception("Cannot open game process: "+Marshal.GetLastWin32Error());bool suspended=false;int touched=0;long allocation=0;
  long[] sites=new long[hookRvas.Length];for(int i=0;i<sites.Length;i++)sites[i]=gameBase+hookRvas[i];
  try{
   long active=Existing(p,gameBase,oldRva,payload,fixups,sites,hookRvas,originals,templates);if(active!=0)return active;
   IntPtr mem=VirtualAllocEx(p,new IntPtr(gameBase+oldRva),new UIntPtr(0x20000),0x3000,0x40);
   for(int n=1;mem==IntPtr.Zero&&n<=4096;n++){long offset=(long)n*0x10000;mem=VirtualAllocEx(p,new IntPtr(gameBase+oldRva+offset),new UIntPtr(0x20000),0x3000,0x40);if(mem==IntPtr.Zero&&gameBase>offset)mem=VirtualAllocEx(p,new IntPtr(gameBase-offset),new UIntPtr(0x20000),0x3000,0x40);}
   if(mem==IntPtr.Zero)throw new Exception("No nearby code allocation available");allocation=mem.ToInt64();long delta=allocation-(gameBase+oldRva);byte[] code=(byte[])payload.Clone();
   foreach(int at in fixups){byte[] v=I32((long)BitConverter.ToInt32(code,at)-delta);Buffer.BlockCopy(v,0,code,at,4);}Write(p,allocation,code);
   byte[] records=new byte[runtimeRecords.Length*4];for(int i=0;i<runtimeRecords.Length;i++)Buffer.BlockCopy(BitConverter.GetBytes(runtimeRecords[i]),0,records,i*4,4);Write(p,allocation+0x14000,records);
   IntPtr local=GetModuleHandle("ntdll.dll");long api=GetProcAddress(local,"RtlAddFunctionTable").ToInt64()-local.ToInt64();long remoteNtdll=0;foreach(ProcessModule m in Process.GetProcessById(id).Modules)if(String.Equals(m.ModuleName,"ntdll.dll",StringComparison.OrdinalIgnoreCase))remoteNtdll=m.BaseAddress.ToInt64();if(remoteNtdll==0)throw new Exception("ntdll not found");
   List<byte> stub=new List<byte>();stub.AddRange(new byte[]{0x48,0x83,0xec,0x28,0x48,0xb9});stub.AddRange(BitConverter.GetBytes(allocation+0x14000));stub.Add(0xba);stub.AddRange(BitConverter.GetBytes((uint)(runtimeRecords.Length/3)));stub.AddRange(new byte[]{0x49,0xb8});stub.AddRange(BitConverter.GetBytes(allocation));stub.AddRange(new byte[]{0x48,0xb8});stub.AddRange(BitConverter.GetBytes(remoteNtdll+api));stub.AddRange(new byte[]{0xff,0xd0,0x0f,0xb6,0xc0,0x48,0x83,0xc4,0x28,0xc3});Write(p,allocation+0x15000,stub.ToArray());
   uint tid;IntPtr thread=CreateRemoteThread(p,IntPtr.Zero,UIntPtr.Zero,new IntPtr(allocation+0x15000),IntPtr.Zero,0,out tid);if(thread==IntPtr.Zero)throw new Exception("Unwind registration thread failed");try{if(WaitForSingleObject(thread,15000)!=0)throw new Exception("Unwind registration timed out; restart game before retrying");uint result;if(!GetExitCodeThread(thread,out result)||result!=1)throw new Exception("Windows rejected unwind registration");}finally{CloseHandle(thread);}
   // The registration stub is retired before this page becomes mutable state.
   if(mutableState!=null){byte[] initial=new byte[0x1000];Buffer.BlockCopy(mutableState,0,initial,0,mutableState.Length);Write(p,allocation+0x15000,initial);}
   uint previous;if(!VirtualProtectEx(p,mem,new UIntPtr(0x20000),0x20,out previous))throw new Exception("Payload protection failed");
   if(mutableState!=null&&!VirtualProtectEx(p,new IntPtr(allocation+0x15000),new UIntPtr(0x1000),0x04,out previous))throw new Exception("Runtime state protection failed");
   byte[][] patches=new byte[templates.Length][];for(int i=0;i<patches.Length;i++){patches[i]=(byte[])templates[i].Clone();Buffer.BlockCopy(I32((long)BitConverter.ToInt32(patches[i],1)+delta),0,patches[i],1,4);}
   bool safe=false;for(int attempt=0;attempt<50;attempt++){if(NtSuspendProcess(p)!=0)throw new Exception("Cannot suspend game for safe patching");suspended=true;if(!InsideHook(id,sites,originals)){safe=true;break;}NtResumeProcess(p);suspended=false;Thread.Sleep(2);}if(!safe)throw new Exception("Could not find a safe hook boundary; no hooks changed");
   for(int i=0;i<sites.Length;i++)if(!Equal(Read(p,sites[i],originals[i].Length),originals[i]))throw new Exception("Hook changed during activation");
   for(int i=0;i<sites.Length;i++){touched=i+1;HookWrite(p,sites[i],patches[i]);if(!Equal(Read(p,sites[i],patches[i].Length),patches[i]))throw new Exception("Hook verification failed");}
   return allocation;
  }catch{if(touched>0){for(int i=0;i<touched;i++)HookWrite(p,sites[i],originals[i]);}throw;}finally{if(suspended)NtResumeProcess(p);CloseHandle(p);}
 }
}
