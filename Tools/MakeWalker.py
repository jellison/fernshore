"""Create the hand-authored on-foot traveler in Art/Walker.glb.
Run with Python 3 and NumPy. No downloaded models, textures or generated raster assets.
Coordinates are in metres, +Y up and -Z forward.
"""
import json, math, struct, functools
from pathlib import Path
import numpy as np
from math import sin, cos, pi
rng = np.random.default_rng(191)
V=np.array
@functools.lru_cache(None)
def paint(h):
    rgb=np.array(list(bytes.fromhex(h)))/255.
    return np.where(rgb<.04045,rgb/12.92,((rgb+.055)/1.055)**2.4)
def col(c): return paint(c) if isinstance(c,str) else c
def clamp(t): return min(1.,max(0.,t))
def mix(a,b,t): return col(a)*(1-clamp(t))+col(b)*clamp(t)
def unit(a): return a/max(1e-7,np.linalg.norm(a))
def vec(t): return V(t,dtype=float)
def normal(a):
    return a/np.maximum(1e-8,np.linalg.norm(a,axis=-1,keepdims=True))
def proportion(v):
    # Shape the head, hips and shoulders in bind space. Applying the same
    # change to every joint preserves limb lengths measured by the runtime.
    a=vec(v)
    crown=np.clip((a[...,1]-2.94)/.09,0,1)
    a[...,0]*=.875-.17*crown
    a[...,2]=-.21+(a[...,2]+.21)*(.934-.082*crown)
    a[...,1]-=.028*np.clip((a[...,1]-2.944)/.34,0,1)
    return a
doc={"asset":{"version":"2.0","generator":"Cape / original field model"},"scene":0,
     "scenes":[{"nodes":[0]}],"nodes":[],"materials":[],"meshes":[],"accessors":[],"bufferViews":[]}
binary=bytearray()
def accessor(a,data_type):
    start=len(binary)
    if data_type=='color':
        q=(np.clip(np.c_[a,np.ones(len(a))],0,1)*255+.5).astype('u1')
        d={"type":"VEC4","componentType":5121,"normalized":True}
    else:
        q=np.array(a,dtype='<f4')
        d={"type":"VEC3","componentType":5126}
        if data_type=='position':
            d.update(min=q.min(axis=0).tolist(),max=q.max(axis=0).tolist())
    binary.extend(q.tobytes())
    d.update(bufferView=len(doc["bufferViews"]),count=len(q))
    doc["bufferViews"].append({"buffer":0,"byteOffset":start,"byteLength":len(binary)-start,"target":34962})
    doc["accessors"].append(d)
    return len(doc["accessors"])-1
for name,rough,metal in [('Stonepaint',.88,0),('Polished',.21,0),('Brass',.42,.45)]:
    doc["materials"].append(dict(name=name,pbrMetallicRoughness=dict(roughnessFactor=rough,metallicFactor=metal)))
class Group:
    def __init__(self,name,origin=(0,0,0),parent=None):
        self.name=name; self.origin=proportion(origin); self.index=len(doc['nodes']); self.tris={}
        self.node=dict(name=name,translation=(self.origin-(parent.origin if parent else 0)).tolist())
        doc['nodes'].append(self.node); groups.append(self)
        if parent: parent.node.setdefault('children',[]).append(self.index)
    def geom(self,p,f,c,smooth=.69,grain=.033,mat=0):
        p=proportion(p); f=V(f); c=V(c)
        grain*=.6; smooth=min(.94,smooth+.084)
        tri=p[f]
        n=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
        valid=np.linalg.norm(n,axis=1)>1e-9
        f=f[valid]; tri=tri[valid]; n=normal(n[valid])
        vn=np.zeros_like(p)
        for i in range(3): np.add.at(vn,f[:,i],n)
        normals=normal(smooth*normal(vn)[f]+(1-smooth)*n[:,None,:])
        colors=c[f]*(1+rng.uniform(-grain,grain,(len(f),1,1)))
        self.tris.setdefault(mat,[]).append((tri-self.origin,normals,colors))
    def finalize(self):
        if not self.tris: return 0
        primitives=[]; count=0
        for mat,geo in self.tris.items():
            pos,norm,color=[np.concatenate(arr,axis=0).reshape(-1,3) for arr in zip(*geo)]
            count+=len(pos)//3
            primitives.append(dict(material=mat,attributes=dict(POSITION=accessor(pos,'position'),NORMAL=accessor(norm,'normal'),COLOR_0=accessor(color,'color'))))
        self.node['mesh']=len(doc['meshes'])
        doc['meshes'].append(dict(name=self.name,primitives=primitives))
        return count
