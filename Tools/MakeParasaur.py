"""Create the hand-authored Parasaurolophus, tack and optional rider in Art/Parasaur.glb.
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
        self.name=name; self.origin=vec(origin); self.index=len(doc['nodes']); self.tris={}
        self.node=dict(name=name,translation=(self.origin-(parent.origin if parent else 0)).tolist())
        doc['nodes'].append(self.node); groups.append(self)
        if parent: parent.node.setdefault('children',[]).append(self.index)
    def geom(self,p,f,c,smooth=.69,grain=.033,mat=0):
        p=V(p); f=V(f); c=V(c)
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
# Organic longitudinal sections. Split broad surfaces into small painted planes.
cream='fad598'; tan='c59e5a'; moss='8e9c64'; teal='41847e'; dark='24545e'; deep='183841'
ochre='dd7430'; gold='faac4b'; socket='14262a'; horn='463327'; leather='773725'; leatherlit='a5562e'; edge='502823'; bronze='dc9f54'
root=Group('Animal')
body=Group('Body',(0,1.65,0),root)
def surface(i,u,v,p):
    x,y,z=p
    j=v+.021*sin(25*z+17*y)+.012*cos(38*y-11*z)+.03*sin(9*z)
    color=mix(cream,tan,(j+.83)*2.2)
    color=mix(color,moss,(j+.49)*4.9)
    color=mix(color,teal,(j+.17)*2.5)
    color=mix(color,dark,(j-.37)*2)
    if j>-.39:
        # Diagonal broken bars down the flanks and tail.
        stripe=sin(z*(8.4+.64*z)+j*1.9+.23*cos(20*y))
        color=mix(color,deep,(stripe-.15)*2*clamp((j+.38)*2))
        color=mix(color,ochre,(-stripe-.55)*3.1*clamp((j-.03)*3.8))
        color=mix(color,gold,(j-.83)*6)
    else: color*=.90+.09*sin(y*20+z*4)
    pale=sin(24*z-2.9*j)*.40+sin(57*z+6*j)*.17
    color=mix(color,'c4b96a',clamp((pale-.07)*2.0)*clamp(1-abs(j+.12)*7.6)*.65)
    return color*(1+rng.uniform(-.022,.022))
def soften(rows,steps):
    # A cubic rail through the anatomical landmarks. Clamp small terminal
    # radii to avoid an inversion at the taper of the tail or bill.
    data=vec(rows)
    out=[]
    for i in range(len(rows)-1):
        a,b,c,d=data[max(0,i-1)],data[i],data[i+1],data[min(i+2,len(rows)-1)]
        for j in range(steps):
            t=j/steps
            p=b+(c-b)*(3-2*t)*t*t+.5*t*(1-t)*((c-a)*(1-t)-(d-b)*t)
            p[-2:]=np.maximum(p[-2:],.002)
            out.append(p)
    return out+[data[-1]]
def sections(g,rows,c,n=18,count=2,axis='z',sm=.82):
    detail=2 if count==1 else 8 if g.name=='Head' and len(rows)>10 else 5
    out=[(0,y,z,w,h) for z,y,w,h in soften(rows,detail)]
    # Spend extra geometry on the silhouette, keeping painted details local.
    rings = 12 if g.name in ('Body','Neck') else 10
    loft(g,out,c,n+rings,axis,sm=max(sm,.9),grain=.014)
sections(body,[(-1.22,1.72,.19,.31),(-1.09,1.695,.335,.423),(-.90,1.64,.427,.535),(-.61,1.60,.51,.60),(-.28,1.57,.564,.648),(.02,1.57,.574,.64),(.30,1.62,.562,.63),(.56,1.68,.517,.596),(.80,1.70,.453,.515),(1.01,1.725,.391,.415),(1.27,1.718,.315,.347),(1.47,1.693,.21,.231)],surface,22,3)
tail=Group('Tail',(0,1.73,1.15),body)
sections(tail,[(1.01,1.725,.347,.38),(1.21,1.72,.341,.367),(1.46,1.69,.296,.318),(1.78,1.646,.242,.268),(2.12,1.569,.194,.223),(2.42,1.478,.15,.177),(2.75,1.385,.11,.135),(3.05,1.308,.084,.102),(3.385,1.25,.053,.068),(3.66,1.244,.032,.038),(3.88,1.274,.003,.004)],surface,16,3)
def neckcolor(i,u,v,p):
    x,y,z=p
    j=v+.08*sin(y*33+z*9)
    a=mix(cream,tan,(j+.7)*2.7)
    a=mix(a,moss,(j+.36)*9)
    a=mix(a,teal,(j+.15)*2.5)
    a=mix(a,dark,(j-.4)*3)
    a=mix(a,ochre,clamp((j-.04)*3)*clamp((-sin(z*23+j*1.65)-.35)*1.9))
    # A ragged band of smaller flank markings under the bright bars.
    stroke=sin(38*z-3.1*j)*.52+.35*cos(47*z+4*j)
    a=mix(a,'d4ba69',clamp((stroke-.05)*2)*clamp(1-abs(j+.08)*7.2)*.8)
    return mix(a,gold,(v-.936)*16)
neck=Group('Neck',(0,1.70,-.85),body)
sections(neck,[(-1.975,2.412,.137,.117),(-1.84,2.361,.22,.217),(-1.693,2.252,.24,.294),(-1.51,2.094,.261,.347),(-1.329,1.93,.295,.38),(-1.135,1.814,.357,.444),(-.95,1.715,.398,.483),(-.72,1.64,.41,.447)],neckcolor,20,3)
# The nuchal ridge tapers into rows of low, overlapping scutes at the shoulders.
for j in range(11):
    u=j/10
    z=-1.63+u*.62
    y=np.interp(z,[-1.63,-1.51,-1.329,-1.135,-1.01],[2.48,2.441,2.31,2.258,2.214])
    for side in (-1,1):
        orb(neck,(side*.057,y-.012,z),(.025,.018+.011*sin(u*pi),.046),
            '996236' if j%3 else 'b17a42',8,.89)
# Small dorsal scales catching the light.
for z,y,h in [(-1.51,2.427,.052),(-1.424,2.356,.067),(-1.33,2.295,.07),(-1.23,2.25,.061),(-1.12,2.225,.05)]:
    loft(neck,[(0,y-.035,z,.036,.083),(0,y+h*.69,z+.032,.022,.05),(0,y+h,z+.071,.004,.004)],'b4642e',7,'up')
head=Group('Head',(0,2.34,-1.83),neck)
def headcolor(i,u,v,p):
    x,y,z=p
    q=v-.08*cos(z*40)+.085*sin(y*24)
    k=mix(cream,tan,(q+.77)*3)
    k=mix(k,moss,(q+.38)*5)
    k=mix(k,dark,(q+.16)*6)
    k=mix(k,teal,(q-.46)*2.1)
    k=mix(k,'c9813d',.69*clamp(1-abs(q-.13+.10*cos(19*z))*8.2))
    return k
sections(head,[(-2.638,2.153,.114,.069),(-2.54,2.20,.153,.125),(-2.41,2.256,.153,.168),(-2.279,2.335,.174,.207),(-2.148,2.398,.216,.245),(-2.015,2.436,.251,.284),(-1.88,2.441,.251,.262),(-1.766,2.426,.22,.211),(-1.676,2.40,.123,.109)],headcolor,18,3)
sections(head,[(-2.682,2.071,.106,.017),(-2.588,2.077,.146,.044),(-2.416,2.12,.138,.057),(-2.209,2.174,.164,.085),(-2.04,2.204,.207,.092),(-1.92,2.238,.188,.07),(-1.86,2.25,.126,.034)],lambda i,u,v,p:mix(cream,tan,(v+.28)*1.4),14,1)
# Duck bill with curved two-tone edge.
sections(head,[(-2.796,2.102,.118,.025),(-2.759,2.111,.187,.059),(-2.689,2.126,.205,.086),(-2.61,2.159,.18,.088),(-2.539,2.188,.134,.073),(-2.495,2.2,.10,.039)],lambda i,u,v,p:mix('302724','936541',v*.92),16,1)
sections(head,[(-2.753,2.058,.135,.017),(-2.713,2.049,.177,.028),(-2.631,2.055,.15,.036),(-2.572,2.066,.122,.027)],'5c4235',12,1)
# Crest sweeps up and backwards over the neck. Keep a bold readable silhouette.
def crestcolor(i,u,v,p):
    x,y,z=p
    a=mix('512736','b3391b',(v+.86)*2.65)
    a=mix(a,'eb6e21',(v+.37)*2.8);a=mix(a,'ffb438',(v-.287)*2.74)
    a=mix(a,'ffe19a',(v-.805)*5.2)
    if z>-1.31: a=mix(a,'963222',(z+1.31)*4)
    # Melanin bands curve around the crest instead of cutting across it.
    v1=z+.045*v-.015*cos(5*v)
    for center,width,opacity in [(-1.49,.048,.8),(-1.365,.026,.71),(-1.208,.042,.91)]:
        a=mix(a,'722832',opacity*clamp((width-abs(center-v1))/.027))
    a=mix(a,'ffca65',.72*clamp(1-abs(v+.20)*7.3)*clamp((-z-1.3)*4))
    if z>-1.14: a=mix(a,'503037',(z+1.14)*11)
    return a
sections(head,[(-2.325,2.486,.09,.076),(-2.224,2.575,.126,.123),(-2.108,2.652,.141,.15),(-1.98,2.721,.126,.18),(-1.805,2.843,.099,.163),(-1.62,2.971,.089,.151),(-1.431,3.081,.078,.136),(-1.251,3.165,.073,.123),(-1.064,3.225,.068,.108),(-.933,3.248,.054,.081),(-.878,3.25,.031,.049),(-.858,3.24,.006,.015)],crestcolor,16,3)
for side in (-1,1):
    # Eye socket, limbal ring, amber iris, pupil and small catchlight.
    def sp(x,y,z): return(side*x,y,z)
    orb(head,sp(.208,2.469,-2.076),(.046,.103,.119),'294543',18)
    orb(head,sp(.232,2.46,-2.088),(.034,.059,.072),'202920',18)
    eye=Group('Eye'+('L' if side<0 else 'R'),sp(.253,2.46,-2.088),head)
    orb(eye,sp(.256,2.46,-2.092),(.022,.045,.05),'f9bb50',20,.92,1)
    orb(eye,sp(.273,2.461,-2.098),(.013,.038,.029),'211d16',14,.92,1)
    orb(eye,sp(.284,2.476,-2.106),(.004,.007,.007),'fbf9e3',8,.72,1)
    # Sloped upper lid and lower fold sit close over the eyeball.
    for sign,r,painted in [(1,.009,'685238'),(-1,.006,'547b67')]:
        rim=[]
        for t in np.linspace(-1,1,15):
            rim.append(sp(.249+.018*(1-t*t),2.460+sign*.052*(1-t*t)**.72+.007*t,-2.09+.074*t))
        loft(head,[(*pt,r*.74,r) for pt in rim],painted,8,'follow')
    for x,y,z,r in [(.236,2.502,-2.153,.009),(.231,2.491,-2.169,.009),
        (.208,2.463,-2.22,.007),(.193,2.439,-2.25,.008),(.155,2.378,-2.366,.008),
        (.25,2.48,-1.966,.011),(.242,2.457,-1.927,.012),(.229,2.44,-1.835,.012),
        (.221,2.404,-1.813,.009),(.222,2.365,-1.825,.008)]:
        orb(head,sp(x,y,z),(.007,r,r*1.22),'cbaa67',7)
    # Supraorbital ridge and jaw.
    loft(head,[(*sp(x,y,z),w,h) for x,y,z,w,h in [(.13,2.494,-2.278,.014,.014),(.19,2.53,-2.197,.04,.032),(.225,2.535,-2.095,.043,.042),(.218,2.542,-1.992,.042,.035),(.217,2.49,-1.872,.012,.021)]],lambda i,u,v,p:mix('223b39','66816d',(v+.09)*1.75),9)
    loft(head,[(*sp(x,y,z),w,h) for x,y,z,w,h in [(.122,2.169,-2.439,.012,.015),(.157,2.22,-2.29,.024,.022),(.19,2.28,-2.138,.034,.044),(.202,2.287,-2.028,.045,.078),(.186,2.282,-1.925,.032,.065),(.177,2.294,-1.892,.009,.012)]],lambda i,u,v,p: mix('92603b','e4bb71',v+.44),10)
    orb(head,sp(.15,2.27,-2.47),(.015,.038,.068),'a78550',10)
    orb(head,sp(.161,2.267,-2.486),(.012,.024,.04),'2a2929',10)
    cord(head,[sp(x,y,z) for x,y,z in [(.135,2.079,-2.775),(.196,2.071,-2.70),(.147,2.096,-2.591),(.14,2.126,-2.48),(.15,2.161,-2.365),(.171,2.192,-2.235)]],.009,'352c28')
    for x,y,z,r in [(.216,2.432,-2.20,.015),(.195,2.419,-2.23,.011),(.173,2.403,-2.28,.017),(.251,2.433,-1.97,.018),(.237,2.407,-1.88,.013),(.248,2.38,-2.035,.011)]:
        orb(head,sp(x,y,z),(.009,r,r*1.18),'de9b48',7)
# Feet and legs. Keep pivots at the shoulder, hip, elbow/knee and ankle
# so the runtime can place the toes instead of translating the whole leg.
def limbcolor(i,u,v,p):
    x,y,z=p
    m=abs(x)
    h=y+.053*cos(z*19+y*10)+.066*sin(z*7.8)
    a=mix('6a5d43','ac945d',(h-.21)*1.77)
    a=mix(a,'718255',(h-.56)*2.25)
    a=mix(a,teal,(h-1.04)*1.4)
    a=mix(a,dark,(h-1.5)*1.8)
    q=sin(17*y+14*z)
    a=mix(a,dark,(q-.54)*1.91*clamp((y-.45)*3.9))
    a=mix(a,'c4a259',(-q-.82)*4.9*clamp((y-.45)*3.9))
    if y<.69:
        scute=.5+.5*sin(68*y+9*z+1.4*u)
        a=mix(a,'c9a567',.25*scute*scute)
    return a*(.81+.34*clamp((m-.31)*2.5))
for side in (-1,1):
    suffix='L' if side<0 else 'R'
    def limb(g,rows,c=limbcolor,n=14):
        loft(g,[(side*x,y,z,w,h) for x,y,z,w,h in soften(rows,3 if g.name.startswith(('Thigh','Shoulder')) else 2)],c,n+8,'down',.91,grain=.014)
    thigh=Group('Thigh'+suffix,sp(.442,1.688,.491),root)
    limb(thigh,[(.346,2.069,.535,.061,.124),(.388,2.002,.539,.157,.253),(.42,1.886,.521,.211,.346),(.432,1.742,.492,.241,.382),(.445,1.598,.436,.253,.4),(.452,1.468,.384,.253,.402),(.46,1.339,.295,.248,.379),(.469,1.198,.211,.229,.34),(.477,1.076,.174,.210,.295),(.486,.98,.181,.189,.235),(.49,.9,.217,.133,.157),(.49,.859,.24,.066,.083),(.49,.849,.25,.024,.029)],n=16)
    drum=Group('Shin'+suffix,sp(.477,1.07,.158),thigh)
    limb(drum,[(.479,1.25,.198,.074,.115),(.48,1.181,.224,.144,.176),(.49,1.091,.268,.187,.241),(.495,.947,.375,.18,.282),(.502,.811,.495,.161,.225),(.524,.684,.599,.135,.184),(.53,.571,.701,.109,.146),(.535,.501,.765,.101,.124),(.535,.442,.785,.083,.07)])
    # Surface of the calf tapers into a visible Achilles tendon above the heel.
    loft(drum,[(*sp(x,y,z),w,d) for x,y,z,w,d in [
        (.604,.97,.545,.015,.015),(.611,.847,.619,.024,.033),
        (.589,.754,.706,.022,.029),(.57,.623,.787,.019,.026),(.551,.551,.84,.015,.021)]],
        limbcolor,10,'down',.93)
    ankle=Group('Hock'+suffix,sp(.535,.513,.753),drum)
    limb(ankle,[(.535,.637,.725,.029,.027),(.535,.612,.74,.072,.078),(.535,.554,.735,.106,.12),(.54,.473,.723,.105,.122),(.545,.386,.644,.101,.109),(.548,.298,.585,.105,.115),(.549,.223,.531,.124,.14),(.55,.12,.511,.141,.139),(.552,.072,.496,.121,.104)])
    # Raised plates over the shank follow its contour into the toes.
    for j,(y,z) in enumerate([(.434,.568),(.38,.535),(.324,.491),(.265,.445)]):
        loft(ankle,[(*sp(.546+.094*t,y+.008*t*t,z+.072*t*t),.012,.027*(1-.45*t*t))
                   for t in np.linspace(-1,1,9)],'8f8057' if j%2 else '96865e',7,'follow',.84)
    feet=Group('Heel'+suffix,sp(.549,.167,.51),ankle)
    limb(feet,[(.552,.241,.493,.073,.116),(.552,.21,.476,.146,.139),(.555,.17,.432,.19,.201),(.556,.111,.399,.201,.24),(.555,.04,.395,.177,.214),(.555,0,.385,.164,.193)],'72623e')
    shoulder=Group('Shoulder'+suffix,sp(.353,1.62,-.857),root)
    limb(shoulder,[(.281,1.918,-.859,.096,.124),(.353,1.807,-.867,.112,.183),(.36,1.679,-.85,.14,.195),(.368,1.551,-.827,.144,.193),(.373,1.424,-.78,.14,.191),(.38,1.314,-.736,.133,.177),(.396,1.198,-.695,.119,.16),(.40,1.078,-.64,.114,.151),(.405,.955,-.606,.114,.14),(.409,.858,-.606,.104,.103),(.414,.815,-.605,.073,.069),(.414,.79,-.605,.03,.027)],n=12)
    elbow=Group('Elbow'+suffix,sp(.407,.914,-.608),shoulder)
    limb(elbow,[(.406,1.032,-.621,.026,.026),(.406,.997,-.62,.083,.082),(.407,.93,-.621,.117,.126),(.41,.81,-.652,.107,.143),(.414,.69,-.716,.094,.134),(.424,.566,-.783,.079,.107),(.435,.435,-.842,.074,.103),(.44,.32,-.899,.074,.093),(.442,.217,-.95,.08,.096),(.443,.158,-.958,.068,.072),(.443,.127,-.967,.02,.022)],n=12)
    wrist=Group('Wrist'+suffix,sp(.443,.21,-.95),elbow)
    limb(wrist,[(.443,.296,-.927,.029,.033),(.444,.259,-.939,.065,.075),(.445,.211,-.955,.083,.101),(.446,.16,-.959,.106,.106),(.45,.095,-.989,.118,.128),(.452,.036,-1,.118,.113),(.452,0,-1.01,.095,.095)],'846c41',12)
    for g,cen,scale in [(feet,sp(.552,0,.37),1),(wrist,sp(.451,0,-1.015),.594)]:
        for j in (-1,0,1):
            x,y,z=cen
            w=scale*(1 if j==0 else .841)
            front=(.352 if j==0 else .276)*scale
            rows=[(x+side*j*w*.125,h*w,z-front*t,w*rw,w*rd) for t,rw,rd,h in
                  [(1,.064,.048,.063),(.82,.077,.061,.066),(.58,.081,.07,.073),(.25,.079,.084,.09),(-.17,.063,.05,.075)]]
            loft(g,rows,lambda i,u,v,p:mix('5b4830','a68e58' if i%2 else '8a734d',v+.41),14)
            x+=side*j*w*.137
            loft(g,[(x+side*j*f*w,h*w,z-front+ste*w,ww*w,hh*w) for f,ste,h,ww,hh in
                    [(.027,-.089,.027,.049,.021),(.022,-.066,.039,.062,.036),(.009,-.014,.055,.063,.05),(0,.039,.056,.055,.041)]],lambda i,u,v,p:mix('2b2722','957958',v*.81),12)
# Tack. Ochre-piped saddlecloth and two yoke straps wrap the ribcage.
tack=Group('Saddle',(0,2.23,-.15),body)
def wrap(g,z,y,w,h,depth,shade,detail=.45):
    loft(g,[(0,y,z+delta*depth,w+inc,h+inc) for delta,inc in [(-.5,-.019),(-.41,0),(.41,0),(.5,-.019)]],shade,36,sm=detail)
wrap(tack,-.48,1.593,.569,.669,.128,edge)
wrap(tack,-.48,1.593,.584,.681,.092,leatherlit)
wrap(tack,.004,1.574,.596,.675,.108,edge)
wrap(tack,.004,1.574,.61,.683,.087,leather)
# Textile over the upper body, with stitched edging.
for side in (-1,1):
    def textile(z,drop):
        return [sp(x,y+drop,z) for x,y in [(-.005,2.235),(.195,2.204),(.37,2.128),(.493,2.004),(.585,1.853),(.62,1.685),(.626,1.559)]]
    panels=[(-.592,0),(-.565,0),(-.523,.004),(.141,.013),(.368,.08),(.462,.112),(.496,.112)]
    for j,shade in enumerate([edge,bronze,'743728','743728','ad6135',edge]):
        a=textile(*panels[j]); b=textile(*panels[j+1])
        strip(tack,list(zip(a,b)),shade)
    for h,c in [(0,'d98c45'),(.036,'522c23'),(.065,'3c6260')]:
        cord(tack,[sp(.63,1.566+h+dy,z) for z,dy in panels],.017,c)
    for z in np.arange(-.489,.39,.087):
        y=1.693+max(0,z-.095)*.26
        rod(tack,sp(.632,y,z),sp(.632,y+.024,z+.028),.007,'ddb375',6)
    # Chest yoke scoops from the side to the chest under the throat.
    pts=[sp(.522,1.885,-.514),sp(.502,1.827,-.76),sp(.499,1.773,-.925),sp(.463,1.722,-1.063),sp(.37,1.686,-1.148),sp(.249,1.601,-1.321),sp(.113,1.549,-1.41),sp(0,1.538,-1.43)]
    strip(tack,[(vec(pt)+vec((0,.059,0)),vec(pt)-vec((0,.059,0))) for pt in pts],leatherlit)
    for offset in (-.047,.047): cord(tack,[vec(pt)+vec((0,offset,0)) for pt in pts],.011,edge,6)
    for p in (pts[1],pts[4]): orb(tack,p,(.025,.027,.027),bronze,8,.4,2)
    for a,b in zip(pts[1:],pts[2:]):
        for t in (.16,.41,.68):
            o=V((side*.012,.024,-.012))
            rod(tack,mix(vec(a),vec(b),t)+o,mix(vec(a),vec(b),t+.107)+o,.0045,'f1b766',5)
    # Hand-sewn flank bags, with a fold-over flap and brass hardware.
    pack(tack,sp(.623,1.755,.107),(.145,.224,.281),'4a291e')
    pack(tack,sp(.674,1.746,.11),(.157,.198,.259),'92502b')
    pack(tack,sp(.713,1.858,.11),(.15,.114,.292),leatherlit)
    cord(tack,[sp(.85,1.808,-.135),sp(.858,1.769,-.101),sp(.865,1.758,.3),sp(.852,1.797,.347)],.009,'693823')
    for z in (-.032,.243):
        pack(tack,sp(.84,1.765,z),(.037,.21,.036),edge)
        pack(tack,sp(.877,1.768,z),(.012,.195,.025),leatherlit)
        cord(tack,[sp(.895,y,z+x) for y,x in [(1.818,-.043),(1.818,.043),(1.738,.043),(1.738,-.043),(1.818,-.043)]],.011,bronze,7,2)
        rod(tack,sp(.899,1.819,z),sp(.9,1.76,z),.006,bronze,6,mat=2)
        for yy in (1.92,1.677,1.622):orb(tack,sp(.89,yy,z),(.008,.012,.011),bronze,7,.24,2)
    for z in (-.21,.47):
        for y in [1.84,1.933,1.717]:
            orb(tack,sp(.63 if z<0 else .571,y,z),(.013,.014,.014),bronze,7,.24,2)
    # Fine saddlecloth edge above the packs and a stitched flap on each bag.
    for cut,shade in [(.006,'efa752'),(.029,'4b7d74')]:
        cord(tack,[sp(.486,2.017+cut,-.565),sp(.486,2.019+cut,-.296),
                   sp(.482,2.039+cut,.147),sp(.486,2.1+cut,.368)],.009,shade,6)
    for k in range(7):
        z=-.077+k*.054
        rod(tack,sp(.863,1.795,z),sp(.868,1.795,z+.024),.005,'edbc78',5)
    pack(tack,sp(.864,1.872,.107),(.003,.056,.055),'713b24')
    cord(tack,[sp(.87,1.877+y,.107+z) for y,z in [(.048,0),(0,.05),(-.048,0),(0,-.05),(.048,0)]],.005,'d99547',6)
    orb(tack,sp(.871,1.877,.107),(.006,.014,.014),'efa452',8,mat=2)
    # Leg straps and iron stirrups.
    cord(tack,[sp(.256,2.271,-.333),sp(.436,2.148,-.33),sp(.557,1.983,-.341),sp(.694,1.74,-.422),sp(.748,1.582,-.45)],.04,leather)
    cord(tack,[sp(.747,y,z) for y,z in [(1.598,-.445),(1.506,-.535),(1.451,-.522),(1.451,-.363),(1.506,-.351),(1.598,-.445)]],.016,bronze,7,2)
pack(tack,(0,2.235,-.184),(.362,.087,.505),leather)
pack(tack,(0,2.295,-.204),(.298,.056,.446),'5d3426')
for z,h in [(-.593,2.333),(.179,2.351)]:
    rod(tack,(-.283,h,z),(.283,h,z),.084,leatherlit,12)
    for side in (-1,1): orb(tack,sp(.295,h,z),(.036,.059,.059),bronze,9,.2,2)
# Blanket roll behind the cantle
rod(tack,(-.467,2.327,.411),(.467,2.327,.411),.138,'7e9a86',22)
for side in (-1,1):
    for x in (.273,.304): rod(tack,sp(x-.015,2.327,.411),sp(x+.015,2.327,.411),.147,edge,18)
    for x,r,c in [(.471,.115,'3d574e'),(.475,.094,'849785'),(.478,.071,'344b43'),(.483,.048,'a7ae86')]:
        rod(tack,sp(x-.004,2.327,.411),sp(x,2.327,.411),r,c,14)
# Optional traveler. Hand-built from low-poly tapered volumes with a shawl.
rider=Group('Traveler',(0,2.305,-.166),body)
seat=rider
rider=Group('RiderSpine',(0,2.478,-.163),seat)
skin='ae7755'; hair='3b2924'; wool='346263'; cloth='253c44'; boot='523328'
orb(seat,(0,2.437,-.17),(.225,.154,.171),cloth)
loft(rider,[(0,2.401,-.15,.16,.13),(0,2.451,-.15,.183,.147),(0,2.59,-.166,.172,.137),(0,2.812,-.202,.215,.138),(0,2.892,-.223,.219,.127),(0,2.942,-.225,.084,.082)],wool,12,'up')
loft(rider,[(0,2.503,-.15,.194,.158),(0,2.569,-.17,.187,.155)],leather,12,'up')
rod(rider,(0,2.851,-.225),(0,3.032,-.224),.077,skin,10)
for side in (-1,1):
    # Knees tucked forward and boots braced in stirrups.
    pts=[sp(.125,2.46,-.208),sp(.372,2.235,-.366),sp(.591,1.997,-.503),sp(.667,1.761,-.47),sp(.738,1.546,-.426)]
    for a,b,w,w2,c in zip(pts,pts[1:],[.137,.132,.098,.105],[.131,.1,.079,.062],[cloth,cloth,'75402a',boot]):
        rod(seat,a,b,w,c,10,w2)
        orb(seat,a,(w,w,w),c,10)
    pack(seat,sp(.75,1.521,-.474),(.073,.064,.133),boot)
    rod(seat,sp(.666,1.746,-.473),sp(.648,1.81,-.478),.119,'c09a62',10)
    arm=sp(.205,2.846,-.23); elbow=sp(.267,2.596,-.298); wrist=sp(.167,2.457,-.585)
    orb(rider,arm,(.096,.097,.108),wool)
    rod(rider,arm,elbow,.098,wool,10,.072)
    orb(rider,elbow,(.073,.069,.069),skin,10)
    rod(rider,elbow,wrist,.072,skin,10,.041)
    rod(rider,sp(.216,2.531,-.431),wrist,.075,leather,10,.05)
    orb(rider,wrist,(.052,.05,.061),boot,10)
    rod(rider,wrist,sp(.17,2.36,-.597),.034,leatherlit)
    # The rider is mostly seen from behind. A woven motif remains visible at
    # chase-camera distance, even when the rider's upper body is in shadow.
    def shawl(u, t, relief=0):
        x=(.218+.102*t)*u
        y=2.91-.43*t-.049*u+.048*u*t
        z=-.068+.262*t**1.5+.021*sin(7*u+t*.6)-.045*u+relief
        return sp(x,y,z)
    rows=[0,.29,.47,.69,.78,.83,.885,.923,1]
    palette=['ba5029','aa4824','a44425','a64323','eba860','26625c','efb861','793620']
    for start,end,shade in zip(rows,rows[1:],palette):
        strip(rider,[(shawl(u,start),shawl(u,end)) for u in np.linspace(0,1,15)],shade)
    cord(rider,[shawl(1,t) for t in rows],.007,'dda057')
    strip(rider,[(shawl(0,.265,.012),shawl(0,.36,.012)),
                 (shawl(.295,.462,.012),shawl(.182,.462,.012)),
                 (shawl(0,.67,.012),shawl(0,.563,.012))],'f6b460')
    # Split chevron motifs and hemstitching follow the cape's curved surface.
    for u0 in (.49,.78):
        strip(rider,[(shawl(u0-.120,.522,.008),shawl(u0-.074,.522,.008)),
                       (shawl(u0,.693,.008),shawl(u0,.61,.008)),
                       (shawl(u0+.120,.522,.008),shawl(u0+.074,.522,.008))],'e8aa52')
    for k in range(8):
        u=.025+.122*k
        rod(rider,shawl(u,.956,.005),shawl(u+.058,.956,.005),.0032,'f0b164',5)
orb(rider,(0,3.097,-.223),(.112,.142,.113),skin,18)
orb(rider,(0,3.129,-.189),(.132,.151,.119),hair,18)
orb(rider,(0,3.204,-.223),(.111,.069,.104),hair)
orb(rider,(0,3.246,-.112),(.086,.086,.098),hair,18)
loft(rider,[(0,2.839,-.212,.292,.177),(0,2.91,-.228,.256,.172),(0,2.997,-.226,.146,.122)],lambda i,u,v,p:mix('ac572a','d08238',v*.32+.44),12,'up')
loft(rider,[(0,3.136,-.197,.139,.144),(0,3.176,-.197,.137,.137),(0,3.185,-.198,.13,.134)],'417775',18,'up')
loft(rider,[(0,2.863,-.217,.286,.179),(0,2.879,-.222,.281,.18)],'de943e',18,'up')
orb(rider,(.168,2.884,-.357),(.031,.031,.013),bronze,10,mat=2)
orb(rider,(.168,2.884,-.368),(.017,.017,.007),'477575',9)
for side in (-1,1):
    orb(rider,sp(.046,3.09,-.324),(.012,.015,.009),'2f1e18',10,mat=1)
    orb(rider,sp(.045,3.095,-.333),(.003,.004,.002),'fff0bc',7)
    rod(rider,sp(.031,3.115,-.329),sp(.066,3.121,-.312),.005,hair,7)
    rod(rider,sp(.006,3.031,-.324),sp(.023,3.034,-.322),.002,'7b3e27',7)
    orb(rider,sp(.112,3.077,-.215),(.025,.03,.021),skin,8)
# Shaped side locks, cap seam, ear rings and the narrow wrap around the bun.
for side in (-1,1):
    loft(rider,[(*sp(x,y,z),r,r*.85) for x,y,z,r in [(.103,3.158,-.271,.026),
          (.109,3.122,-.261,.023),(.109,3.092,-.247,.012),(.11,3.066,-.25,.003)]],
          '452b21',8,'down')
    orb(rider,sp(.126,3.055,-.222),(.011,.014,.008),bronze,8,mat=2)
    pts=[sp(.134*sin(t),3.172+.003*cos(6*t),-.197+.14*cos(t)) for t in np.linspace(0,pi,11)]
    cord(rider,pts,.005,'df9446',6)
    for dx in (.032,.058):
        r=.084 if dx<.04 else .068
        pts=[sp(dx,3.246+r*sin(t),-.112+r*1.120*cos(t)) for t in np.linspace(-1.14,1.66,9)]
        cord(rider,pts,.008 if dx<.04 else .007,'573827',7)
rod(rider,(0,3.191,-.118),(0,3.205,-.117),.089,'b87442',16)
orb(rider,(0,3.056,-.327),(.015,.023,.015),'b47346',10)
# Emit one merged vertex-painted mesh per transform with a material slot per finish.
n=sum(g.finalize() for g in groups)
doc['buffers']=[{'byteLength':len(binary)}]
header=json.dumps(doc,separators=(',',':')).encode()
header+=b' '*(-len(header)%4)
out=Path(__file__).resolve().parents[1]/'Game'/'Art'/'Parasaur.glb'
out.parent.mkdir(parents=True,exist_ok=True)
out.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(header)+len(binary),len(header),0x4e4f534a)+header+struct.pack('<I4s',len(binary),b'BIN\x00')+binary)
print(f'{out} | {n} triangles | {len(groups)} nodes')
