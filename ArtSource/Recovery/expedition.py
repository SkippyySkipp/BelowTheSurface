"""Windows standalone expedition recovery. Default is read-only. Close the player before --apply."""
import argparse, datetime, json, pathlib, re, subprocess, uuid, winreg as reg

CURRENT = r"Software\2 Idiots\BelowTheSurface (0.8.0 Beta)"
SOURCES = [CURRENT, r"Software\DefaultCompany\BelowTheSurface", r"Software\DefaultCompany\BelowTheSurface (Client)"]
ROOT = "BelowTheSurface.Expedition.v1.0"

def key(name):
    h = 5381
    for ch in name:
        h = ((h * 33) ^ ord(ch)) & 0xffffffff
    return f"{name}_h{h}"

def snapshot(path):
    out = {}
    try:
        branch = reg.OpenKey(reg.HKEY_CURRENT_USER,path)
    except FileNotFoundError:
        return out
    with branch as k:
        for i in range(reg.QueryInfoKey(k)[1]):
            n, value, kind = reg.EnumValue(k, i)
            if n.startswith(ROOT+"."):
                name = n.rsplit('_h',1)[0]
                if key(name) != n or kind not in (reg.REG_BINARY,reg.REG_DWORD):
                    raise ValueError("Unknown Unity entry "+n)
                out[name] = value
    return out

def decode(b):
    return b.rstrip(b'\0').decode("utf8")

def string(s):
    return s.encode("utf8")+b'\0'

def inspect(data, root):
    records = {n[len(root)+1:]:v for n,v in data.items() if n.startswith(root+".")}
    print("World",root,"seed",records.get("shelfSeed"))
    if not records:
        print("No expedition records here.")
        return
    for n,v in records.items():
        if not n.startswith("profile.") or ".site." in n or n=="profile.owner": continue
        x = json.loads(decode(v))
        identity = n[8:].removeprefix("coop.")
        owner = decode(records.get("profile.owner",b""))
        inv = "steam.host" if identity=="steam."+owner else identity
        items = json.loads(decode(records.get("inventory."+inv,b"{}"))).get("slots",[])
        catches = [c for s in items for c in s.get("catches") or []]
        journal = x.get("journal") or []
        total = sum(j.get("caught",0) for j in journal)
        print(identity, "$"+str(x["balance"]), "Level",max(1,1+total//10+x.get("levelOffset",0)),
              "XP",total,"species",len(journal), "surveys",len(x.get("surveys") or []), "giants",x.get("giants","unrecorded"),
              "guide",x.get("guide","unrecorded"),"suit",x.get("suitId","unrecorded"),"vacuum",x.get("vacuum","unrecorded"))
        print({k:v for k,v in x.items() if k.endswith("Level") or k=="expedition"})
        print("Personal hold",x.get("cargo","unrecorded"),"inventory",[(s["item"],s["count"]) for s in items if s.get("count")],
              "fish",len(catches),"value",sum(c["price"] for c in catches))
    print("Shared",decode(records.get("inventory.cargo",b"missing")))

def require(b, reason):
    if not b: raise ValueError(reason)

def recover(args):
    src = SOURCES[args.source]
    old = snapshot(src)
    inspect(old,ROOT+decode(old.get(ROOT+".generation",b"")))
    if not args.apply: return
    require(re.fullmatch(r"7656119\d{10}",args.host or "") and args.seed is not None, "Confirm --host and --seed")
    require(not any(n in old for n in (ROOT+".generation", ROOT+".profile.owner",ROOT+".profile.coop.steam."+args.host, ROOT+".inventory.steam."+args.host)), "Assigned or conflicting account")
    required = ['inventory.used','inventory.steam.host','inventory.cargo','profile.steam.host']
    require(old.get(ROOT+".shelfSeed")==args.seed and all(ROOT+"."+n in old for n in required),"Wrong or incomplete world")
    running=subprocess.check_output(["tasklist.exe","/fo","csv","/nh"],stderr=subprocess.STDOUT)
    require(b'"belowthesurface' not in running.lower(),"Close the game before recovery")
    dest = snapshot(CURRENT)
    require(src==CURRENT or not dest,"Destination slot already exists")
    target = ROOT+"."+uuid.uuid4().hex
    new = {}
    for name,v in old.items():
        field = name[len(ROOT):]
        if field==".profile.solo" or field.startswith(".profile.solo.site."): continue
        if field.startswith(".profile.steam.host"):
            field = field.replace(".profile.steam.host",".profile.coop.steam."+args.host,1)
        if field.startswith(".profile.") and ".site." not in field:
            obj = json.loads(decode(v))
            require(obj.get("guideWorld")==ROOT and re.fullmatch(r"\.profile\.coop\.steam\.7656119\d{10}",field),"Unidentified player or world")
            # Change only the tutorial namespace. Preserve even unknown fields and number precision.
            v = v.replace(string('"guideWorld":"'+ROOT+'"')[:-1],string('"guideWorld":"'+target+'"')[:-1])
            obj["guideWorld"]=target
            require(json.loads(decode(v))==obj,"Unexpected profile encoding")
        require(target+field not in new,"Duplicate")
        new[target+field]=v
    new[target+".profile.owner"]=string(args.host)
    inspect(new,target)
    folder=pathlib.Path(args.backups)/datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
    folder.mkdir(parents=True)
    for i,path in enumerate(dict.fromkeys([src,CURRENT])):
        subprocess.run(["reg.exe","export","HKCU\\"+path,str(folder/f"before-{i}.reg")],check=True)
    require(old==snapshot(src) and dest==snapshot(CURRENT),"Save changed during backup")
    with reg.OpenKey(reg.HKEY_CURRENT_USER,CURRENT,0,reg.KEY_READ|reg.KEY_SET_VALUE) as k:
        def add(n,v):
            try: reg.QueryValueEx(k,key(n))
            except FileNotFoundError: pass
            else: raise ValueError("Refusing overwrite "+n)
            reg.SetValueEx(k,key(n),0,reg.REG_BINARY if isinstance(v,bytes) else reg.REG_DWORD,v)
        for n,v in new.items(): add(n,v)
        reg.FlushKey(k)
        require(snapshot(CURRENT)==dest|new,"Staged copy failed verification")
        # Commit last. Existing generation pointers are never replaced.
        add(ROOT+".generation",string(target[len(ROOT):]))
        reg.FlushKey(k)
    require(snapshot(CURRENT)==dest|new|{ROOT+".generation":string(target[len(ROOT):])},"Readback failed")
    print("Verified",len(new),"records. Backup",folder)

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--source",type=int,choices=range(len(SOURCES)),default=0)
    p.add_argument("--slot",type=int,choices=(1,2,3),default=1)
    p.add_argument("--host")
    p.add_argument("--seed",type=int)
    p.add_argument("--apply",action="store_true")
    p.add_argument("--backups",default=str(pathlib.Path.home()/"BTS-SaveBackups"))
    args=p.parse_args()
    ROOT=ROOT[:-1]+str([0,101,102][args.slot-1])
    recover(args)
