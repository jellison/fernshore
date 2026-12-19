"""Build TrailGear.glb from the resting hide of Bracken.glb. Requires NumPy and SciPy.

Drape the cinches and saddlecloth in a cross-section chart, transferring the
actual hide's blend weights. Keep the wooden tree, packs and hardware rigid in
the seat frame. All dimensions here are metres, +Y up and -Z forward.
"""
from pathlib import Path
import struct, json, functools
import numpy as np
from math import sin, cos, pi
from scipy.spatial.transform import Rotation
from scipy.interpolate import LinearNDInterpolator

art=Path(__file__).resolve().parents[1]/'Game'/'Art'
with (art/'Bracken.glb').open('rb') as f:
    f.seek(12)
    length,code=struct.unpack('<II',f.read(8))
    js=json.loads(f.read(length))
    f.read(8)
    buf=f.read()

def read(i):
    a=js['accessors'][i]
    b=js['bufferViews'][a['bufferView']]
    typ={5126:'<f4',5123:'<u2',5121:'u1',5125:'<u4'}[a['componentType']]
    n={'VEC3':3,'VEC4':4,'VEC2':2,'SCALAR':1,'MAT4':16}[a['type']]
    start=b.get('byteOffset',0)+a.get('byteOffset',0)
    return np.frombuffer(buf,dtype=typ,count=a['count']*n,offset=start).reshape(-1,n)

# Chart in the local coordinates of BrackenTack.Socket.
skin=js['skins'][0]
attrs=js['meshes'][0]['primitives'][0]['attributes']
flip=np.array([-1,1,-1])
spin=Rotation.from_euler('x',-.137).as_matrix()
seat=np.array([0.,2.397,-.578])
S=(read(attrs['POSITION'])*flip-seat)@spin
I=read(attrs['JOINTS_0'])
W=read(attrs['WEIGHTS_0'])
support=np.zeros((len(S),len(skin['joints'])))
np.add.at(support,(np.arange(len(S))[:,None],I),W)
def chart(p):
    x,y,z=p.T
    return np.c_[np.arctan2(x/.56,(y+.808)/.84)*.65,z]

# The seam is under the belly. Duplicate both lips to make its interpolation periodic.
sample=(abs(S[:,2])<.83)&(S[:,1]>-1.80)
uv=chart(S[sample])
values=np.c_[S[sample],support[sample]]
step=[1.3*pi,0]
interpolate=LinearNDInterpolator(np.vstack((uv-step,uv,uv+step)),np.tile(values,(3,1)))

def skinning(p):
    raw=interpolate(chart(p))[:,3:]
    idx=np.argsort(-raw,axis=1)[:,:4]
    weight=np.take_along_axis(raw,idx,axis=1)
    return idx,weight/np.sum(weight,axis=1,keepdims=True)

def fabric(angle,z,amount):
    pos=interpolate(angle*.65,z)[:3]
    outward=np.array([.84*sin(angle),.56*cos(angle),0.])
    return pos+outward*(amount/np.linalg.norm(outward))

rng=np.random.default_rng(45)
doc={"asset":{"version":"2.0","generator":"Fernshore • trail gear"},"scene":0,
     "scenes":[{"nodes":[]}],"nodes":[],"materials":[],"meshes":[],"accessors":[],"bufferViews":[]}
binary=bytearray()
def accessor(a,t,kind='<f4',position=False):
    start=len(binary)
    q=np.asarray(a,dtype=kind)
    assert np.all(np.isfinite(q))
    d={"type":t,"componentType":{'<f4':5126,'u1':5121,'<u4':5125}[kind]}
    if position:
        d.update(min=q.min(axis=0).tolist(),max=q.max(axis=0).tolist())
    binary.extend(q.tobytes())
    d.update(bufferView=len(doc["bufferViews"]),count=len(q))
    doc["bufferViews"].append({"buffer":0,"byteOffset":start,"byteLength":len(binary)-start})
    doc["accessors"].append(d)
    return len(doc["accessors"])-1

for name,rough,metal in [('Tanned hide',.82,0),('Woven flax',.96,0),('Brass',.44,.55)]:
    doc['materials'].append(dict(name=name,pbrMetallicRoughness=dict(roughnessFactor=rough,metallicFactor=metal),doubleSided=True))
for j in range(len(skin['joints'])):
    doc['nodes'].append(js['nodes'][j])
