"""Combine the isolated Unity proof sheets into a portable, offline model browser.

Pass the two scratch project directories and an output folder. Optional previous
Studio and Fauna directories supply the comparisons. No images are resampled.
"""
import argparse
import csv
import filecmp
import json
import re
import shutil
from pathlib import Path


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as src:
        yield from csv.DictReader(src, delimiter="\t")


def title(value):
    value = re.sub(r'^Marine(?=[A-Z])', '', value)
    return re.sub(r'(?<=[a-z])(?=[A-Z\d])', ' ', value).replace('_', ' ')


def build(args):
    out = args.destination
    out.mkdir(parents=True, exist_ok=True)
    plates = []
    stats = {}
    for row in read(args.captain / "ModelAudit.tsv"):
        group = stats.setdefault(row["Asset"], [0, 0, 0])
        for i, value in enumerate((1, int(row["Vertices"]), int(row["Triangles"]))):
            group[i] += value

    def copy(src, name):
        file = out / name
        file.parent.mkdir(exist_ok=True)
        if not file.exists() or (file.stat().st_size, file.stat().st_mtime_ns) != (src.stat().st_size, src.stat().st_mtime_ns):
            shutil.copy2(src, file)
        return name

    def load(folder, old, kind):
        table = {row["Path"]: row for row in read(old / "index.tsv")} if old else {}
        for row in read(folder / "index.tsv"):
            path = row["Path"]
            category = row["Mode"]
            model = Path(path).stem
            ident = row["Id"]
            before = table.get(path)
            if kind == 'workshop':
                count = stats[path]
                name = title(model)
            else:
                name = path
                count = [1, int(row["Vertices"]), int(row["Triangles"])]
            # Match by path, never by row number. A lighting or camera edit
            # can change a plate even when the underlying mesh is identical.
            changed = before and any(
                not filecmp.cmp(folder / (ident + angle + ".jpg"),
                                old / (before["Id"] + angle + ".jpg"), shallow=False)
                for angle in "ab")
            image = kind + "/" + ident
            for letter in "ab":
                copy(folder / (ident + letter + ".jpg"), image + letter + ".jpg")
                if changed:
                    copy(old / (before["Id"] + letter + ".jpg"), image + "old" + letter + ".jpg")
            plates.append(dict(name=name, file=image, group=category, section=kind, bounds=row["Bounds"],
                               count=count, source=path, changed=bool(changed),
                               material=", ".join(sorted({s.split(":")[-1].replace('BelowTheSurface/', '') for s in row["Surfaces"].split(',')}))))

    def scene(name, caption, source, section, folder=None):
        file = (folder or args.voyage or args.captain) / (source + ".png")
        if not file.exists():
            return
        href = copy(file, "scenes/" + source + ".png")
        plates.append(dict(name=name, file=href, group=section, section="world", material=caption))

    if args.comparison:
        for name, detail, before, after in (
            ("Estate gallery", "Follow the walkway past the balustrade and look up to the roof beams.",
             "Estate-Before", "Estate-After"),
            ("Under the pier", "Timber braces, shallow rock shelves and the light at the waterline.",
             "Pier-Before", "Pier-Below")):
            paths = [args.comparison / (stem + ".png") for stem in (before, after)]
            if all(p.is_file() for p in paths):
                old, current = (copy(p, "scenes/" + p.name) for p in paths)
                plates.append(dict(name=name, file=current, earlier=old, changed=True,
                                   group="Harbor comparison", section="world", material=detail))
    if args.helm:
        for role, caption in (("Driver", "Outside view of the steering position."),
                              ("Hands3", "First-person grip during a turn."),
                              ("Bridge", "Sightlines from the working deck."),
                              ("Panel", "Lamp controls and switch position."),
                              ("Stowed", "Clear deck after releasing the oars."),
                              ("Windlass", "Roller support and line guide."),
                              ("Rescue", "Rescue line clearance.")):
            for photo in sorted(args.helm.glob("*-" + role + ".png")):
                name = title(photo.stem.split("-")[0])
                scene(name, caption, photo.stem, "Helm · " + role, args.helm)
    if args.lodge:
        for tier in range(1, 5):
            for view in ("Aisle", "Lanterns", "West", "Gallery", "Exterior", "RafterPeak", "SnowTrack",
                         "SnowCatch", "SnowHealing", "SnowRecovered", "SeaBelow", "IceBelow",
                         "PierBelow", "ShoreBelow", "PierSeat"):
                scene(f"House {tier} · {title(view)}", "Captured in Play Mode.",
                      f"House{tier}{view}", "Harbor", args.lodge)
    if args.compass:
        for name, stem, info in (
            ("Wayfinder", "1Wayfinder", "Finishing Story unlocks a pennant for the bow."),
            ("Starfall", "1Coffer1", "Sea glass and brass mark this double payout."),
            ("Crown of tides", "1Coffer2", "The gold crown marks a fourfold payout."),
            ("Bait canister", "CompassFood", "Higher tiers bring fish in from farther away."),
            ("Suit preview", "CompassSuits", "Look ahead without changing the equipped suit.")):
            scene(name, info, "House" + stem, "Navigation", args.compass)
    if args.coast:
        for light in ("Clear", "Mist", "Fog"):
            scene(light, "The same sightline under different weather.", light, "Atmosphere", args.coast)

    if args.paint:
        for page in ("Cases", "Locker", "Rates", "Stock", "Wallet", "Weather1", "Weather2", "Weather3"):
            scene(title(page), "Shipwright interface in the isolated test profile.",
                  "HousePaint" + page, "Cosmetics", args.paint)
    for name, stem, note in (
        ("A flight across the caldera", "FlightCrew", "Check the broken shoreline, crown and foam line."),
        ("Ridge approach", "FlightRidge", "Check the gaps between outcrops through the haze."),
        ("Weather leg", "LongSwell", "Read the wind and the next gap between the islands."),
        ("Harbor approach", "LongBrake", "Follow the brass marker and slow before the landing."),
        ("Choose an outing", "FieldGuide", "Open the Field guide in the harbor log."),
        ("Prepare a route", "FieldRoute", "Pin up to three stops for the next outing.")):
        scene(name, note, "House" + stem, "Outings")
    for index, name in enumerate(("Walking Harbor", "Wild Hearts", "Above the Storm", "City at Two Tides",
                                 "Leviathan", "Lantern Keepers", "Oceanarium", "Breaker’s Yard",
                                 "Deep Current Pictures", "Midnight Express")):
        scene(name, "First district in the optional 3D view. Use V to return to the chart.",
              "HouseRegion3D" + str(index), "Districts")
    for tier, home in enumerate(("Dock Lodge", "Pavilion", "Manor", "Estate"), 1):
        scene(home + " · locker", "Check the feet on the floor, the gap to the nearest post and the approach from the desk.",
              "VaultAnnexLocker" + str(tier), "Home fittings")
        scene(home + " · doors open", "Follow the path of the door past timber, leaves and the edge of the desk.",
              "VaultAnnexOpen" + str(tier), "Home fittings")
    scene("Practice from the title", "A temporary visit to the first rail district, before starting a saved campaign.",
          "HouseTrialRail", "Districts")
    scene("Departure at Gull Cut", "Call for the ferry at the brass bell. Bring a boat or swim alongside.",
          "VaultFerryCall", "Ferry")
    scene("The crossing", "Keep pace with your cargo and sign for it on the far side.", "VaultFerryTransit", "Ferry")
    scene("An answer on the scale", "Look through the two arches after the balance comes level.", "VaultBalance", "Low Chapel")
    scene("The founder’s register", "The counterweight opens a different record for each solution.", "VaultPassage2", "Low Chapel")
    scene("A nursery in the lee", "Revisit the skiff after changing the flow. See where the calf went.", "VaultSlip3", "Low Chapel")
    scene("An empty slip", "The calf has left the nursery. The journal remains on the rock.", "VaultSlip2", "Low Chapel")
    scene("Count the ribs", "Read the shutters by shape when the water drains their color.", "VaultRibbed", "Low Chapel")
    scene("Under moonlight", "One rear tank lit for a night study. The side windows stay open.", "VaultNacreNight", "Lodge")
    scene("Daylight preview", "Move the shelter and test the light without saving a new layout.", "VaultNacreDay", "Lodge")
    for i, name in enumerate(("School wharf", "Breaker quay", "Reef station")):
        scene(name, "An audience on the three-pier exhibition route.", "VaultLanding" + str(i), "Exhibition")
    for i in range(5):
        scene("Dive site " + str(i + 1), "One of the five fixed views in the reef comparison on High.",
              "2-" + str(i), "Reef", args.visitor / args.garden)
    for i in range(1, 24):
        scene(f"Hull {i:02}", "Shipwright preview of the fitted livery and deck fittings.",
              f"Hull{i:02}", "Shipwright", (args.paint or args.captain) / "Library" / "Shipwright")
        for light, label in enumerate(("Daylight", "Lanterns", "Squall"), 1):
            scene(f"Hull {i:02} · {label}", "Inspect the boarding step, reflections and painted trim.",
                  f"Sea{i:02}-{light}", "Sea trial", (args.paint or args.captain) / "Library" / "Shipwright")
    highlights = ("Harbor comparison", "Harbor", "Atmosphere", "Navigation")
    plates.sort(key=lambda entry: highlights.index(entry["group"]) if entry["group"] in highlights else len(highlights))
    load(args.captain / args.studio, args.prior, "workshop")
    load((args.animals or args.captain) / args.fauna, args.fish, "wildlife")
    data = json.dumps(plates, ensure_ascii=False, separators=(",", ":")).replace("<", r"\u003c")
    (out / "index.html").write_text(PAGE.replace("/*PLATES*/", data), encoding="utf-8")
    print(len(plates), "plates,", sum(x.get("changed", False) for x in plates), "comparisons")


