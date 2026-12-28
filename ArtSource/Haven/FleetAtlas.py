"""Validate and publish the isolated Shipwright contact sheets for offline use.

Use Python 3.10+ with numpy and Pillow. Run this on the AllHulls directory
created with -AllFinishes. Filenames and ID ordering come from PaintCheck.
"""
import argparse
import csv
import hashlib
import json
from pathlib import Path
import shutil

import numpy as np
from PIL import Image


def inspect(source):
    """Require a complete, distinct set of previews, with room around every hull."""
    with (source / "Catalog.tsv").open(encoding="utf-8-sig", newline="") as f:
        rows = list(csv.reader(f, delimiter="\t"))
    if len(rows) != 23000:
        raise ValueError(f"Expected 23,000 entries, found {len(rows)}")
    boats, designs, evidence = [], [], []
    for number in range(1, 24):
        seen = {}
        shape = None
        first = (number - 1) * 1000
        name = rows[first][1]
        boats.append(name)
        for case in range(10):
            filename = f"H{number:02}C{case:02}.png"
            with Image.open(source / filename) as sheet:
                if sheet.size != (3840, 1920) or sheet.mode != "RGBA":
                    raise ValueError(f"Unexpected format for {filename}")
                tiles = np.asarray(sheet).reshape(10, 192, 10, 384, 4).transpose(0, 2, 1, 3, 4)
                tiles = tiles.reshape(100, 192, 384, 4)
            if shape is None:
                shape = tiles[0, :, :, 3].copy()
                y, x = np.where(shape > 32)
                if len(x) < 800 or min(x.min(), y.min(), 383 - x.max(), 191 - y.max()) < 1:
                    raise ValueError(f"Empty or clipped hull in {filename}")
            if not np.all(tiles[:, :, :, 3] == shape):
                raise ValueError(f"Changing silhouette in {filename}")
            if ((tiles[..., 0] >= 250) & (tiles[..., 1] <= 3) & (tiles[..., 2] >= 250)).sum() > 20:
                raise ValueError(f"Check for missing shader in {filename}")
            for pos, tile in enumerate(tiles):
                i = case * 100 + pos
                tier, boat, ident, *style = rows[first + i]
                if (tier, boat, ident) != (str(number), name, str(i + 1)) or len(style) != 4:
                    raise ValueError(f"Out of sequence entry in {filename} at {pos}")
                if number == 1:
                    designs.append(style)
                elif designs[i] != style:
                    raise ValueError(f"Finish label changed on {name} for {ident}")
                fingerprint = hashlib.sha256(tile).digest()
                if fingerprint in seen:
                    raise ValueError(f"Identical previews on {name}, {seen[fingerprint]} and {ident}")
                seen[fingerprint] = ident
        evidence.append((name, len(seen), len(x), int(x.min()), int(y.min()), int(x.max()), int(y.max())))
        print(f"{name}  {len(seen):,} previews  {len(x):,} covered pixels", flush=True)
    if len({tuple(d[:2]) for d in designs}) != 1000 or len(set(boats)) != 23:
        raise ValueError("Ambiguous display names")
    return boats, designs, evidence


def build(source, output):
    boats, designs, evidence = inspect(source)
    output.mkdir(parents=True, exist_ok=True)
    for number in range(1, 24):
        for case in range(10):
            image = source / f"H{number:02}C{case:02}.png"
            if image.resolve().parent != output.resolve():
                shutil.copyfile(image, output / image.name)
    with (output / "coverage.csv").open("w", encoding="utf-8", newline="") as f:
        writer = csv.writer(f)
        writer.writerow(("Hull", "Unique previews", "Covered pixels", "Left", "Top", "Right", "Bottom"))
        writer.writerows(evidence)
    data = json.dumps([boats, designs], ensure_ascii=False, separators=(",", ":")).replace("<", "\\u003c")
    (output / "index.html").write_text(PAGE.replace("__CATALOG__", data), encoding="utf-8")