doc['skins']=[dict(name='TrailBindings',joints=skin['joints'],
    inverseBindMatrices=accessor(read(skin['inverseBindMatrices']),'MAT4'))]
root=len(doc['nodes'])
doc['nodes'].append(dict(name='Tack',children=[skin['joints'][0]]))
doc['scenes'][0]['nodes'].append(root)

@functools.lru_cache(None)
def paint(h):
    rgb=np.array(list(bytes.fromhex(h)))/255.
    return np.where(rgb<.04045,rgb/12.92,((rgb+.055)/1.055)**2.4)
def col(c):return paint(c) if isinstance(c,str) else c
def unit(a):return a/max(1e-7,np.linalg.norm(a))
def normal(a):return a/np.maximum(1e-8,np.linalg.norm(a,axis=-1,keepdims=True))

class Panel:
    def __init__(self,name,flex=False):
        self.name=name
        self.flex=flex
        self.parts={}
    def geom(self,points,faces,color,mat=0,hint=None):
        p=np.array(points,float)
        f=np.array(faces,dtype=int)
        c=np.tile(col(color),(len(p),1)) if isinstance(color,str) else np.array(color)
        tri=p[f]
        n=np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
        if hint is not None and np.sum(np.array(hint)*n)<0:
            f=f[:,::-1]
            n=-n
        vn=np.zeros_like(p)
        for i in range(3):np.add.at(vn,f[:,i],normal(n))
        self.parts.setdefault(mat,[]).append((p,normal(vn),c*(1+rng.uniform(-.066,.066,(len(p),1))),f))
    def write(self):
        primitives=[]
        count=0
        for mat,parts in self.parts.items():
            p,n,c=[np.concatenate(arr) for arr in list(zip(*parts))[:3]]
            offsets=np.cumsum([0]+[len(t[0]) for t in parts])
            ix=np.concatenate([part[3]+k for k,part in zip(offsets,parts)])
            count+=len(ix)
            attrs={}
            if self.flex:
                indices,weights=skinning(p)
                attrs.update(JOINTS_0=accessor(indices,'VEC4','u1'),WEIGHTS_0=accessor(weights,'VEC4'))
                p=(p@spin.T+seat)*flip
                n=(n@spin.T)*flip
            # Same bind-space grain coordinates as the rider's cloth shader.
            kind=[.20,.50,.98][mat]
            attrs.update(TEXCOORD_0=accessor(np.c_[p[:,0],1-p[:,1]],'VEC2'),
                         TEXCOORD_1=accessor(np.c_[p[:,2],np.full(len(p),1-kind)],'VEC2'),
                         POSITION=accessor(p,'VEC3',position=True),NORMAL=accessor(n,'VEC3'),
                         COLOR_0=accessor(np.clip(c*.78,0,1),'VEC3'))
            primitives.append(dict(material=mat,attributes=attrs,indices=accessor(ix.reshape(-1),'SCALAR','<u4')))
        node=dict(name=self.name,mesh=len(doc['meshes']))
        if self.flex:node['skin']=0
        doc['nodes'][root]['children'].append(len(doc['nodes']))
        doc['nodes'].append(node)
        doc['meshes'].append(dict(name=self.name,primitives=primitives))
        print(self.name,count,'triangles')

def field(g,rows,color,mat=0,hint=None):
    p=np.array(rows)
    n,m,_=p.shape
    f=[]
    for i in range(n-1):
        for j in range(m-1):
            a=i*m+j
            f.extend(((a,a+m,a+1),(a+1,a+m,a+m+1)))
    g.geom(p.reshape(-1,3),f,color,mat,hint)

def cord(g,points,r,c,n=8,mat=0):
    p=np.array(points)
    rows=[]
    for k,pt in enumerate(p):
        t=unit(p[min(k+1,len(p)-1)]-p[max(k-1,0)])
        if k==0:
            a=np.eye(3)[np.argmin(abs(t))]
        b=unit(np.cross(t,a))
        a=unit(np.cross(b,t))
        rad=r[k] if isinstance(r,list) else r
        rows.append([pt+rad*(a*sin(q)+b*cos(q)) for q in np.linspace(0,2*pi,n+1)])
    field(g,rows,c,mat)
    for j in [0,-1]:
        g.geom(rows[j][:-1],[(0,i,i+1) for i in range(1,n-1)],c,mat,p[j]-p[1 if j==0 else -2])
