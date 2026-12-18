"""Create the hand-authored Utahraptor predator in Art/Raptor.glb.
Run with Python 3 and NumPy. No downloaded models, textures or generated raster assets.
Coordinates are in metres, +Y up and -Z forward.
"""
import json, math, struct, functools
from pathlib import Path
import numpy as np
from math import sin, cos, pi
rng = np.random.default_rng(4782)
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
doc={"asset":{"version":"2.0","generator":"Fernshore / Utahraptor"},"scene":0,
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

# Tawny dark-backed hunting plumage, with field marks on the face,
# arm coverts, remiges and the stiffened tail.
ivory='ebd49d'; ochre='ba733b'; rust='a84921'; sun='fbac49'
brown='6a4431'; earth='513428'; slate='393133'; dusk='243036'
deep='182027'; black='0d1219'; hide='695343'; nail='2b2321'
root=Group('Utahraptor')
body=Group('Body',(0,1.43,0),root)
neck=Group('Neck',(0,1.47,-.69),body)
head=Group('Head',(0,1.91,-1.41),neck)
jaw=Group('Jaw',(0,1.865,-1.47),head)
tail=Group('Tail',(0,1.49,.43),body)
tailtip=Group('TailTip',(0,1.467,1.54),tail)

def ring(g,rows,c,n=20,detail=3,axis='z',square=1):
    out=[(0,y,z,w,h) for z,y,w,h in soften(rows,detail)]
    loft(g,out,c,n,axis,sm=.81,square=square)
def feather(g,a,b,w,span,color,tip=None,mark=None,arc=.045):
    """Bowed, slightly asymmetric vane with a raised shaft; not a cutout."""
    a=vec(a); b=vec(b); axis=unit(b-a)
    side=unit(vec(span)-axis*np.dot(axis,span))
    up=unit(np.cross(side,axis))
    if up[1]<0: up=-up
    rand=rng.uniform(-.115,.09)
    shade=rng.uniform(.79,1.05)
    verts=[]; polys=[]; colors=[]
    for i,(t,r) in enumerate(((0,.33),(.42,1),(.69,.91),(.85,.66),(.993,.025))):
        mid=a+(b-a)*t+up*arc*sin(pi*t)+side*(rand*w*t)
        pigment=color if i<3 or not tip else tip
        if i==2 and mark: pigment=mark
        for j,u in enumerate((-1.,0.,1.)):
            verts.append(mid+side*(w*r*u)+up*(w*r*(.175 if j==1 else 0)))
            colors.append(col(pigment)*shade*((.71,.96,1.08,.85,.8)[i])*(1.16 if j==1 else .86))
            k=len(verts)-1
            if i and j:polys.extend(((k-4,k-1,k),(k-4,k,k-3)))
    g.geom(verts,polys,colors,.72,.035)
    g.geom(verts,V(polys)[:,::-1],V(colors)*.77,.72,.035)

def fur(i,u,v,p):
    x,y,z=p
    h=v+.074*sin(18*y+28*z)+.025*cos(44*z-12*y)
    # Pale breast, brindle flank, umber shoulders and ink mantle.
    base=mix('edd8af','e2b36c',(h+.8)*2.3)
    base=mix(base,ochre,(h+.53)*6)
    base=mix(base,brown,(h-.1)*1.7)
    base=mix(base,dusk,(h-.46)*3.7)
    stripe=sin(16*z+.97*sin(5*z)-2.4*h+.23*cos(27*h))
    bar=clamp((h+.42)*2.8)*clamp((stripe+.02)*2.5)
    base=mix(base,deep,bar)
    base=mix(base,'edb75e',clamp((-stripe-.44)*1.35)*clamp(1-abs(h-.21)*2.9))
    return base*rng.uniform(.87,1.07)

ring(body,[(-1.075,1.475,.065,.115),(-.96,1.43,.186,.246),(-.78,1.403,.259,.342),
    (-.57,1.391,.333,.419),(-.28,1.395,.341,.412),(-.09,1.418,.33,.356),
    (.13,1.449,.322,.342),(.31,1.479,.296,.283),(.495,1.50,.25,.225),
    (.646,1.50,.177,.168)],fur,30,5)
ring(neck,[(-1.585,1.94,.08,.117),(-1.45,1.937,.171,.195),(-1.313,1.879,.19,.22),
    (-1.207,1.725,.195,.295),(-1.072,1.595,.209,.309),(-.945,1.506,.233,.293),
    (-.78,1.446,.254,.304),(-.615,1.416,.157,.215)],fur,26,5)
def bars(i,u,v,p):
    x,y,z=p
    j=v+.063*sin(43*z+31*y)
    bar=sin(13.5*z+.82*j+.8*z*z)
    c=mix(fur(i,u,v,p),'995631',.42)
    c=mix(c,dusk,clamp((bar+.04)*4)*clamp((z-.43)*2))
    c=mix(c,ivory,clamp((-bar-.59)*3.7)*clamp((z-1.44)*.6))
    return mix(c,deep,clamp((z-2.86)*9))
ring(tail,[(.26,1.49,.21,.215),(.43,1.487,.263,.244),(.676,1.501,.226,.215),
    (.892,1.508,.196,.177),(1.184,1.498,.149,.153),(1.45,1.48,.126,.132),
    (1.67,1.456,.103,.111)],bars,20,6)
ring(tailtip,[(1.455,1.474,.113,.116),(1.595,1.463,.115,.122),(1.883,1.439,.097,.104),
    (2.141,1.457,.087,.086),(2.401,1.512,.072,.072),(2.626,1.564,.059,.06),
    (2.895,1.62,.046,.05),(3.12,1.649,.021,.024),(3.191,1.646,.002,.004)],bars,16,6)
# A mane of short, overlapping swept hackles, continuing down the spine.
for g,path in [(neck,[(-1.46,2.108),(-1.31,2.092),(-1.13,1.977),(-.955,1.8),(-.77,1.748)]),
               (body,[(-.81,1.73),(-.55,1.81),(-.25,1.803),(.06,1.797),(.39,1.747),(.61,1.705)]),
               (tail,[(.44,1.722),(.826,1.701),(1.285,1.631),(1.48,1.6)])]:
    for i,z in enumerate(np.arange(path[0][0],path[-1][0],.059)):
        y=np.interp(z,*zip(*path))
        height=(.087 if g==neck else .067 if g==body else .045)*rng.uniform(.65,1.1)
        if g==neck: height+=.014
        hue=rust if g==neck and i<4 else deep if i%4 else brown
        for j in [-1,0,1]:
            feather(g,(j*.069,y-.087,z),(j*.096,y+height-.051*abs(j),z+.18+abs(j)*.016),
                .076,(1,0,0),hue,slate if j else hue,arc=.02)
# Tail flight feathers overlap like scales. Keep the central shaft visible on top.
for s in (-1,1):
    for i,t in enumerate(np.linspace(0,1,14)):
        z=2.08+.93*t
        y=1.469+.17*t
        spread=.097+.143*sin(pi*t)
        feather(tailtip,(s*.015,y-.013,z),(s*spread,y-.061+.111*t,z+.225+.167*t),.061,
           (1,.42*s,0),slate if i<10 else deep,ivory if i in (4,5,9,10) else deep,
           ochre if i in (1,2,7,8) else None,.026)

def mask(i,u,v,p):
    x,y,z=p
    a=clamp((-z-1.816)*2.9)
    c=mix('a95b2b','5f3b2d',a)
    c=mix(c,deep,clamp(1-abs(y-1.991-.07*cos(13*z))*10)*clamp((z+1.993)*7))
    c=mix(c,rust,clamp((y-2.01)*15))
    c=mix(c,'ea9c41',clamp((y-2.07)*19))
    c=mix(c,'352225',clamp((1.915-y)*14))
    return c*rng.uniform(.84,1.06)
# Upper skull curves down in front of the eye socket. The flat dental
# arcade and separate hinged lower jaw let the throat open without scaling.
ring(head,[(-2.154,1.875,.046,.025),(-2.136,1.894,.094,.062),(-2.082,1.912,.117,.09),
           (-1.998,1.933,.113,.097),(-1.918,1.946,.104,.105),(-1.854,1.951,.123,.123),
           (-1.761,1.965,.151,.157),(-1.644,1.966,.181,.18),(-1.565,1.966,.197,.176),
           (-1.46,1.952,.194,.153),(-1.367,1.949,.161,.122),(-1.319,1.928,.065,.06)],
           mask,28,4,square=.792)
ring(head,[(-2.139,1.841,.072,.018),(-2.079,1.838,.105,.019),
           (-1.95,1.844,.099,.018),(-1.854,1.828,.113,.025),(-1.716,1.822,.145,.029),
           (-1.57,1.842,.176,.054)],'462629',16,2,square=.63)
ring(jaw,[(-2.121,1.809,.057,.016),(-2.086,1.794,.103,.043),(-1.989,1.791,.11,.052),
          (-1.879,1.778,.106,.051),(-1.75,1.767,.121,.065),(-1.625,1.777,.157,.076),
          (-1.505,1.799,.16,.073),(-1.414,1.843,.113,.042)],
          lambda i,u,v,p:mix('edc487','78472f',clamp(v+.65)),20,3,square=.77)
ring(jaw,[(-2.109,1.821,.055,.01),(-2.002,1.827,.107,.018),(-1.754,1.824,.128,.015),
          (-1.53,1.856,.138,.015)],'62262a',14,2,square=.66)
ring(jaw,[(-2.063,1.826,.047,.011),(-1.876,1.829,.071,.023),(-1.617,1.867,.10,.027),
          (-1.515,1.866,.091,.014)],'b95854',14,2)
# Pink buccal fold bulges out of the hinge as the jaw opens.
ring(jaw,[(-1.731,1.845,.089,.026),(-1.64,1.869,.126,.07),(-1.553,1.884,.141,.067),(-1.456,1.857,.117,.053)],
     '712e29',14,2)
for s,which in ((-1,'L'),(1,'R')):
    def pt(x,y,z):return (s*x,y,z)
    def path(g,rows,c,n=12,sm=.74,axis='follow',detail=2):
        loft(g,[(s*x,y,z,w,h) for x,y,z,w,h in soften(rows,detail)],c,n,axis,sm=sm)
    # Temple with a recessed orbit and cream postorbital streak.
    orb(head,pt(.159,2.006,-1.684),(.043,.056,.092),'372a22',18)
    path(head,[(.108,2.021,-1.898,.019,.019),(.155,2.041,-1.781,.029,.035),
               (.191,2.065,-1.679,.036,.032),(.179,2.092,-1.559,.043,.037),
               (.135,2.118,-1.427,.009,.008)],
         lambda i,u,v,p:mix('693a20','b67436',v+.45),14,axis='z')
    path(head,[(.127,1.949,-1.816,.003,.003),(.172,1.933,-1.721,.013,.011),
               (.193,1.951,-1.599,.012,.015),(.197,1.993,-1.471,.017,.023),
               (.181,2.02,-1.328,.005,.006)],'ac8050',10,axis='z')
    e=Group('Eye'+which,pt(.187,2.012,-1.718),head)
    # An exposed amber iris with a deeper limbal ring and lids set into
    # the orbit. The broad brow casts a shadow over the top of the pupil.
    orb(e,pt(.187,2.012,-1.718),(.024,.036,.042),'4e301b',14,mat=1)
    orb(e,pt(.197,2.013,-1.727),(.018,.027,.028),
        lambda i,u,v,p:mix('9b501c','f1b454',.67-v*.57),16,mat=1)
    orb(e,pt(.209,2.013,-1.735),(.009,.017,.017),'111413',14,mat=1)
    orb(e,pt(.216,2.023,-1.742),(.003,.004,.005),'fedbab',8)
    for sign in (-1,1):
        path(head,[(.176,2.011,-1.784,.004,.004),(.201,2.012+.023*sign,-1.754,.008,.008),
                   (.207,2.014+.031*sign,-1.721,.008,.008),
                   (.206,2.014+.023*sign,-1.685,.007,.008),(.196,2.011,-1.65,.003,.003)],
             '412f26' if sign>0 else '865638',8,.8,'z')
    # Pebbled ridge above the opening of the maxilla and scales at the lip.
    for j in range(9):
        z=-2.079+.033*j
        x=np.interp(z,[-2.079,-2,-1.92,-1.85,-1.815],[.106,.108,.094,.1,.111])
        y=1.891+.02*j/8+.004*sin(j*2.7)
        orb(head,pt(x,y,z),(.008,.008,.013),'613e29' if j%3 else '4f3427',6)
    path(head,[(.101,1.99,-2.017,.003,.003),(.097,2.005,-1.914,.009,.012),
               (.125,2.035,-1.805,.012,.011),(.15,2.046,-1.759,.008,.007)],
         lambda i,u,v,p:mix('5b3524','915125',v+.4),8,.83,'z')
    orb(head,pt(.111,1.951,-2.047),(.011,.017,.035),'35211c',12)
    orb(head,pt(.118,1.945,-2.046),(.007,.011,.025),black,10)
    # Alternating recurved upper and lower teeth. Small basal steps leave
    # just a hint of the larger teeth visible with a resting jaw.
    for k in range(11):
        z=-2.101+.036*k
        x=np.interp(z,[-2.101,-2.046,-1.95,-1.88,-1.75],[.088,.10,.091,.102,.133])
        y=np.interp(z,[-2.101,-1.957,-1.788,-1.71],[1.843,1.85,1.826,1.821])
        h=(.049+.012*sin(k*1.45)+.007*sin(k*4.7))*(.7 if k>7 else 1)
        path(head,[(x,y+.008,z,.013,.016),(x+.004,y-.024,z+.003,.008,.01),(x+.002,y-h,z+.016,.001,.001)],
             lambda i,u,v,p:mix('b48961','f3dcb0',i*.79),7,.69,'down',1)
        if k%2==0:
            path(jaw,[(x-.009,1.809,z+.015,.013,.014),(x-.008,1.866,z+.026,.001,.001)],
                 ivory,7,.55,'up',1)
    for i in range(8):
        t=i/7
        feather(head,pt(.14,1.925+t*.178,-1.59+t*.06),
                pt(.245-.083*t,1.816+.421*t,-1.315+.11*t),
                .048,(0,1,0),deep if i<=5 else rust,slate if i<=5 else sun,
                ivory if i==2 else None,.012)
    # Staggered russet and bone-coloured shoulder hackles.
    for i in range(13):
        t=i/12
        y=1.962-.46*t
        z=-1.444+.48*t
        x=.158+.055*t
        for j in [-1,0,1]:
            color=[ochre,brown,slate][j+1] if i%4 else [ivory,ochre,deep][j+1]
            feather(neck,pt(x-.061,y+j*.083,z),pt(x+.067,y-.126+j*.099,z+.223+.031*j),
                    .072,(0,1,0),color,deep if j>=0 else brown,arc=.017)

    # A continuous layer of laid feathers under the raised mane softens
    # the silhouette. Crests flatten at the shoulder and at the tail base.
    for i in range(14):
        t=i/13
        y=2.016-.347*t
        z=-1.46+.517*t
        x=.106+.087*t
        feather(neck,pt(x-.068,y-.082,z),pt(x+.016,y+.051,z+.14),
                .052,(0,1,0),slate if i%4 else earth,deep,arc=.017)
    for j in range(2):
        for i in range(13):
            t=(i+j*.37)/13
            x=.286+.05*sin(pi*t)
            y=1.477+.114*j+.034*sin(pi*t)
            z=-.835+.924*t
            feather(body,pt(x-.066,y,z),pt(x+.032,y-.102+j*.052,z+.23),
               .064,(0,1,0),earth if j==0 else slate,
               deep if (i//2+j)%3 else brown,arc=.016)

    # Digitigrade hindlimb. Hip, knee, ankle and ball pivots match the
    # inverse kinematics rig in RaptorVisual.cs. Sickle toe stays raised.
    thigh=Group('Thigh'+which,pt(.242,1.43,0),root)
    shin=Group('Shin'+which,pt(.242,.903,-.417),thigh)
    ankle=Group('Ankle'+which,pt(.242,.467,.158),shin)
    foot=Group('Foot'+which,pt(.242,.082,-.074),ankle)
    def mantle(i,u,v,p):
        x,y,z=p
        q=sin(21*y+11*z+.32*sin(x*31))
        c=mix(brown,'c27d3e',clamp((1.54-y)*2.3))
        c=mix(c,'e1b26e',clamp((1.12-y)*3.1))
        return mix(c,dusk,clamp((q-.28)*1.89)*.96)
    path(thigh,[(.217,1.696,.051,.063,.084),(.231,1.613,.036,.159,.197),
                (.252,1.435,-.012,.214,.248),(.262,1.302,-.089,.209,.257),
                (.269,1.137,-.211,.174,.227),(.258,1.004,-.338,.129,.181),
                (.25,.891,-.406,.112,.106),(.245,.832,-.42,.05,.05)],
         mantle,22,.85,'down',3)
    for i in range(10):
        t=i/9
        x=.402-.04*t
        y=1.53-.37*t
        z=.069-.315*t
        feather(thigh,pt(x-.023,y,z),pt(x+.018,y-.143,z+.178),.066,(0,1,0),
             brown if i%3 else ochre,slate if i%4 else ivory,arc=.022)
    path(shin,[(.244,.931,-.435,.082,.073),(.243,.877,-.367,.114,.112),
               (.246,.806,-.241,.127,.133),(.248,.687,-.09,.096,.108),
               (.246,.572,.066,.065,.071),(.243,.472,.158,.076,.081),
               (.242,.433,.163,.045,.043)],
         lambda i,u,v,p:mix(hide,mantle(i,u,v,p),clamp((p[1]-.51)*3)),16)
    path(ankle,[(.242,.515,.157,.05,.05),(.242,.465,.162,.072,.079),
                (.242,.35,.103,.055,.062),(.242,.221,.037,.05,.053),
                (.242,.108,-.042,.064,.066),(.242,.073,-.084,.077,.071)],
         lambda i,u,v,p:mix('443732','987455',clamp(v*.82)),14)
    for j in range(8):
        t=j/8
        y=.407-.285*t; z=.081-.166*t
        orb(ankle,pt(.242,y,z),(.048,.021,.022),mix(hide,'453b37',j%2*.42),8)
    orb(foot,pt(.242,.066,-.084),(.093,.061,.103),hide,14)
    for dx,dz in [(.136,.255),(.015,.316)]:
        # Broad weight-bearing toes, contact pads and dark claws.
        path(foot,[(.242+dx,.04,-dz-.041,.03,.026),(.242+dx*.83,.047,-dz+.039,.048,.041),
                   (.242+dx*.44,.048,-dz*.52,.043,.043),(.242+dx*.29,.061,-.069,.047,.045)],
             lambda i,u,v,p:mix('473730','83624b',v+.32),12,.77,'z')
        path(foot,[(.242+dx*1.16,.014,-dz-.109,.002,.002),(.242+dx*1.06,.046,-dz-.064,.012,.019),
                   (.242+dx,.048,-dz-.027,.026,.027),(.242+dx*.89,.041,-dz+.009,.032,.029)],nail,9,.58,'z')
    path(foot,[(.2,.059,-.084,.043,.054),(.175,.11,-.139,.039,.044),
               (.15,.172,-.179,.043,.052),(.138,.185,-.218,.043,.049)],hide,12)
    path(foot,[(.146,.18,-.206,.038,.044),(.137,.215,-.247,.038,.049),
               (.126,.218,-.313,.029,.043),(.119,.192,-.374,.021,.033),
               (.118,.143,-.421,.015,.021),(.117,.072,-.445,.001,.001)],
         lambda i,u,v,p:mix(black,'8d7765',clamp(v+.08)*.51),12,.72)
    # Forelimbs fold like wings with opposing palms and independent claws.
    arm=Group('Arm'+which,pt(.251,1.482,-.688),body)
    fore=Group('Fore'+which,pt(.397,1.161,-.451),arm)
    path(arm,[(.224,1.59,-.667,.071,.091),(.262,1.47,-.678,.126,.175),
              (.346,1.306,-.586,.103,.129),(.394,1.17,-.451,.077,.075),
              (.399,1.113,-.437,.042,.041)],mantle,16,.79,'down')
    path(fore,[(.394,1.17,-.451,.064,.067),(.431,1.119,-.568,.086,.094),
               (.466,1.103,-.739,.065,.069),(.479,1.133,-.892,.047,.064),
               (.49,1.14,-.985,.045,.068)],lambda i,u,v,p:mix('8f642f',dusk,v+.5),14)
    for j in range(12):
        t=j/11
        y=1.118+.04*t
        z=-.45-.53*t
        x=.429+.067*t
        # Layer the dark outer primaries beneath short barred coverts.
        for layer in range(2):
            a=.79 if layer else 1
            feather(fore,pt(x-.035+layer*.041,y+.051*layer,z),pt(x+.09-.045*t+.047*layer,
                   y-(.18+.18*t)*(a-.22*layer),z+(.419-.145*t)*(a-.285*layer)),
                   .058,(0,1,0),deep if not layer else ochre,
                   ('be9c6c' if j%7 in (0,1) else slate) if not layer else deep,
                   brown if not layer else ivory if j%4 in (1,2) else brown,.021)
    for j in range(3):
        x=.488+.022*(j-1); z=-1.075-.06*sin(j*1.8); y=.986+(j-1)*.07
        path(fore,[(.49,1.136+(j-1)*.032,-.951,.03,.03),
                   (x,1.105+(j-1)*.051,z+.038,.026,.032),
                   (x+.004,y+.031,z-.007,.021,.027)],'745238',10)
        path(fore,[(x+.005,y+.055,z,.02,.025),(x,y+.011,z-.018,.021,.029),
                   (x-.012,y-.052,z-.019,.015,.018),(x-.036,y-.093,z+.019,.008,.01),
                   (x-.054,y-.109,z+.075,.001,.001)],nail,9,.63)
# Emit one merged vertex-painted mesh per transform with a material slot per finish.
n=sum(g.finalize() for g in groups)
doc['buffers']=[{'byteLength':len(binary)}]
header=json.dumps(doc,separators=(',',':')).encode()
header+=b' '*(-len(header)%4)
out=Path(__file__).resolve().parents[1]/'Game'/'Art'/'Raptor.glb'
out.parent.mkdir(parents=True,exist_ok=True)
out.write_bytes(struct.pack('<4sIIII',b'glTF',2,28+len(header)+len(binary),len(header),0x4e4f534a)+header+struct.pack('<I4s',len(binary),b'BIN\x00')+binary)
print(f'{out} | {n} triangles | {len(groups)} nodes')
