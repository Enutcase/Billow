# mk.py out.bundle : compile every kernel of Billow.hlsl and put it in a copy of a compute bundle (container: Volumetric Ground FX, MIT)
import UnityPy,subprocess,re,sys,os,random
from concurrent.futures import ThreadPoolExecutor
FXC=os.environ.get("FXC",r"C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\fxc.exe")   # from the Windows SDK
SRC=os.environ["VGFX_BUNDLE"]   # path of GameData/Volumetric Ground FX/Shaders/GroundBlastFx.unity3d
src=open('Billow.hlsl').read(); K=re.findall(r'numthreads\((\d+), (\d+), (\d+)\)\] void (\w+)\([^)]*\)\s*(?!;)[{\n/]',src)
def comp(k):
    x,y,z,n=k; o=f'k_{n}.dxbc'
    r=subprocess.run([FXC,'/nologo','/O3','/T','cs_5_0','/E',n,'/Fo',o,'/Fc',o+'.asm','Billow.hlsl'],capture_output=True,text=True)
    if r.returncode: raise SystemExit(n+'\n'+r.stdout+r.stderr)
    a=open(o+'.asm').read(); r2=subprocess.run([FXC,'/nologo','/dumpbin','/Qstrip_reflect','/Qstrip_debug','/Fo',o,o],capture_output=True,text=True)
    if r2.returncode: raise SystemExit(r2.stdout+r2.stderr)
    P=[(m[1],int(m[3]),int(m[4]),int(m[2] or 0),int(m[0] or 1)) for m in re.findall(r'//\s+float([234]?) (\w+)(?:\[(\d+)\])?;\s+// Offset:\s+(\d+) Size:\s+(\d+)',a)]
    if len(P)!=len(re.findall(r'//\s+(?!.*\$Element).*// Offset:\s+\d+ Size:\s+\d+',a)): raise SystemExit(n+': a value of the shader would be left out, the game could never set it')   # up to fi1 single floats were: _Breath and _RayMix stayed 0
    res=re.findall(r'// (\S+)\s+(sampler|texture|UAV|cbuffer)\s+(\S+)\s+(\S+)\s+(\w+?)(\d+)\s+1\s',a); smp={r[0]:int(r[5]) for r in res if r[1]=='sampler'}
    bind=lambda n,b,s,d:{"name":n,"generatedName":"","bindPoint":b,"samplerBindPoint":s,"texDimension":d}
    dim={'2d':2,'3d':3,'r/w':-1}; g=lambda t:[r for r in res if r[1]==t]
    return P,{"name":n,"cbs":[bind("$Globals",0,-1,-1)] if g('cbuffer') else [],"textures":[bind(r[0],int(r[5]),smp.get('sampler_'+r[0].lstrip('_'),-1),dim[r[3]]) for r in g('texture') if r[3]!='r/o'],"builtinSamplers":[],"inBuffers":[bind(r[0],int(r[5]),-1,-1) for r in g("texture") if r[3]=="r/o"],
      "outBuffers":[bind(r[0],int(r[5]),-1,dim.get(r[3],-1)) for r in g('UAV')],"code":list(open(o,'rb').read()),"threadGroupSize":[int(x),int(y),int(z)]}
with ThreadPoolExecutor(6) as ex: R=list(ex.map(comp,K))
P=max((r[0] for r in R),key=len); size=(P[-1][1]+P[-1][2]+15)//16*16
env=UnityPy.load(SRC); af=[a for a in env.assets][0]; keep=None; tag='%08x'%random.getrandbits(32)
for o in list(af.objects.values()):
    if o.type.name=='ComputeShader':
        t=o.read_typetree(); v=t['variants'][0]; t['m_Name']='Billow'; v['kernels']=[r[1] for r in R]
        v['constantBuffers']=[{"name":"$Globals","byteSize":size,"params":[{"name":n,"type":0,"offset":f,"arraySize":q,"rowCount":1,"colCount":w} for n,f,z,q,w in P]}]; o.save_typetree(t); keep=o.path_id
for o in list(af.objects.values()):
    if o.type.name=='AssetBundle':
        t=o.read_typetree(); t['m_Name']=t['m_AssetBundleName']='billow'+tag; t['m_PreloadTable']=[{"m_FileID":0,"m_PathID":keep}]
        t['m_Container']=[("assets/billow.compute",{"preloadIndex":0,"preloadSize":1,"asset":{"m_FileID":0,"m_PathID":keep}})]; o.save_typetree(t)
    elif o.path_id!=keep: del af.objects[o.path_id]
F=env.file.files; old=[k for k in F if not k.endswith('.resS')][0]; new='CAB-'+tag+old[12:]; f=F[old]
for k in list(F): del F[k]
F[new]=f; open(sys.argv[1],'wb').write(env.file.save(packer='lz4')); print('ok',size,[(r[1]['name'],len(r[1]['code'])) for r in R],os.path.getsize(sys.argv[1]))
c=UnityPy.load(sys.argv[1]); print([(o.type.name,o.path_id) for o in c.objects],list(c.file.files))