PAGE = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Shipwright • Below the Surface</title>
<style>
:root{color-scheme:dark;--sea:#081e24;--ink:#f8efdf;--foam:#aed3d0;--gold:#ebb86f;--line:#365961}
*{box-sizing:border-box}body{margin:0;background:var(--sea);color:var(--ink);font:16px/1.5 system-ui,sans-serif}
main,header{width:min(1350px,92%);margin:auto}header{padding:34px 0 20px;border-bottom:1px solid var(--line)}
.row,nav,.notes{display:flex;align-items:center;gap:12px;flex-wrap:wrap}.edge{justify-content:space-between}
small,label,.micro{font:bold 12px/1.5 ui-monospace,monospace;letter-spacing:1.5px;text-transform:uppercase;color:var(--gold)}
h1,h2,h3,p{margin:0}h1,h2,h3{font-family:Georgia,serif;font-weight:500}
h1{font-size:clamp(38px,5vw,62px);line-height:1.1;margin-top:5px}
h2{font-size:clamp(26px,3vw,44px);line-height:1.12;margin:9px 0}h3{font-size:28px}
p,footer{color:var(--foam)}button,input,select{font:inherit;color:var(--ink);border:1px solid #56767c;border-radius:6px;
padding:9px 12px;background:#102e35;min-height:44px;cursor:pointer}input{cursor:text;width:min(100%,280px)}
button:hover,select:hover{border-color:var(--gold);background:#193942}
:focus-visible{outline:3px solid #99e3d7;outline-offset:3px}select{min-width:175px}
label{display:block;margin-bottom:5px}nav{align-items:end;margin:22px 0}
#compare{margin-left:auto}#compare[aria-pressed=true]{background:var(--gold);color:#092025}
#hero{display:grid;grid-template-columns:1.55fr 1fr;align-items:stretch;border:1px solid var(--line);border-radius:12px;
overflow:hidden;background:#102c34}.stage{min-width:0;display:grid;align-items:center;position:relative;
background:linear-gradient(#88cccb0b 1px,transparent 1px),linear-gradient(90deg,#88cccb0b 1px,transparent 1px),radial-gradient(ellipse,#426066 0%,#173d46 56%,#112f38);
background-size:36px 36px,36px 36px,auto;padding:12px 18px 30px}
#views{display:grid;align-items:stretch;min-width:0}#views.dual{grid-template-columns:1fr 1fr}
.mark{position:absolute;bottom:11px;left:17px;color:#e2ede9;letter-spacing:1.6px}
.hull{aspect-ratio:2;width:100%;background-size:1000% 1000%;background-repeat:no-repeat;filter:drop-shadow(0 7px 8px #0215206b)}
#details{padding:clamp(20px,3vw,44px);align-self:center}#explain{margin:9px 0 21px}
.notes{font-size:14px;gap:8px}#grade{background:#253f44;border:1px solid #557981;padding:2px 10px;border-radius:20px}
#odds{color:#deccb1}.move{margin-top:19px}.move button{flex:1}
#searchbar{margin:32px 0 15px}#grid{display:grid;gap:12px;grid-template-columns:repeat(auto-fill,minmax(min(202px,100%),1fr))}
.card{text-align:left;min-width:0;padding:0 0 12px;overflow:hidden}.card span{display:block;padding:0 12px}
.card .hull{background-color:#1a3e46;margin-bottom:10px;filter:none}.card .micro{letter-spacing:.7px;font-size:11px;margin-bottom:4px}
.card[aria-pressed=true]{border-color:var(--gold);box-shadow:0 0 0 1px var(--gold);background:#2f413b}
footer{padding:25px 0 46px;font-size:14px}a{color:var(--gold)}#counter{margin-left:auto}
@media(max-width:900px){#hero{grid-template-columns:1fr}#details{padding:18px}#compare{margin-left:0}}
@media(max-width:620px){nav>div,#compare,input,select{width:100%}nav>div .row{display:grid;grid-template-columns:44px 1fr 44px;gap:6px}
select{min-width:0}#views.dual{grid-template-columns:1fr}#grid{grid-template-columns:repeat(2,1fr);gap:10px}
.card{font-size:14px}.card span{padding:0 8px}header{padding-top:20px}#counter{margin:0}small{font-size:11px}}
</style></head>
<body id="top"><header class="row edge"><div><small>Below the Surface &nbsp; / &nbsp; The Uncharted Depths</small>
<h1>Shipwright</h1></div><div><small>Offline paint catalog</small><p>23 hulls &nbsp; • &nbsp; 1,000 finishes</p></div></header>
<main><nav aria-label="Select a hull and a case">
<div><label for="ship">Hull</label><div class="row"><button id="prev" aria-label="Previous hull">←</button>
<select id="ship"></select><button id="next" aria-label="Next hull">→</button></div></div>
<div><label for="chest">Case</label><select id="chest"></select></div>
<button id="compare" aria-pressed="false">Compare hulls</button></nav>
<section id="hero"><div id="views"></div><div id="details" aria-live="polite">
<small id="serial"></small><h2 id="label"></h2><div class="notes"><span id="grade"></span><span id="odds"></span></div>
<p id="explain">Switch hulls to keep this finish. Compare two boats to see how the engraving fits each one.</p>
<div class="row move"><button id="back">← Finish</button><button id="forward">Finish →</button></div></div></section>
<div class="row" id="searchbar"><h3 id="caseTitle"></h3><span id="counter"></span>
<input id="search" type="search" placeholder="Find a motif, seal or grade" aria-label="Filter this case"></div>
<div id="grid"></div><footer class="row edge"><span>Shop camera captures from Unity. Viewing the catalog uses no Keelmarks.</span>
<a href="#top">Back to the shipwright ↑</a></footer></main><script>
const [boats,designs]=__CATALOG__;
const by=id=>document.getElementById(id),pad=n=>String(n).padStart(2,'0');
const make=(tag,style='',text='')=>{const e=document.createElement(tag);e.className=style;e.textContent=text;return e;};
const cases=designs.filter((_,i)=>i%100===0).map(d=>d[0]);
boats.forEach((b,i)=>by('ship').add(new Option(pad(i+1)+'   '+b,i)));
cases.forEach((s,i)=>by('chest').add(new Option(s,i)));
let ship=0, id=99, other=null, last='';
const start=location.hash.match(/^#([0-9]+)-([0-9]+)$/);
if(start && start[1]>=1 && start[1]<=23 && start[2]>=1 && start[2]<=1000){ship=start[1]-1;id=start[2]-1;}
function picture(i,h){
  const pane=make('div','hull'),x=i%10, y=Math.floor(i/10)%10;
  pane.style.backgroundImage='url(H'+pad(h+1)+'C'+pad(Math.floor(i/100))+'.png)';
  pane.style.backgroundPosition=x*100/9+'% '+y*100/9+'%';
  return pane;
}
function view(h){
  const stage=make('div','stage');
  stage.append(picture(id,h),make('small','mark',pad(h+1)+'  /  '+boats[h]));
  return stage;
}
function refresh(){
  const c=Math.floor(id/100), info=designs[id];
  by('ship').value=ship;by('chest').value=c;
  by('views').replaceChildren(view(ship));
  const dual=other!==null;
  if(dual)by('views').append(view(other));
  by('views').classList.toggle('dual',dual);
  by('compare').setAttribute('aria-pressed',dual);
  by('compare').textContent=dual?'Unpin '+boats[other]:'Compare hulls';
  by('serial').textContent=info[0]+'   /   № '+String(id+1).padStart(4,'0');
  by('label').textContent=info[1];by('grade').textContent=info[2];by('odds').textContent=info[3]+' per roll in this case';
  by('caseTitle').textContent=info[0];
  by('explain').textContent=dual?'Choose another hull to compare it with '+boats[other]+'. Changing the finish updates both views.':
    'Switch hulls to keep this finish. Compare two boats to see how the engraving fits each one.';
  const key=by('search').value.trim().toLowerCase(), stamp=ship+'-'+c+'-'+key;
  const grid=by('grid');
  if(last!==stamp){
    grid.replaceChildren(); last=stamp;
    for(let i=c*100;i<(c+1)*100;i++){
      const d=designs[i], text=(d[1]+' '+d[2]+' '+(i+1)).toLowerCase();
      if(!key.split(' ').every(word=>text.includes(word)))continue;
      const b=make('button','card');b.dataset.id=i;
      b.append(picture(i,ship),make('span','micro','№ '+(i+1)+' · '+d[2]),make('span','',d[1]));
      b.onclick=()=>{id=i;refresh();by('hero').scrollIntoView({block:'center'});by('back').focus({preventScroll:true});};
      grid.append(b);
    }
    by('counter').textContent=grid.childElementCount+' of 100';
    if(!grid.childElementCount)grid.append(make('p','','Try another motif, seal or grade.'));
  }
  grid.querySelectorAll('button').forEach(b=>b.setAttribute('aria-pressed',Number(b.dataset.id)===id));
  try{history.replaceState(null,'','#'+(ship+1)+'-'+(id+1));}catch(e){}
}
function move(offset){
  ship=(ship+boats.length+offset)%boats.length;
  if(ship===other)ship=(ship+boats.length+offset)%boats.length;
  refresh();
}
by('ship').onchange=e=>{const before=ship;ship=Number(e.target.value);if(ship===other)other=before;refresh();};
by('chest').onchange=e=>{id=Number(e.target.value)*100+id%100;refresh();};
by('compare').onclick=()=>{if(other===null){other=ship;move(1);}else{other=null;refresh();}};
by('prev').onclick=()=>move(-1);by('next').onclick=()=>move(1);
by('back').onclick=()=>{id=(id+999)%1000;refresh();};
by('forward').onclick=()=>{id=(id+1)%1000;refresh();};
by('search').oninput=refresh;
refresh();
</script></body></html>"""


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path, help="Library/Shipwright/AllHulls from the isolated run")
    parser.add_argument("output", type=Path, help="An offline directory outside the project")
    args = parser.parse_args()
    build(args.source, args.output)