def rod(g,p,q,r,c,n=8,mat=0):cord(g,[p,q],r,c,n,mat)
def rounded(x,r):return np.sign(x)*np.abs(x)**r
def pack(g,p,rad,c,r=.30):
    x,y,z=p
    w,h,d=rad
    rows=[]
    for t,k in [(-1,.74),(-.95,.90),(-.78,.98),(-.39,1),(.51,1),(.85,.96),(.98,.89),(1,.68)]:
        rows.append([(x+w*k*rounded(sin(a),r),y+h*k*rounded(cos(a),r),z+d*t) for a in np.linspace(0,2*pi,21)])
    field(g,rows,c)
    for j,s in [(0,-1),(-1,1)]:g.geom(rows[j][:-1],[(0,i,i+1) for i in range(1,19)],c,0,[0,0,s])

dark='3e241b'
oak='633723'
sienna='88442c'
nut='915235'
bronze='d5a361'
brass='e7c283'
flax='b19162'
teal='315958'
sage='4c6258'
cream='d9c395'

# The split girth runs between the elbow and the thigh. The two leather panels
# converge just above the elbow's backswing, then widen again under the belly.
cloth=Panel('Mantle',True)
def cinch(a,side,off,extra=0):
    t=abs(a)
    center=np.interp(t,[1.82,2,2.13,2.22,2.30,2.37,2.52,2.75,pi],
                      [-.272,-.250,-.191,-.159,-.119,-.100,-.104,-.131,-.172])
    split=np.clip((2.13-t)/.295,0,1)
    gap=.063*split+.024*(1-split)
    width=np.interp(t,[1.6,2.13,2.24,2.34,2.56,2.78],[.047,.024,.013,.010,.019,.046])
    depth=np.interp(t,[1.26,1.67,1.86,2.13,2.4,2.75],[.014,.024,.029,.029,.022,.015])
    z=center+side*gap+off*width if side else center+off*width
    return fabric(a,z,depth+extra)
for upper in (-1,1,0):
    for s in (-1,1):
        start,end=(.9,2.13) if upper else (2.13,pi)
        steps=33 if upper else 40
        for a,b,c in [(-1,-.81,dark),(-.81,-.69,nut),(-.69,.69,oak),(.69,.81,nut),(.81,1,dark)]:
            rows=[[cinch(t*s,upper,q) for q in [a,b]] for t in np.linspace(start,end,steps)]
            field(cloth,rows,c)
        if upper:
            for j in np.linspace(1.315,2.01,11):
                rod(cloth,cinch(s*j,upper,-.43,.003),cinch(s*(j+.027),upper,-.43,.003),.0028,flax,5)
        else:
            # Small keeper just under the fork.
            for t,color in [(2.135,bronze),(2.155,dark)]:
                field(cloth,[[cinch(a*s,0,b,.006) for b in [-1.12,1.12]] for a in [t,t+.018]],color)
# Shaped saddlecloth. The piped edges and a row of woven diamonds are integral to the skin.
thetas=np.linspace(-1.27,1.27,51)
def edge(a,z,d=0):
    return fabric(a,z+.032*(a/1.27)**2,.024+d)
lines=[-.563,-.536,-.519,-.498,-.444,*np.linspace(-.4,.36,17),.411,.427,.45,.47]
for i,(a,b) in enumerate(zip(lines,lines[1:])):
    color=[dark,bronze,teal,sienna][i] if i<4 else [teal,nut,bronze,dark][i-22] if i>=22 else '733928'
    field(cloth,[[edge(t,a),edge(t,b)] for t in thetas],color,1)
for s in (-1,1):
    for a,b,c in [(1.13,1.16,teal),(1.16,1.18,flax),(1.18,1.25,teal),(1.25,1.27,dark)]:
        field(cloth,[[edge(t*s,z,.005) for z in lines] for t in [a,b]],c,1)
    for z in np.arange(-.49,.45,.046):
        field(cloth,[[edge(s*(1.215+t-d),z+.52*(d+t),.009) for d in [-.016,.016]] for t in [-.016,.016]],flax,1)
    for t,c in [(1.27,nut),(1.11,dark)]:
        cord(cloth,[edge(t*s,z,.004) for z in lines],.009,c,7)
    for z in [-.564,.47]:
        cord(cloth,[edge(t*s,z,.003) for t in thetas[25:]],.009,dark,7)
cloth.write()

