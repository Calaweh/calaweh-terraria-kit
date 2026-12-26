"""Two simulated players check world travel on a real tModLoader server. usage: travel_test.py scratch autocreate port mods.json"""
import socket,struct,sys,threading,time,subprocess,os,shutil,json,uuid
S,size,port,mods=sys.argv[1],sys.argv[2],int(sys.argv[3]),sys.argv[4]
R=f"{S}/travel-{port}"; os.makedirs(R+"/save/Mods",exist_ok=True); os.makedirs(R+"/worlds",exist_ok=True)
for m in json.loads(mods): shutil.copy(f"{S}/save/Mods/{m}.tmod",R+"/save/Mods/")
open(R+"/save/Mods/enabled.json","w").write(mods)
open(R+"/cfg.txt","w").write(f"world={R}/worlds/home.wld\nautocreate={size}\nworldname=home\nseed=traveltest\ndifficulty=0\nmaxplayers=8\nport={port}\npassword=\nupnp=0\nsecure=0\nip=127.0.0.1\n")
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
        s.k=socket.create_connection(("127.0.0.1",port));s.send(1,string("tModLoader v2026.10.3.1!2026.10.3"))
        threading.Thread(target=s.read,daemon=True).start();threading.Thread(target=s.beat,daemon=True).start()
    def send(s,t,b=b""):
        with s.lock:s.k.sendall(struct.pack("<HB",len(b)+3,t)+b)
    def beat(s):
        while not s.dead:
            time.sleep(.25)
            if s.ready:
                try:s.send(13,bytes([s.id,0,0,0,0,0])+struct.pack("<ff",s.spawn[0]*16,s.spawn[1]*16-48))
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
                n=struct.unpack("<H",s.get(2))[0];b=s.get(n-2);s.on(b[0],b[1:])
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
        elif t==10:s.sections+=1
        elif t==49:s.send(12,bytes([s.id])+struct.pack("<hhihh",-1,-1,0,0,0)+b"\0\1");s.ready=True
        elif t==13 and b[0]!=s.id:s.seen[b[0]]=time.time()
        elif t==14 and b[1]==0:s.left[b[0]]=time.time()
    def sub(s,i):s.send(250,bytes([s.mods.index("SubworldLibrary")])+struct.pack("<H",i))
fails=[]
def check(what,ok):say("PASS" if ok else "FAIL",what);(fails.append(what) if not ok else None);return ok
def wait(f,t):
    e=time.time()+t
    while time.time()<e:
        if f():return True
        time.sleep(.1)
    return bool(f())
sees=lambda a,b:time.time()-a.seen.get(b.id,0)<1.5
st=lambda b:f"{b.name}: world={b.world} sections={b.sections} dead={b.dead} kick={b.kick}"
try:
    if not wait(lambda:b"Server started" in open(R+"/out.txt","rb").read() or srv.poll() is not None,200) or srv.poll() is not None:raise SystemExit("server did not start")
    say("server started");time.sleep(2);A=Bot("Alice");wait(lambda:A.ready,30);B=Bot("Bob");wait(lambda:B.ready,30)
    say(st(A),"|",st(B),"| mods",A.mods);home=A.world
    if not check("both join the main world",A.ready and B.ready and A.world==B.world!=None):raise SystemExit
    check("they see each other at home",wait(lambda:sees(A,B)and sees(B,A),5))
    t=time.time();A.sub(0);check("Alice arrives in the other world",wait(lambda:A.ready and A.world!=home and A.world!=None,90));say(f"   trip took {time.time()-t:.1f}s |",st(A))
    check("Bob is told Alice left",A.id in B.left);time.sleep(4)
    check("Bob stays connected at home",not B.dead and B.world[:3]==home)
    check("they do NOT see each other across worlds",not sees(A,B)and not sees(B,A))
    t=time.time();B.sub(0);check("Bob follows",wait(lambda:B.ready and B.world!=home and B.world!=None,60));say(f"   trip took {time.time()-t:.1f}s |",st(B))
    check("they see each other in the other world",wait(lambda:sees(A,B)and sees(B,A),8))
    t=time.time();A.sub(65535);check("Alice returns home",wait(lambda:A.ready and A.world==home,60));say(f"   trip took {time.time()-t:.1f}s |",st(A));time.sleep(4)
    check("Bob stays in the other world",not B.dead and B.world!=home and not sees(A,B)and not sees(B,A))
    B.sub(65535);check("Bob returns home",wait(lambda:B.ready and B.world==home,60))
    check("they see each other at home again",wait(lambda:sees(A,B)and sees(B,A),8))
    for i in range(3):
        A.sub(0);ok=wait(lambda:A.ready and A.world and A.world!=home,60);time.sleep(1);A.sub(65535);ok=ok and wait(lambda:A.ready and A.world==home,60);time.sleep(1)
        check(f"repeat round trip {i+1}",ok)
    check("nobody was kicked",not(A.dead or B.dead))
finally:
    if srv.poll() is None:
        try:srv.stdin.write(b"exit\n");srv.stdin.flush();srv.wait(40)
        except Exception as e:say("exit problem",e);srv.kill()
    say("server exit code",srv.returncode,"| failures:",fails or "none")
