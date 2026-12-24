from pathlib import Path
import numpy as np, json,re,zipfile,xml.etree.ElementTree as e
from scipy.ndimage import zoom,gaussian_filter
from PIL import Image,ImageDraw,ImageFont
out=Path('Assets/BelowTheSurface/Resources/LastSignal')
def story(path):
 d=e.fromstring(zipfile.ZipFile(path).read('word/document.xml'))
 scenes=[]
 for p in d.findall('.//{*}p'):
  line=''.join(t.text or '' for t in p.findall('.//{*}t'))
  m=re.match(r'^(\d\d):(\d\d).(\d\d):(\d\d)',line)
  if not m:continue
  a,b,c,f=map(int,m.groups());start=a*60+b;end=c*60+f
  if not start:
   i=len(scenes)
   scenes.append(dict(id=['intro','signal','wreckage','beyond_science','truth','finale'][i],tier=[1,4,8,12,16,20][i],cues=[]))
  s=scenes[-1];s['duration']=end
  quotes=re.findall('“([^”]+)”',line.split('Objective:')[0])
  if 'Objective:' in line:quotes=re.findall('“([^”]+)”',line)
  span=end-start
  for j,q in enumerate(quotes):
   label='Father'
   if line[11:].strip().startswith('Radio:'):label='Meridian'
   if 'Objective:' in line and line.index(q)>line.index('Objective:'):label='Expedition'
   if 'Subtitle:' in line and j==0:label=''
   bits=re.split(r'(?<=[.?!]) +',q)
   for bit in bits:
    length=span*(len(bit)+1)/sum(len(x)+1 for x in quotes)
    s['cues'].append(dict(at=start,until=start+length,speaker=label,text=bit))
    start+=length
 assert len(scenes)==6
 (out/'Script.json').write_text(json.dumps(dict(scenes=scenes),indent=2))