# The tree carries the rider and saddle bags. Tall cantle, wrapped pommel grip
# and stirrup cups are all fixed relative to the pelvis contact point.
saddle=Panel('Tree')
bags=Panel('Bags')
harness=Panel('PackFrame')
payload=[Panel('ShortLoad'),Panel('FullLoad')]
def buckle(g,p,w,h):
    x,y,z=p
    cord(g,[(x,y+j*h,z+k*w) for j,k in [(1,.8),(.78,1),(-.78,1),(-1,.8),(-1,-.8),(-.78,-1),(.78,-1),(1,-.8),(1,.8)]],.008,bronze,7,2)
    rod(g,(x,y+h,z),(x,y-.008,z),.006,brass,7,2)

def stud(g,p,r=.013):
    x,y,z=p
    rod(g,(x-.007,y,z),(x+.007,y,z),r,bronze,10,2)

pack(saddle,(0,.024,-.047),(.341,.079,.444),dark,.49)
pack(saddle,(0,.068,-.053),(.298,.068,.362),'6a3726',.39)
# Layers of oiled leather narrow between the thighs.
def padrow(z,w,y,roll):
    return [(x*w,y-roll*x*x,z) for x in np.linspace(-1,1,23)]
profiles=[(-.445,.28,.15,.225),(-.371,.305,.12,.196),(-.251,.289,.127,.14),
     (-.145,.275,.135,.115),(-.017,.299,.134,.105),(.118,.344,.145,.115),(.229,.339,.197,.192),(.28,.30,.223,.234)]
field(saddle,[padrow(*r) for r in profiles],'713a27',hint=(0,1,0))
for s in (-1,1):
    cord(saddle,[(s*w,y-r,z) for z,w,y,r in profiles],.017,nut)

    rod(saddle,(s*.338,-.031,.26),(s*.338,-.026,.19),.044,dark)
    stud(saddle,(s*.385,-.023,.221),.021)
    # A forward-hung stirrup leaves the knee and shin free to rotate.
    anchor=[(s*.266,.086,-.406),(s*.354,.006,-.444),(s*.445,-.058,-.456),
            (s*.537,-.11,-.423),(s*.607,-.137,-.409),(s*.66,-.153,-.395)]
    cord(saddle,anchor,.026,dark,9)
    cord(saddle,[(x+s*.008,y+.018,z-.012) for x,y,z in anchor],.009,nut)
    cup=[(.66,-.153),(.732,-.195),(.743,-.288),(.731,-.342),(.686,-.348),
         (.599,-.348),(.574,-.342),(.567,-.277),(.578,-.191),(.66,-.153)]
    cord(saddle,[(s*x,y,-.395) for x,y in cup],.011,bronze,9,2)
    pack(saddle,(s*.656,-.348,-.395),(.087,.014,.044),dark)
    stud(saddle,(s*.751,-.289,-.395))
# Pommel and horn grip.
cord(saddle,[(.31*x,.168-.197*x*x,-.439+.025*x*x) for x in np.linspace(-1,1,19)],.052,oak,12)
for s in [-1,1]:
    rod(saddle,(s*.233,.066,-.439),(s*.208,.189,-.434),.025,dark)
    stud(saddle,(s*.224,.19,-.434),.023)
rod(saddle,(-.221,.192,-.436),(.221,.192,-.436),.024,oak,12)
for x in np.arange(-.21,.22,.019):rod(saddle,(x,.192,-.436),(x+.014,.192,-.436),.0255,nut,11)
# Raised back and wool bedroll with visible layers.
cord(saddle,[(x*.331,.231-.198*x*x,.281-.089*x*x) for x in np.linspace(-1,1,17)],.059,'77422a',12)
cord(saddle,[(x*.336,.261-.205*x*x,.244-.086*x*x) for x in np.linspace(-1,1,17)],.012,nut)
rod(saddle,(-.467,.222,.455),(.467,.222,.455),.119,sage,24,1)
for s in (-1,1):
    for x,r,c in [(.47,.111,teal),(.474,.101,sage),(.477,.085,teal),(.481,.077,sage),(.485,.06,teal),(.487,.049,sage),(.49,.021,dark)]:
        rod(saddle,(s*(x-.006),.222,.455),(s*x,.222,.455),r,c,20,1)
    for x in [.256,.298]:
        rod(saddle,(s*(x-.019),.222,.455),(s*(x+.019),.222,.455),.127,dark,20)
        rod(saddle,(s*(x-.014),.222,.455),(s*(x+.014),.222,.455),.129,nut,20)
        cord(saddle,[(s*x,.095,.456),(s*x,.051,.424),(s*x,.01,.326)],.022,dark)
