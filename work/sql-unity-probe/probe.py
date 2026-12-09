import ctypes as c, os, sys
base=r'E:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server'
runtime=os.path.join(base,'MonoBleedingEdge')
native=os.path.join(runtime,'EmbedRuntime')
managed=os.path.join(base,'SCPSL_Data','Managed')
os.add_dll_directory(native)
m=c.CDLL(os.path.join(native,'mono-2.0-bdwgc.dll'))
def fn(name, result, *args):
    f=getattr(m,name); f.restype=result; f.argtypes=args; return f
s=c.c_char_p; v=c.c_void_p; i=c.c_int
fn('mono_set_dirs',None,s,s)(managed.encode(),os.path.join(runtime,'etc').encode())
fn('mono_set_assemblies_path',None,s)(managed.encode())
fn('mono_config_parse',None,s)(None)
domain=fn('mono_jit_init_version',v,s,s)(b'Probe',b'v4.0.30319')
exe=os.path.abspath('Probe.exe').encode()
asm=fn('mono_domain_assembly_open',v,v,s)(domain,exe)
if not asm: raise RuntimeError('Failed to load the probe.')
argv=(s*2)(exe,sys.argv[1].encode())
sys.exit(fn('mono_jit_exec',i,v,v,i,c.POINTER(s))(domain,asm,2,argv))