groups=[]
def loft(g,rows,c,n=14,axis='z',sm=.76,grain=.026,mat=0,square=1.0):
    # Rows specify the world-space center, side radius and second radius.
    p=[]; f=[]; colors=[]
    xyz=vec([r[:3] for r in rows])
    for i,row in enumerate(rows):
        center=xyz[i]
        if axis=='follow': t=unit(xyz[min(len(rows)-1,i+1)]-xyz[max(0,i-1)])
        elif axis=='z': t=vec([0,0,1])
        elif axis=='down': t=vec([0,-1,0])
        elif axis=='up': t=vec([0,1,0])
        else: t=unit(vec(axis))
        a=vec((1,0,0)) if abs(t[0])<.85 else vec((0,1,0))
        b=unit(np.cross(t,a)); a=unit(np.cross(b,t))
        for j in range(n):
            theta=2*pi*j/n
            u=math.copysign(abs(sin(theta))**square,sin(theta)); v=math.copysign(abs(cos(theta))**square,cos(theta))
            point=center+a*u*row[3]+b*v*row[4]
            p.append(point)
            color=col(c(i,u,v,point) if callable(c) else c)
            colors.append(color)
            q=i*n+j; r=i*n+(j+1)%n
            if i>0:
                if (i+j)%2:f.extend(((q-n,q,r),(q-n,r,r-n)))
                else:f.extend(((q-n,q,r-n),(q,r,r-n)))
    for end in (0,len(rows)-1):
        ix=len(p); p.append(xyz[end]); colors.append(V(colors[end*n:end*n+n]).mean(axis=0))
        for j in range(n):
            u=end*n+j; v=end*n+(j+1)%n
            f.append((ix,u,v) if not end else (ix,v,u))
    g.geom(p,f,colors,sm,grain,mat)
