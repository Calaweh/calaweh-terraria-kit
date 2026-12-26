"""Two simulated players check world travel on a real tModLoader server. usage: travel_test.py scratch autocreate port mods.json"""
import zlib,socket,struct,sys,threading,time,subprocess,os,shutil,json,uuid
S,world,port,counts=sys.argv[1],sys.argv[2],int(sys.argv[3]),[int(x) for x in sys.argv[4].split(",")]
mods='["PerfKit","BigWorld","SrvProbe"]'
R=f"{S}/load-{port}"; os.makedirs(R+"/save/Mods",exist_ok=True); os.makedirs(R+"/worlds",exist_ok=True)
for m in json.loads(mods): shutil.copy(f"{S}/save2/Mods/{m}.tmod",R+"/save/Mods/")
open(R+"/save/Mods/enabled.json","w").write(mods)
open(R+"/cfg.txt","w").write(f"world={R}/worlds/w.wld\ndifficulty=0\nmaxplayers=32\nport={port}\npassword=\nupnp=0\nsecure=0\nip=127.0.0.1\n")
shutil.copy(world,R+"/worlds/w.wld");shutil.copy(world[:-3]+"twld",R+"/worlds/w.twld")
os.makedirs(R+'/save/ModConfigs',exist_ok=True);open(R+'/save/ModConfigs/PerfKit_PerfKitConfig.json','w').write(sys.argv[5])
PR=R+"/probe.txt";os.environ["PROBE"]=PR;os.environ["DOTNET_GCHeapHardLimit"]="0xC0000000"
T0=time.time(); say=lambda *a:print(f"{time.time()-T0:6.1f}s",*a,flush=True)
out=open(R+"/out.txt","wb")
srv=subprocess.Popen(["dotnet","tModLoader.dll","-server","-config",R+"/cfg.txt","-tmlsavedirectory",R+"/save"],cwd=S+"/tml-run",stdin=subprocess.PIPE,stdout=out,stderr=out)
def string(s): b=s.encode(); return bytes([len(b)])+b
def rstr(b,o):
    n=k=0
    while True:
        c=b[o];o+=1;n|=(c&127)<<k;k+=7
        if c<128:return b[o:o+n].decode(),o+n
