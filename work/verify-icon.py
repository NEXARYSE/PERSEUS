import ctypes as c, struct, hashlib, sys
from pathlib import Path
from ctypes import wintypes as w
k=c.WinDLL("kernel32",use_last_error=True)
k.LoadLibraryExW.argtypes=[w.LPCWSTR,w.HANDLE,w.DWORD]
k.LoadLibraryExW.restype=w.HMODULE
k.FindResourceW.argtypes=[w.HMODULE,c.c_void_p,c.c_void_p]
k.FindResourceW.restype=w.HRSRC if hasattr(w,"HRSRC") else w.HANDLE
k.SizeofResource.argtypes=[w.HMODULE,w.HANDLE]
k.SizeofResource.restype=w.DWORD
k.LoadResource.argtypes=[w.HMODULE,w.HANDLE]
k.LoadResource.restype=w.HANDLE
k.LockResource.argtypes=[w.HANDLE]
k.LockResource.restype=c.c_void_p
k.FreeLibrary.argtypes=[w.HMODULE]
callback_type=c.WINFUNCTYPE(w.BOOL,w.HMODULE,c.c_void_p,c.c_void_p,c.c_ssize_t)
k.EnumResourceNamesW.argtypes=[w.HMODULE,c.c_void_p,callback_type,c.c_ssize_t]
def resources(module, kind):
    output=[]
    @callback_type
    def collect(module, kind, name, unused):
        res=k.FindResourceW(module,name,kind)
        if res:
            handle=k.LoadResource(module,res)
            output.append(c.string_at(k.LockResource(handle),k.SizeofResource(module,res)))
        return True
    if not k.EnumResourceNamesW(module,kind,collect,0):
        raise c.WinError(c.get_last_error())
    return output
def digest(data):
    return hashlib.sha256(data).digest()
source=Path("work/game.ico").read_bytes()
count=struct.unpack_from("<H",source,4)[0]
expected=[]
for index in range(count):
    width,height,_,_,planes,depth,size,offset=struct.unpack_from("<BBBBHHII",source,6+index*16)
    expected.append(digest(source[offset:offset+size]))
exe=Path(sys.argv[1] if len(sys.argv) > 1 else "outputs/PERSEUS.exe").resolve()
module=k.LoadLibraryExW(str(exe),None,2)
if not module: raise c.WinError(c.get_last_error())
try: embedded=resources(module,3)
finally: k.FreeLibrary(module)
assert sorted(map(digest,embedded))==sorted(expected),"Embedded icon frames differ"
print(f"Verified all {count} embedded icon frames byte-for-byte.")