PAGE = r'''<!DOCTYPE html>
<html lang="en"><head><meta charset="UTF-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Below The Surface · Field plates</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#091e23;color:#f5eee0;font-family:'Segoe UI',sans-serif}
main{max-width:1680px;margin:auto;padding:32px 4.7vw 60px}header,nav,.row,.tail{display:flex;gap:12px;align-items:center;flex-wrap:wrap}
header{border-bottom:1px solid #416366;padding-bottom:22px;justify-content:space-between}
.kicker,.idx,.label{font:bold 12px/1.6 'Consolas',monospace;text-transform:uppercase;letter-spacing:.16em;color:#eab575}
h1,h2{font:normal clamp(29px,4.3vw,54px)/1.14 Georgia,serif;margin:8px 0}h2{font-size:29px}
nav{margin:24px 0 16px;gap:7px}button,input,select,a{font:inherit;font-size:15px;border:1px solid #44696a;border-radius:6px;
background:#113036;color:inherit;padding:10px 15px}button,select{cursor:pointer}
:focus-visible{outline:3px solid #f1ba73;outline-offset:3px}
button:hover,button.active{background:#eabb7b;color:#132b30;border-color:#eabb7b}
button:disabled{opacity:.4;cursor:default}button:disabled:hover{background:#113036;color:inherit}
p,footer,.muted{color:#aac4c3;font-size:15px;line-height:1.53}p{max-width:78ch;margin:5px 0 16px}
input{flex:1;min-width:165px}input::placeholder{color:#9ab7b6}select{max-width:100%}
#count{margin-left:auto}#grid{display:grid;gap:20px 16px;grid-template-columns:repeat(auto-fill,minmax(min(240px,100%),1fr));margin:18px 0}
#grid.world{grid-template-columns:repeat(auto-fill,minmax(min(370px,100%),1fr))}
.tile{padding:0;text-align:left;overflow:hidden;display:flex;align-items:stretch;flex-direction:column;border-color:#294b4e;
background:#112c32;position:relative}.tile:hover{color:#fff5e4;background:#1a4145}
.tile:hover img{filter:brightness(1.08)}.tile img{display:block;width:100%;aspect-ratio:400/304;object-fit:cover}
.wildlife .tile img{aspect-ratio:360/224}.world .tile img{aspect-ratio:16/9;object-fit:contain;background:#081a20}
.label{font-size:11px;margin:11px 14px 3px;letter-spacing:.12em}.tile strong{font-weight:500;font-size:17px;margin:0 14px 15px}
.badge{position:absolute;top:9px;left:9px;padding:5px 9px;font:12px Consolas,monospace;color:#ffcb8a;background:#071a20e3;border-radius:3px}
.tail{justify-content:center;margin:25px auto}.tail span{font-size:14px;min-width:85px;text-align:center}
footer{border-top:1px solid #36565a;padding-top:22px}
dialog{color:inherit;background:#112d32;border:1px solid #55787a;border-radius:8px;padding:20px;width:min(1100px,96vw);max-height:96dvh}
dialog::backdrop{background:#021117e6}.spread{display:flex;justify-content:space-between;align-items:center;gap:8px}
#viewer{display:grid;grid-template-columns:1fr;gap:12px;margin:16px 0}#viewer.duo{grid-template-columns:1fr 1fr}
figure{margin:0}figure img{width:100%;max-height:60vh;object-fit:contain;display:block;background:#092127;border-radius:5px}
figure figcaption{margin:0 0 8px}.source{word-break:break-word;color:#c4dbd5;font:13px/1.65 Consolas,monospace}
#hint{margin:0;max-width:100%}#measure{margin:8px 0;font-size:15px;color:#efd7b0}
#close{font-size:24px;line-height:1;padding:8px 12px}a{padding:0;background:none;border:0;color:#f7ce94}
@media(max-width:690px){main{padding:24px 17px}button,input,select{font-size:14px;padding:9px 10px}
#viewer.duo{grid-template-columns:1fr}#count{width:100%}h2{font-size:22px}.row{gap:7px}dialog{padding:14px}
.tail{gap:7px}.tail button{padding:9px 12px}.tail span{min-width:65px}.tile strong{font-size:18px}}
</style></head>
<body><main><header><div><div class="kicker">Below the Surface &nbsp; / &nbsp; The Uncharted Depths</div>
<h1>Field plates</h1></div><div class="idx" id="totals"></div></header>
<nav aria-label="Collection"><button data-tab="world">In the world</button><button data-tab="workshop">Imported models</button>
<button data-tab="wildlife">Sea life &amp; relics</button><button data-tab="revised">Before &amp; after</button></nav>
<p id="about"></p><div class="row"><input id="search" type="search" placeholder="Search by model, species or material" aria-label="Search">
<select id="family" aria-label="Family"></select><button id="angle">Reverse view</button><span class="muted" aria-live="polite" id="count"></span></div>
<div id="grid"></div><div class="tail"><button id="first">First</button><button id="prev">Back</button><span id="page"></span>
<button id="next">Next</button><button id="last">Last</button></div>
<footer>Generated locally from Unity. Open a plate to inspect it. Use the arrow keys to move between plates, V for the other side and Esc to close.
 The isolated views use controlled lighting. Some files hold whole sets arranged here for inspection. In-game scale, effects and weather vary.</footer></main>
<dialog id="modal"><div class="spread"><div><div class="kicker" id="kind"></div><h2 id="heading"></h2></div>
<button id="close" aria-label="Close">×</button></div>
<div id="viewer"></div><p id="hint"></p><div id="measure"></div><div class="source" id="path"></div>
<div class="tail"><button id="back">Previous</button><button id="flip">Reverse view</button><button id="advance">Next</button></div>
</dialog>
<script>
const data=/*PLATES*/, $=id=>document.getElementById(id), modal=$('modal'), size=24;
const notes={
 world:"Open a game view or use the group menu to compare ship finishes, weather and shorelines.",
 workshop:"Explore the imported models in two views. Shared libraries show their parts side by side. The size readout for those files describes the layout on this page.",
 wildlife:"The in-game sculptor built each offshore fish. This collection also includes the six coastal fish, whales, dolphins and the relics found at guardian sites.",
 revised:"Compare views that differ from the earlier capture. Lighting, movement and camera settings can also change a picture."
};
const section=t=>data.filter(d=>t==='revised'?d.changed:d.section===t);
$('totals').textContent=section('workshop').length+' imports   /   '+section('wildlife').length.toLocaleString()+' field specimens';
let tab='world',page=0,results=[],flipped=false,selected=0;
function elem(type,cls,value){
 const e=document.createElement(type); if(cls)e.className=cls;if(value!==undefined)e.textContent=value;return e;
}
function img(d,old=false){
 const im=elem('img');im.alt=(old?'Earlier ':'')+d.name;
 im.src=d.section==='world'?(old?d.earlier:d.file):d.file+(old?'old':'')+(flipped?'b':'a')+'.jpg';
 return im;
}
function open(i){
 selected=i;const d=results[i],w=d.section==='world',v=$('viewer');v.replaceChildren();v.classList.toggle('duo',!!d.changed);
 $('kind').textContent=d.group+'  /  '+(i+1)+' of '+results.length;$('heading').textContent=d.name;
 function show(old,txt){let f=elem('figure');if(txt)f.append(elem('figcaption','label',txt));f.append(img(d,old));v.append(f)}
 if(d.changed)show(true,'Earlier');show(false,d.changed?'Current':'');
 $('hint').textContent=d.material;
 $('measure').textContent=w?'':d.count[0]+' '+(d.count[0]===1?'mesh':'meshes')+'   ·   '+d.count[1].toLocaleString()+' vertices   ·   '+d.count[2].toLocaleString()+' triangles   ·   '+d.bounds+' m';
 $('path').textContent=w?'':d.section==='workshop'?d.source:'';
 $('flip').hidden=w;$('flip').textContent=flipped?'Primary view':'Reverse view';
 $('back').disabled=i===0;$('advance').disabled=i===results.length-1;
 if(!modal.open)modal.showModal();modal.scrollTop=0;
}
function render(){
 const g=$('grid');g.replaceChildren();g.className=tab;
 let first=page*size,last=Math.min(results.length,first+size);
 for(let i=first;i<last;i++){
   const d=results[i],b=elem('button','tile');b.append(img(d),elem('span','label',d.group),elem('strong','',d.name));
   if(d.changed)b.append(elem('span','badge','Compare'));b.onclick=()=>open(i);g.append(b);
 }
 if(!results.length)g.append(elem('p','','No matching plates. Try a different word or group.'));
 $('count').textContent=results.length.toLocaleString()+' plates';
 $('first').disabled=$('prev').disabled=!page;$('next').disabled=$('last').disabled=last===results.length;
 $('page').textContent=results.length?(page+1)+' / '+Math.ceil(results.length/size):'0 / 0';
 $('angle').hidden=tab==='world';$('angle').textContent=flipped?'Primary view':'Reverse view';
}
function filter(){
 const term=$('search').value.trim().toLowerCase().split(/\s+/),group=$('family').value;
 results=section(tab).filter(d=>(!group||d.group===group)&&term.every(q=>[d.name,d.group,d.source,d.material].join(' ').toLowerCase().includes(q)));
 page=0;render()
}
function choose(t){
 tab=t;flipped=false;
 document.querySelectorAll('[data-tab]').forEach(b=>{b.classList.toggle('active',t===b.dataset.tab);b.setAttribute('aria-pressed',String(t===b.dataset.tab))});
 $('about').textContent=notes[t];$('search').value='';
 const select=$('family');select.replaceChildren(new Option('All groups',''));
 [...new Set(section(t).map(d=>d.group))].sort().forEach(k=>select.add(new Option(k,k)));filter();
}
function jump(n){page=n;render();$('about').scrollIntoView({block:'start'})}
function flip(){flipped=!flipped;if(modal.open)open(selected);else render()}
$('search').oninput=filter;$('family').onchange=filter;$('angle').onclick=$('flip').onclick=flip;
$('first').onclick=()=>jump(0);$('last').onclick=()=>jump(Math.ceil(results.length/size)-1);
$('next').onclick=()=>jump(page+1);$('prev').onclick=()=>jump(page-1);
$('back').onclick=()=>open(selected-1);$('advance').onclick=()=>open(selected+1);
$('close').onclick=()=>modal.close();
modal.onclose=()=>{page=Math.floor(selected/size);render();$('grid').children[selected%size]?.focus({preventScroll:true})};
modal.onkeydown=e=>{
 if(e.key==='ArrowRight'&&selected+1<results.length)open(selected+1);
 if(e.key==='ArrowLeft'&&selected>0)open(selected-1);
 if(e.key.toLowerCase()==='v'&&tab!=='world')flip()
};
document.querySelectorAll('[data-tab]').forEach(b=>b.onclick=()=>choose(b.dataset.tab));
choose(tab)
</script></body></html>'''


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("captain", "visitor", "destination"):
        parser.add_argument(key, type=Path)
    for key in ("prior", "fish", "animals", "voyage", "paint", "helm", "lodge", "compass", "coast", "comparison"):
        parser.add_argument("--"+key, type=Path)
    parser.add_argument("--studio", default="Studio")
    parser.add_argument("--fauna", default="Fauna")
    parser.add_argument("--garden", default="Garden")
    build(parser.parse_args())