class Bot:
    def __init__(s,name):
        s.name=name;s.id=None;s.mods=None;s.world=None;s.ready=False;s.sections=0;s.seen={};s.left={};s.kick=None;s.dead=False;s.lock=threading.Lock()
        s.rx={};s.got={};s.need={};s.cnt={};s.tx=0;s.v=0;s.x=None;s.k=socket.create_connection(("127.0.0.1",port));s.send(1,string("tModLoader v2026.10.3.1!2026.10.3"))
        threading.Thread(target=s.read,daemon=True).start();threading.Thread(target=s.beat,daemon=True).start()
    def send(s,t,b=b""):
        with s.lock:s.tx+=len(b)+3;s.k.sendall(struct.pack("<HB",len(b)+3,t)+b)
    def beat(s):
        while not s.dead:
            time.sleep(.1)
            if s.ready:
                try:s.send(13,bytes([s.id,0,0,0,0,0])+s.pos())
                except OSError:return
    def get(s,n):
        b=b""
        while len(b)<n:
            c=s.k.recv(n-len(b))
            if not c:raise EOFError
            b+=c
        return b
    def read(s):
        try:
            while True:
                n=struct.unpack("<H",s.get(2))[0];b=s.get(n-2);s.rx[b[0]]=s.rx.get(b[0],0)+n;s.cnt[b[0]]=s.cnt.get(b[0],0)+1;s.on(b[0],b[1:])
        except (EOFError,OSError) as e:
            s.dead=True
    def on(s,t,b):
        if t==2:s.kick=b
        elif t==251:s.send(251)
        elif t==250:
            if s.mods is None:
                n=struct.unpack_from("<i",b)[0];o=4;s.mods=[]
                for _ in range(n):m,o=rstr(b,o);s.mods.append(m)
            elif s.mods[b[0]]=="SubworldLibrary":
                s.ready=False;s.world=None;s.sections=0;s.seen={}
                i=struct.unpack_from("<H",b,1)[0];s.sub((i+32768)%65536)   # what the real client answers
        elif t==3:
            s.id=b[0]
            s.send(4,bytes([s.id,0,0])+string(s.name)+b"\0"+b"\0\0"+b"\0"+b"\x80"*21+b"\0\0\0")
            s.send(68,string(str(uuid.uuid5(uuid.NAMESPACE_DNS,s.name))));s.send(16,bytes([s.id])+struct.pack("<hh",100,100))
            s.send(42,bytes([s.id])+struct.pack("<hh",20,20));s.send(6)
        elif t==7:
            w,h,x,y=struct.unpack_from("<hhhh",b,6);nm,_=rstr(b,22);first=s.world is None
            s.world=(nm,w,h);s.spawn=(x,y)
            if first:s.send(8,struct.pack("<ii",-1,-1)+b"\0")
        elif t==10:
            s.sections+=1;x,y=struct.unpack_from('<ii',zlib.decompress(b,-15));s.got.setdefault((x//200,y//150),time.time())
        elif t==49:s.send(12,bytes([s.id])+struct.pack("<hhihh",-1,-1,0,0,0)+b"\0\1");s.ready=True
        elif t==13 and b[0]!=s.id:s.seen[b[0]]=time.time()
        elif t==14 and b[1]==0:s.left[b[0]]=time.time()
    def sub(s,i):s.send(250,bytes([s.mods.index("SubworldLibrary")])+struct.pack("<H",i))
    def pos(s):
        if s.x is None:s.x=s.spawn[0]
        s.x+=s.v*.1
        cx,cy=int(s.x)//200,(s.spawn[1]-3)//150
        for i in range(cx-1,cx+2):
            for j in range(cy-1,cy+2):
                if 0<=i<s.world[1]//200 and 0<=j<s.world[2]//150:s.need.setdefault((i,j),time.time())
        if not 100<s.x<s.world[1]-100:s.v=-s.v
        return struct.pack("<ff",s.x*16,s.spawn[1]*16-48)

def wait(f,t):
    e=time.time()+t
    while time.time()<e:
        if f():return True
        time.sleep(.1)
    return bool(f())
NAMES={7:"world info",10:"tile section",13:"player move",23:"npc",27:"projectile",20:"tile square",21:"item",22:"item owner",82:"net module",11:"section frame",28:"npc hit",4:"player info",5:"inventory",57:"evil %",78:"invasion",16:"life",65:"teleport",60:"npc home",83:"kill count",101:"pillars",136:"shimmer",18:"time",48:"liquid"}
def measure(label,bots,t):
    for b in bots:b.rx.clear();b.cnt.clear();b.tx=0
    open(PR+".on","w").close();time.sleep(t);tot={};c={}
    for b in bots:
        for k,v in dict(b.rx).items():tot[k]=tot.get(k,0)+v
        for k,v in dict(b.cnt).items():c[k]=c.get(k,0)+v
    tx=sum(b.tx for b in bots);os.remove(PR+".on")
    while not os.path.exists(PR+".done"):time.sleep(.1)
    os.remove(PR+".done");n=len(bots);sm=sum(tot.values())
    print(f"## {label}: {n} players | per player down {sm/n/t/1024:.2f} KB/s, up {tx/n/t/1024:.2f} KB/s | server total up {sm/t/1024*8/1024:.2f} Mbit/s | alive {sum(not b.dead for b in bots)}")
    print("   "+", ".join(f"{NAMES.get(k,k)} {v/n/t/1024:.2f}KB/s x{c[k]/n/t:.1f}/s" for k,v in sorted(tot.items(),key=lambda x:-x[1])[:7]))
    print(open(PR).read(),end="",flush=True);os.remove(PR)
try:
    if not wait(lambda:b"Server started" in open(R+"/out.txt","rb").read() or srv.poll() is not None,60) or srv.poll() is not None:raise SystemExit("server did not start")
    bots=[]
    for n in counts:
        while len(bots)<n:
            b=Bot(f"P{len(bots)}");t=time.time();wait(lambda:b.ready,20)
            if not bots:time.sleep(1);print(f"join: {time.time()-t-1:.2f}s, {sum(b.rx.values())/1024:.0f} KB (tile sections {b.rx.get(10,0)/1024:.0f} KB)")
            bots.append(b)
        time.sleep(6)
        for b in bots:b.v=0
        measure("standing",bots,12)
        for b in bots:b.need={k:0 for k in b.need}
        for i,b in enumerate(bots):b.v=(40+3*i)*(1 if i%2 else -1)
        measure("travelling",bots,14)
        for b in bots:b.v=0
        time.sleep(1);d=[(b.got.get(k,1e12)-t)*1000 for b in bots for k,t in b.need.items() if t]
        print(f"## map sections needed while travelling: {len(d)}, never arrived {sum(x>1e9 for x in d)}, delay median {sorted(d)[len(d)//2]:.0f} ms, worst {max(d):.0f} ms")
        open(PR+".horde","w").close();time.sleep(8);measure("165 slimes",bots,12)
finally:
    if srv.poll() is None:
        try:srv.stdin.write(b"exit\n");srv.stdin.flush();srv.wait(40)
        except Exception as e:say("exit problem",e);srv.kill()