if __name__=='__main__':
 import sys
 if '--textures-only' not in sys.argv:story(sys.argv[1])
 np.random.seed(941)
 N=1024
 y,x=np.mgrid[:N,:N]
 def noise(h,w):return zoom(np.random.randn(h,w),(N/h,N/w),mode='grid-wrap')
 for kind in ['Oak','Alloy','Canvas','Paper','Portrait','Chart','Letter','Dial','Hull']:
  grain=noise(N,N)
  cloud=noise(8,8)+.6*noise(29,29)+.3*noise(85,85)
  groove=np.zeros_like(x,float)
  im=Image.new('RGB',(N,N),'white');d=ImageDraw.Draw(im)
  ink='#463333'
  def text(px,py,msg,size,color=ink):d.text((px,py),msg,font=ImageFont.truetype('C:/Windows/Fonts/georgiab.ttf',size),fill=color)
  if kind=='Oak':
   veins=np.sin(.36*y+cloud*2+noise(120,6))
   groove=(veins>.8)*.48+noise(360,8)*.23
  if kind in ['Alloy','Hull']:
   scratch=Image.new('L',im.size);pen=ImageDraw.Draw(scratch)
   for _ in range(1900):
    a,b=np.random.randint(N,size=2);pen.line((a,b,a+np.random.randint(4,60),b+np.random.randint(-12,12)),np.random.randint(60,255),1)
   groove=np.asarray(scratch)/255+np.maximum(0,cloud-1.4)*.32
  if kind=='Canvas':groove=.15*(np.cos(y*1.2)+np.cos(x*1.2))+.22*np.sin((x+y)*.4)
  if kind=='Portrait':
   def shape(c,*p):d.polygon(p,c)
   def stroke(c,w,*p):d.line(p,c,w,joint='curve')
   def oval(c,x,y,w,h):d.ellipse((x-w,y-h,x+w,y+h),c)
   hat='#243943';shade='#813e27';coat='#da762c';gold='#f5b653';sea='#397681'
   d.rectangle((46,46,978,895),'#f6ba79')
   oval('#fff2c1',677,332,157,157)
   for i in range(4):stroke('#ffd992',9,(135+i*183,137+55*i),(250+i*183,137+55*i))
   shape('#998178',(46,466),(46,228),(186,333),(276,306),(560,465),(761,368),(916,396),(978,346),(978,483))
   d.rectangle((46,457,978,895),sea)
   for a in range(180):
    b,c=np.random.randint(46,916),np.random.randint(480,887)
    stroke('#ffc885' if abs(b-640)<82+(c-460)*.28 else '#70a3a0',4,(b,c),(b+46,c))
   shape(hat,(730,488),(792,438),(882,420),(978,440),(978,493))
   shape('#ffeece',(819,442),(836,316),(865,316),(878,439))
   for h in (332,381):d.rectangle((833-(h-332)//8,h,867+(h-332)//8,h+21),'#b74b2c')
   d.rectangle((827,271,872,315),hat);d.rectangle((834,279,864,302),'#fff7b4')
   shape('#bf4c31',(818,271),(850,239),(883,271))
   stroke(hat,10,(814,314),(886,314))
   for xx,yy in [(615,201),(735,163),(682,132),(549,298)]:
    stroke(hat,5,(xx-21,yy-5),(xx-5,yy),(xx,yy+7),(xx+8,yy-1),(xx+24,yy-7))
   # The captain and his child at the rail.
   oval(ink,339,373,121,143);oval('#d98852',419,384,62,94)
   shape('#e29657',(461,348),(501,412),(455,421))
   shape(ink,(304,388),(426,420),(475,406),(463,490),(425,516),(311,482))
   oval(ink,461,365,6,10);oval('#e59656',382,383,21,30)
   oval(hat,333,267,146,73)
   shape('#101f2f',(229,267),(447,254),(475,300),(531,321),(520,335),(216,325))
   stroke(gold,9,(221,303),(387,296),(472,287));oval(gold,422,275,13,15)
   shape(shade,(112,895),(137,611),(184,550),(289,493),(447,520),(614,687),(517,895))
   shape(coat,(154,895),(167,603),(222,551),(329,512),(406,539),(468,618),(435,895))
   shape(gold,(178,575),(277,513),(431,533),(521,602),(396,569),(258,573))
   shape(sea,(228,467),(313,491),(457,482),(471,545),(406,568),(223,521))
   stroke(hat,13,(235,504),(348,537),(464,520))
   stroke(shade,26,(241,555),(273,700),(272,895));stroke(gold,6,(233,560),(266,705),(264,895))
   oval(ink,632,610,88,96);oval('#de8955',564,611,35,55);oval(ink,542,608,5,8)
   oval('#b8462c',631,545,94,55)
   d.rounded_rectangle((526,544,735,589),19,'#db5734')
   for i in range(11):stroke('#f48c4b',4,(543+17*i,552),(550+17*i,580))
   oval('#ffdf91',642,487,22,21)
   shape(hat,(471,895),(489,744),(565,667),(691,675),(785,756),(821,895))
   shape('#3f8a8e',(554,895),(554,714),(615,689),(749,732),(778,895))
   stroke('#f1c584',20,(539,662),(677,695),(711,686))
   stroke(shade,97,(409,609),(457,700),(553,742),(757,760))
   stroke(coat,72,(408,603),(467,687),(564,721),(753,744))
   stroke(gold,12,(431,607),(488,681),(571,710),(729,725))
   stroke(hat,25,(690,712),(679,792));oval('#ec9959',765,744,56,26)
   for k in range(3):stroke(shade,4,(762,740+k*9),(817-k*5,743+k*9))
   text(220,906,'Our first voyage',67)
  if kind=='Letter':
   for i,t in enumerate(['My little explorer,','','I found something beneath','these waters that I couldn’t','explain. Whatever you choose','to do, don’t let fear decide','how far you go.','','                  Love, Dad']):text(72,80+99*i,t,51)
  if kind=='Chart':
   for i in range(45,980,47):
    d.line((i,170,i,960),'#967d66');d.line((45,i+150,980,i+150),'#967d66')
   text(68,58,'LAST KNOWN SIGNAL',68)
   for i in range(14):d.line([(a,240+30*i+int(72*np.sin(a*.009+i*.16)+.19*a)) for a in range(48,976)],ink,3)
   d.ellipse((598,603,736,741),outline='#bd3925',width=10);text(175,834,'MERIDIAN    /    19',51)
  if kind=='Dial':
   d.rectangle((0,0,N,N),'#151d23')
   for i in range(31):d.line((60+i*30,300,60+i*30,540 if i%5==0 else 420),'#efc789',7)
   text(67,58,'MARINE   •   HF',99,'#ffd887');text(60,612,'2   4   6   8   10   12',91,'#ffd887')
  if kind=='Hull':
   d.rectangle((0,0,N,N),'#253f49');text(39,355,'MERIDIAN',148,'#ffefd1')
  arr=np.asarray(im)/255
  h=.07*grain+.18*cloud-groove
  if kind in ('Chart','Hull','Letter','Portrait','Dial'):h+=arr[:,:,0]*.32
  ao=np.clip(1-.29*np.maximum(0,gaussian_filter(h,4)-h),0,1)
  rgb=arr*np.clip(.89+.052*cloud+.047*grain-.32*groove,.21,1.2)[:,:,None]
  dy,dx=np.gradient(h)
  rough=np.clip((.38 if kind in ['Alloy','Hull'] else .72)+.074*cloud+.1*grain+.25*groove,.14,1)
  for suffix,data in [('Color',rgb),('Detail',np.dstack([.5-dx,.5+dy,ao,rough]))]:
   Image.fromarray(np.uint8(np.clip(data,0,1)*255)).save(out/(kind+suffix+'.png'))