saddle.write()

# Pack frame replaces the saddle on an unrideable carrier.
for z in [-.362,.159]:
    for s in [-1,1]:
        rod(harness,(-s*.401,.126,z),(s*.526,-.109,z),.048,oak,10)
        rod(harness,(s*.031,.091,z),(s*.046,.164,z),.027,bronze,9,2)
        cord(harness,[(s*.296,.022,z),(s*.34,-.111,z),(s*.445,-.244,z)],.038,dark)
for s in [-1,1]:
    rod(harness,(s*.307,.101,-.423),(s*.307,.101,.268),.032,nut,10)
    for z in [-.362,.159]:
        for d in [-.072,-.05,.05,.072]:
            rod(harness,(s*.307,.101,z+d-.01),(s*.307,.101,z+d+.01),.04,flax,9)
harness.write()

# A stitched two-pocket saddlebag, inset badge, and brass tongue buckles.
for s in [-1,1]:
    def q(x,y,z):return (s*x,y,z)
    pack(bags,q(.533,-.339,.24),(.153,.227,.25),dark)
    pack(bags,q(.61,-.347,.24),(.161,.207,.238),'814428')
    pack(bags,q(.639,-.259,.24),(.164,.121,.269),nut)
    for z in [.095,.385]:
        cord(bags,[q(.225,.003,z),q(.344,-.081,z),q(.425,-.132,z),q(.541,-.145,z)],.037,dark)
        pack(bags,q(.79,-.362,z),(.027,.186,.034),dark)
        pack(bags,q(.814,-.361,z),(.014,.163,.023),'84412a')
        buckle(bags,q(.833,-.348,z),.046,.04)
        for y in [-.244,-.423,-.467]:stud(bags,q(.831,y,z),.009)
    for y,z,r in [(-.296,.235,.07),(-.295,.235,.048)]:
        cord(bags,[q(.811,y+r*j,z+r*k) for j,k in [(1,0),(0,1),(-1,0),(0,-1),(1,0)]],.006,bronze if r>.06 else teal)
    stud(bags,q(.816,-.295,.235),.012)
    for i in range(12):
        z=.029+i*.035
        rod(bags,q(.807,-.365,z),q(.807,-.362,z+.017),.0036,flax,5)
    cord(bags,[q(.782,-.327,-.004),q(.803,-.377,.035),q(.803,-.378,.449),q(.783,-.329,.481)],.009,dark)
bags.write()

def timber(g,x,y,z0,z1):
    r=.091
    rod(g,(x,y,z0),(x,y,z1),r,'654027',13)
    for a in np.linspace(0,2*pi,12,endpoint=False):
        z=z0+.53*rng.random()
        rod(g,(x+r*sin(a),y+r*cos(a),z),(x+r*sin(a),y+r*cos(a),z+.53),.005,'996442',4)
    for z,s in [(z0,-1),(z1,1)]:
        for i,(shade,radius) in enumerate([(flax,.079),('bf824d',.063),(cream,.06),('b4733c',.043),(flax,.039)]):
            h=z+s*.002*i
            rod(g,(x,y,h),(x,y,h+s*.002),radius,shade,12)
for n,g in enumerate(payload):
    for s in (-1,1):
        timber(g,s*.72,-.04,.061,1.405)
        if n:timber(g,s*.698,.139,.117,1.321)
        for z in [.263,.965]:
            high=.246 if n else .063
            cord(g,[q(.598,high-.011,z),q(.694,high,z),q(.795,high-.028,z),q(.819,-.04,z),
                q(.774,-.128,z),q(.687,-.143,z),q(.623,-.127,z),q(.592,-.024,z),q(.598,high-.011,z)],.017,flax)
            if z>.7:
                cord(g,[q(.687,-.143,z),q(.532,-.069,z),q(.411,.043,z),q(.203,.166,z),q(0,.192,z)],.022,oak)
            else:
                rod(g,q(.817,-.04,z),q(.802,-.201,z),.022,dark)
                stud(g,q(.819,-.152,z))
    g.write()

doc['buffers']=[{'byteLength':len(binary)}]
header=json.dumps(doc,separators=(',',':')).encode()
header+=b' '*(-len(header)%4)
out=art/'TrailGear.glb'
out.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(header)+len(binary),len(header),0x4e4f534a)+header+struct.pack('<I4s',len(binary),b'BIN\x00')+binary)
print(out,len(binary),'bytes of geometry')