def orb(g,p,rad,c,n=14,sm=.80,mat=0):
    x,y,z=p; w,h,d=rad
    rows=[]
    for q in np.linspace(-pi*.497,pi*.497,n//2+1):
        rows.append((x,y,z+d*sin(q),w*cos(q),h*cos(q)))
    loft(g,rows,c,n,sm=sm,mat=mat)
def rod(g,a,b,w,c,n=8,w2=None,sm=.48,mat=0):
    d=unit(vec(b)-vec(a))
    w2=w if w2 is None else w2
    loft(g,[(*a,w,w),(*b,w2,w2)],c,n,tuple(d),sm=sm,mat=mat)
def pack(g,p,rad,c,roundness=.33):
    x,y,z=p; w,h,d=rad
    rows=[(x,y,z+d*t,w*r,h*r) for t,r in [(-1,.78),(-.83,.99),(.73,1),(1,.85)]]
    loft(g,rows,c,16,sm=.44,square=roundness)
def cord(g,pts,r,c,n=7,mat=0):
    for a,b in zip(pts,pts[1:]): rod(g,a,b,r,c,n,mat=mat)
def strip(g,points,c,sm=.3):
    p=[];f=[];cols=[]
    for i,(a,b) in enumerate(points):
        p.extend((vec(a),vec(b))); cols.extend((col(c),col(c)))
        if i:
            k=i*2;f.extend(((k-2,k,k-1),(k,k+1,k-1)))
    g.geom(p,f,cols,sm)
    g.geom(p,V(f)[:,::-1],cols,sm)
# To keep the two outfits identical, work in the seated model's frame and
# relocate the finished rig so its soles sit exactly on the ground.
base=Group('Walker',(0,1.542,-.21))
base.node['translation']=[0,0,0]
rider=Group('Spine',(0,2.437,-.17),base)
cloak=Group('Cape',(0,2.88,-.068),rider)
skin='af7556'; hair='362923'; wool='395b5b'; cloth='263b42'; boot='53392e'
leather='6d3f2b'; leatherlit='93593a'; bronze='cc9354'
pelvis=Group('Pelvis',(0,2.437,-.17),base)
orb(pelvis,(0,2.437,-.17),(.212,.139,.14),cloth)
loft(rider,[(0,2.4,-.174,.201,.151),(0,2.542,-.168,.175,.134),(0,2.575,-.17,.19,.149),
  (0,2.587,-.17,.163,.135),(0,2.616,-.17,.172,.136),(0,2.735,-.203,.201,.147),
  (0,2.812,-.202,.207,.144),(0,2.892,-.223,.209,.127),(0,2.942,-.225,.084,.082)],
  lambda i,u,v,p:mix('2d494a','487374',(.58+.32*sin(u*15))*(i!=3)),18,'up')
loft(pelvis,[(0,2.484,-.169,.199,.154),(0,2.558,-.17,.181,.148)],leather,12,'up')
pack(pelvis,(0,2.522,-.32),(.048,.036,.013),bronze)
rod(rider,(0,2.851,-.225),(0,3.032,-.224),.077,skin,10)
pack(pelvis,(.175,2.492,-.258),(.067,.061,.063),leather)
pack(pelvis,(.175,2.52,-.27),(.073,.038,.063),leatherlit)
orb(pelvis,(.175,2.51,-.337),(.011,.011,.005),bronze,8)
for side in (-1,1):
    def sp(x,y,z): return(side*x,y,z)
    suf='L' if side<0 else 'R'
    # Cuffed boots, fitted trousers, articulated knee and ankle.
    hip=sp(.096,2.437,-.171)
    knee=sp(.115,2.031,-.227)
    ankle=sp(.124,1.638,-.156)
    thigh=Group('Thigh'+suf,hip,pelvis)
    shin=Group('Shin'+suf,knee,thigh)
    foot=Group('Boot'+suf,ankle,shin)
    loft(thigh,[(*hip,.106,.116),(*sp(.102,2.352,-.174),.116,.131),(*sp(.104,2.292,-.187),.113,.119),
      (*sp(.11,2.15,-.208),.09,.094),(*sp(.11,2.125,-.208),.093,.088),
      (*sp(.11,2.107,-.218),.081,.085),(*sp(.11,2.08,-.218),.087,.092),(*knee,.073,.079)],
      lambda i,u,v,p:mix('20323a','314953',.54+.25*sin(12*u+2*v)+(-.28 if i in (3,5) else 0)),16,'down')
    cord(thigh,[sp(.211,2.347,-.174), sp(.218,2.292,-.187),sp(.20,2.151,-.206),sp(.186,2.054,-.219)],.004,'71614f',5)
    orb(shin,knee,(.077,.076,.08),cloth)
    loft(shin,[(*knee,.073,.08),(*sp(.117,1.91,-.192),.087,.085),(*sp(.122,1.833,-.165),.076,.084),(*ankle,.052,.054)],cloth,16,'down')
    loft(shin,[(*sp(.117,1.919,-.194),.095,.098),(*sp(.122,1.852,-.172),.09,.096),(*sp(.125,1.7,-.16),.056,.063),(*ankle,.068,.07)],boot,16,'down')
    rod(shin,sp(.117,1.924,-.194),sp(.119,1.879,-.186),.10,'bc8353',12,.096)
    rod(shin,sp(.124,1.706,-.156),sp(.124,1.682,-.156),.067,leatherlit,12)
    loft(foot,[(*sp(.124,1.595,-.331),.044,.019),(*sp(.124,1.603,-.305),.072,.032),
      (*sp(.124,1.605,-.262),.073,.036),(*sp(.124,1.625,-.186),.07,.054),
      (*sp(.124,1.625,-.121),.066,.057),(*sp(.124,1.618,-.078),.056,.047)],boot,12,square=.65)
    rod(foot,sp(.055,1.63,-.269),sp(.193,1.63,-.269),.006,'744e34',8)
    pack(foot,sp(.124,1.582,-.206),(.072,.008,.128),'845839')
    pack(foot,sp(.124,1.562,-.206),(.071,.020,.129),'342922')
    orb(foot,ankle,(.068,.066,.071),boot)
    for i in range(3):
        # Cross-laced gaiters and narrow back seam.
        y=1.746+i*.038
        z=-.23-.021*i
        for way in (-1,1):
            rod(shin,sp(.12+.033*way,y,z),sp(.12-.033*way,y+.036,z-.01),.005,'c78952',6)
    cord(shin,[sp(.124,1.703,-.09),sp(.12,1.782,-.086),sp(.117,1.873,-.076)],.006,'926144',6)
    # Layer short sleeves and hand wraps over articulated arms.
    top=sp(.214,2.846,-.215); elbow=sp(.287,2.564,-.172); wrist=sp(.297,2.342,-.259)
    arm=Group('Arm'+suf,top,rider)
    fore=Group('Fore'+suf,elbow,arm)
    orb(arm,top,(.087,.093,.101),wool)
    loft(arm,[(*top,.094,.089),(*sp(.25,2.75,-.196),.09,.084),(*sp(.26,2.676,-.186),.072,.074),
        (*sp(.268,2.644,-.186),.081,.081),(*elbow,.067,.063)],wool,14,'follow')
    rod(arm,sp(.274,2.617,-.18),elbow,.076,'497578',10)
    orb(fore,elbow,(.065,.065,.066),skin,10)
    loft(fore,[(*elbow,.062,.062),(*sp(.29,2.508,-.188),.073,.069),(*wrist,.041,.039)],skin,14,'follow')
    rod(fore,sp(.292,2.47,-.21),wrist,.064,leather,10,.05)
    rod(fore,sp(.292,2.476,-.207),sp(.292,2.45,-.218),.067,'b47343',10)
    for i in range(2):
        d=vec(wrist)-vec(elbow)
        start=vec(elbow)+d*(.647+i*.171)
        rod(fore,start,start+d*.044,.063-.005*i,'c89759',12)
    orb(fore,sp(.297,2.306,-.27),(.048,.076,.055),boot)
    orb(fore,sp(.269,2.32,-.299),(.024,.049,.025),leather)
    for k in range(4):
        orb(fore,sp(.29,2.266+.015*k,-.302+.018*k),(.043,.028,.021),leather,8)
    # The rider is mostly seen from behind. A woven motif remains visible at
    # chase-camera distance, even when the rider's upper body is in shadow.
    def shawl(u, t, relief=0):
        x=(.208+.064*t)*u
        y=2.91-.43*t-.049*u+.048*u*t
        z=-.055+.166*t**1.5+.026*sin(7*u+t*.6)-.045*u+.012*cos(21*u-t*1.8)*t+relief
        return sp(x,y,z)
    rows=[0,.29,.47,.69,.78,.83,.885,.923,1]
    palette=['984e32','994c30','92472c','92432b','cd955d','305553','d19d60','6e3420']
    for start,end,shade in zip(rows,rows[1:],palette):
        strip(cloak,[(shawl(u,start),shawl(u,end)) for u in np.linspace(0,1,15)],shade)
    cord(cloak,[shawl(1,t) for t in rows],.007,'dda057')
    strip(cloak,[(shawl(0,.265,.012),shawl(0,.36,.012)),
                 (shawl(.295,.462,.012),shawl(.182,.462,.012)),
                 (shawl(0,.67,.012),shawl(0,.563,.012))],'f6b460')
    # Split chevron motifs and hemstitching follow the cape's curved surface.
    for u0 in (.49,.78):
        strip(cloak,[(shawl(u0-.120,.522,.008),shawl(u0-.074,.522,.008)),
                       (shawl(u0,.693,.008),shawl(u0,.61,.008)),
                       (shawl(u0+.120,.522,.008),shawl(u0+.074,.522,.008))],'e8aa52')
    for k in range(8):
        u=.025+.122*k
        rod(cloak,shawl(u,.956,.005),shawl(u+.058,.956,.005),.0032,'f0b164',5)
head=Group('Head',(0,2.999,-.224),rider)
loft(head,[(0,2.964,-.242,.052,.06),(0,2.992,-.244,.097,.088),(0,3.035,-.236,.117,.098),
 (0,3.072,-.229,.125,.103),(0,3.1,-.225,.124,.104),(0,3.142,-.22,.124,.115),
 (0,3.186,-.223,.094,.083),(0,3.218,-.222,.043,.038)],
 lambda i,u,v,p:mix('885134','c38b67',.52+v*.3+.16*sin(i*2)),20,'up')
loft(head,[(0,3.09,-.309,.01,.014),(0,3.049,-.342,.017,.014),(0,3.042,-.329,.021,.019)],
     'b77858',10,'down')
rod(head,(-.028,3.016,-.33),(.028,3.016,-.33),.003,'7b4634',7)
rod(head,(-.02,3.008,-.33),(.02,3.008,-.33),.005,'b9715b',8)

orb(head,(0,3.129,-.189),(.132,.151,.119),hair,18)
orb(head,(0,3.204,-.223),(.111,.069,.104),hair)
orb(head,(0,3.246,-.112),(.086,.086,.098),hair,18)
loft(rider,[(0,2.839,-.212,.292,.177),(0,2.91,-.228,.256,.172),(0,2.997,-.226,.146,.122)],lambda i,u,v,p:mix('ac572a','d08238',v*.32+.44),12,'up')
loft(head,[(0,3.136,-.197,.139,.144),(0,3.176,-.197,.137,.137),(0,3.185,-.198,.13,.134)],'417775',18,'up')
loft(rider,[(0,2.863,-.217,.286,.179),(0,2.879,-.222,.281,.18)],'de943e',18,'up')
orb(rider,(.168,2.884,-.357),(.031,.031,.013),bronze,10,mat=2)
orb(rider,(.168,2.884,-.368),(.017,.017,.007),'477575',9)
for side in (-1,1):
    orb(head,sp(.047,3.086,-.32),(.021,.008,.007),'d7b697',10)
    orb(head,sp(.046,3.086,-.325),(.009,.008,.005),'301e18',10,mat=1)
    orb(head,sp(.045,3.089,-.330),(.002,.002,.002),'fff0bc',7)
    rod(head,sp(.028,3.104,-.328),sp(.072,3.111,-.318),.005,hair,7)

    orb(head,sp(.112,3.077,-.215),(.025,.03,.021),skin,8)
# Shaped side locks, cap seam, ear rings and the narrow wrap around the bun.
for side in (-1,1):
    loft(head,[(*sp(x,y,z),r,r*.85) for x,y,z,r in [(.103,3.158,-.271,.026),
          (.109,3.122,-.261,.023),(.109,3.092,-.247,.012),(.11,3.066,-.25,.003)]],
          '452b21',8,'down')
    orb(head,sp(.126,3.055,-.222),(.011,.014,.008),bronze,8,mat=2)
    pts=[sp(.134*sin(t),3.172+.003*cos(6*t),-.197+.14*cos(t)) for t in np.linspace(0,pi,11)]
    cord(head,pts,.005,'df9446',6)
    for dx in (.032,.058):
        r=.084 if dx<.04 else .068
        pts=[sp(dx,3.246+r*sin(t),-.112+r*1.120*cos(t)) for t in np.linspace(-1.14,1.66,9)]
        cord(head,pts,.008 if dx<.04 else .007,'573827',7)
rod(head,(0,3.191,-.118),(0,3.205,-.117),.089,'b87442',16)
# The mouthpiece is attached to the head. IK positions both hands around the actual grips.
pipe=Group("ReedPipe",(0,3.019,-.34),head)
rod(pipe,(0,3.019,-.34),(0,3.019,-1.38),.019,'996535',14,.012)
for i,r in enumerate((.001,.093,.14,.18,.4,.47,.52,.82,.91)):
    start=-.34-r
    radius=.023-r*.006
    rod(pipe,(0,3.019,start),(0,3.019,start-.047),radius,'60442d' if i%2 else 'ba8147',10)
    if i in (2,5,8):rod(pipe,(0,3.019,start),(0,3.019,start-.008),radius+.002,'d09d58',12,mat=2)
rod(pipe,(0,3.019,-1.38),(0,3.019,-1.384),.009,'251b13',10)

# Emit one merged vertex-painted mesh per transform with a material slot per finish.
n=sum(g.finalize() for g in groups)
doc['buffers']=[{'byteLength':len(binary)}]
header=json.dumps(doc,separators=(',',':')).encode()
header+=b' '*(-len(header)%4)
out=Path(__file__).resolve().parents[1]/'Game'/'Art'/'Walker.glb'
out.parent.mkdir(parents=True,exist_ok=True)
out.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(header)+len(binary),len(header),0x4e4f534a)+header+struct.pack('<I4s',len(binary),b'BIN\x00')+binary)
print(f'{out} | {n} triangles | {len(groups)} nodes')
