"""Author Alderfall's trail kit in Blender 4.3.2, or re-export the edited file.

    blender -b --factory-startup --python-exit-code 1 -P Tools/MakeTrailGear.py
    blender -b Models/Equipment.blend --python-exit-code 1 -P Tools/MakeTrailGear.py -- --export

Both paths stage GLBs in Builds/Equipment. Geometry below uses metres with
+Y up, -Z forward. Rigid pieces are authored about the grip or seat origin.
"""
import bpy
import sys
from math import cos, sin, pi, tau
from mathutils import Vector as V, Matrix, geometry
from mathutils.bvhtree import BVHTree
from functools import lru_cache
from pathlib import Path

out=Path(__file__).resolve().parents[1]/'Builds'/'Equipment'
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
to_blender=Matrix(((1,0,0),(0,0,-1),(0,1,0)))
socket=Matrix.Rotation(pi,4,'Y') @ Matrix.Translation((0,2.397,-.578)) @ Matrix.Rotation(-.137,4,'X')
seat=socket @ Matrix.Translation((0,.168,0))
def display_matrix(m):
    return to_blender.to_4x4() @ m @ to_blender.to_4x4().transposed()

# The copper warms in sunlight. Stitching and cloth stay legible at dusk.
ink='211c28'
seam='38202a'
bark='522933'
dark='66302b'
hide='9c4828'
tan='c06631'
wax='ed9843'
gold='ffc161'
light='fff1b7'
bronze='a55524'
sea='114046'
jade='146666'
teal='268581'
aqua='73c1a4'
wool='e7bd81'
blue='142637'

@lru_cache(None)
def dye(h):
    return tuple(((v/255+.055)/1.055)**2.4 for v in bytes.fromhex(h))+(1.,)

def line(a,b,n):
    return [a+(b-a)*i/(n-1) for i in range(n)]

class Mesh:
    def __init__(self,name):
        self.name=name
        self.p=[]
        self.faces=[]
        self.colors=[]

    def face(self,points,c,normal=None):
        q=list(map(V,points))
        if normal is not None and (q[1]-q[0]).cross(q[2]-q[0]).dot(V(normal))<0:
            q.reverse()
        self.faces.append(tuple(range(len(self.p),len(self.p)+len(q))))
        self.p.extend(q)
        self.colors.append(c)

    def grid(self,rows,c,closed=False):
        for k,(a,b) in enumerate(zip(rows,rows[1:])):
            for i in range(len(a) if closed else len(a)-1):
                j=(i+1)%len(a)
                self.face([a[i],a[j],b[j],b[i]],c(k,i) if callable(c) else c)

    def done(self,group,transform=None,skin=False):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata([to_blender@q for q in self.p],[],self.faces)
        mesh.materials.append(mat)
        col=mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='CORNER')
        for poly,c in zip(mesh.polygons,self.colors):
            for i in poly.loop_indices: col.data[i].color=dye(c)
        obj=bpy.data.objects.new(self.name,mesh)
        folders[group].objects.link(obj)
        if transform is not None: obj.matrix_world=display_matrix(transform)
        if skin:
            obj.parent=rig
            obj.modifiers.new('Cinch','ARMATURE').object=rig
            groups={g.index:obj.vertex_groups.new(name=g.name) for g in body.vertex_groups}
            for i,p in enumerate(self.p):
                for k,w in weights[tuple(p)].items(): groups[k].add([i],w,'REPLACE')
        # Weld the individual facet corners without smearing the painted sides.
        import bmesh
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000012)
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        print(self.name, sum(len(f.vertices)-2 for f in mesh.polygons),'triangles')
        return obj

def tube(m,points,r,c,n=7,cap=True):
    pts=list(map(V,points))
    rows=[]
    for i,p in enumerate(pts):
        d=(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]).normalized()
        if i==0: u=min([X,Y,Z],key=lambda t:abs(t.dot(d)))
        v=d.cross(u).normalized()
        u=v.cross(d).normalized()
        radius=r[i] if isinstance(r,(tuple,list)) else r
        rows.append([p+radius*(cos(t*tau/n)*u+sin(t*tau/n)*v) for t in range(n)])
    m.grid(rows,c,True)
    if cap:
        m.face(rows[0][::-1],c(0,0) if callable(c) else c)
        m.face(rows[-1],c(len(pts)-2,0) if callable(c) else c)

def rod(m,a,b,r,c,n=7):
    tube(m,[a,b],r,c,n)

def disc(m,p,d,r,c,n=8):
    p=V(p)
    d=V(d)
    tube(m,[p,p+d*.78,p+d],[r,r,.69*r],c,n)

def octagon(p,u,v,cut=.23):
    return [V(p)+u*a+v*b for a,b in [(1,1-cut),(1-cut,1),(-1+cut,1),(-1,1-cut),
                                      (-1,-1+cut),(-1+cut,-1),(1-cut,-1),(1,-1+cut)]]

def block(m,p,u,v,w,c,rim=None):
    rings=[octagon(V(p)+w*t,u*s,v*s) for t,s in [(-1,.84),(-.76,1),(.76,1),(1,.84)]]
    m.grid(rings,lambda k,i:rim if k==2 and rim else c,True)
    m.face(rings[0],c,-w)
    m.face(rings[-1],c,w)

def crest(m,p,u,v):
    # Paired leaflets cut from warm and cool foil.
    def point(x,y):return V(p)+x*u+y*v
    m.face([point(-.07,-.96),point(.07,-.96),point(0,.75)],gold)
    for s in [-1,1]:
        a=point(0,1)
        b=point(0,.12)
        m.face([a,b,point(.29*s,.54)],light if s<0 else gold)
        for j in range(3):
            y=-.79+.321*j
            w=1-.11*j
            a=point(0,y)
            b=point(s*w,y+.73)
            m.face([a,b,point(s*.39*w,y+.5)],light if s<0 else gold)
            m.face([a,b,point(s*.78*w,y+.27)],gold if s<0 else wax)

def fit():
    # Cast from inside the ribcage to the actual rest surface. A nearest
    # point search from outside also picks up the swinging elbows and thighs.
    inv=socket.inverted()
    verts=[inv@(to_blender.transposed()@v.co) for v in body.data.vertices]
    body.data.calc_loop_triangles()
    triangles=[tuple(t.vertices) for t in body.data.loop_triangles]
    tree=BVHTree.FromPolygons(verts,triangles,all_triangles=True)
    @lru_cache(None)
    def drape(angle,z,h=.035):
        d=V((.69*sin(angle),.74*cos(angle),0)).normalized()
        pt,n,fi,_=tree.ray_cast(V((0,-.56,z)),d)
        assert pt is not None,(angle,z)
        tri=triangles[fi]
        uv=geometry.barycentric_transform(pt,*[verts[i] for i in tri],X,Y,Z)
        w={}
        for k,f in zip(tri,uv):
            for g in body.data.vertices[k].groups:
                w[g.group]=w.get(g.group,0.)+g.weight*max(0.,f)
        w=dict(sorted(w.items(),key=lambda p:-p[1])[:4])
        total=sum(w.values())
        pos=socket@(pt+d*h)
        weights[tuple(pos)]={k:v/total for k,v in w.items() if v>.0001}
        return pos

    cloth=Mesh('Mantle')
    # Cut back the corners over the moving shoulder. Follow the ribs with a
    # curved hem and two graduated layers of woven trim.
    def pad(a,z,extra=0):
        t=abs(a)/1.54
        return drape(a,z*(1-.18*t**5)+.052*t*t,.042+extra)
    bands=[-.642,-.608,-.583,-.515,-.499,-.436,-.26,-.08,.09,.25,.43,.505,.555,.575,.652,.679,.713]
    hues=[ink,wax,sea,wool,jade,sea,sea,sea,sea,sea,sea,jade,wool,sea,wax,ink]
    angles=line(-1.54,1.54,31)
    cloth.grid([[pad(t,z) for z in bands] for t in angles],lambda k,i:hues[i])
    for s in (-1,1):
        for a,b,c in [(1.276,1.325,jade),(1.325,1.35,wax),(1.35,1.464,teal),
                      (1.464,1.49,wool),(1.49,1.55,ink)]:
            cloth.grid([[pad(t*s,z,.014) for z in bands] for t in [a,b]],c)
        for z in line(-.546,.59,14):
            cloth.face([pad(s*t,z+dz,.023) for t,dz in [(1.369,0),(1.41,.032),(1.454,0),(1.41,-.032)]],gold)
        # Wide heart girth. The fork contracts under the ribcage.
        def girth(t,q):
            z=-.209+.026*cos(t*2)+q*(.072+.024*sin(t))
            return drape(s*t,z,.067 if t<1.62 else .041)
        ts=line(1.05,pi,23)
        cloth.grid([[girth(t,q) for q in [-1,-.8,-.68,.68,.8,1]] for t in ts],
                   lambda k,i:[ink,tan,dark,tan,ink][i])
        for a in [1.68,1.76]:
            cloth.grid([[drape(s*t,-.231+.098*q,.055) for q in (-1,1)] for t in (a,a+.038)],gold)
    cloth.done('Cloth',skin=True)

def saddle():
    m=Mesh('Tree')
    # Curved cantle and saddle tree with a broad, shadowed skirt.
    rows=[(-.45,.29,.136,.218),(-.33,.326,.133,.182),(-.18,.295,.125,.112),
          (0,.303,.123,.11),(.135,.341,.139,.126),(.244,.344,.212,.174),(.293,.304,.223,.212)]
    for h,c in [(0,hide),(-.094,seam)]:
        m.grid([[(x*w,y+h-r*x*x,z) for x in line(-1,1,11)] for z,w,y,r in rows],c)
    for s in [-1,1]:
        path=[V((s*w,y-r,z)) for z,w,y,r in rows]
        m.grid([path,[p-Y*.094 for p in path]],dark)
        tube(m,path,.018,wax,6)
        # Stirrup and grip coordinates match the authored seated clip.
        strap=[V((s*x,y,z)) for x,y,z in [(.258,.073,-.406),(.39,.019,-.453),
               (.51,-.066,-.455),(.605,-.113,-.431),(.66,-.151,-.395)]]
        tube(m,strap,.031,dark)
        tube(m,[v-Z*.028 for v in strap],.008,wax,5)
        stirrup=[(.66,-.153),(.732,-.195),(.745,-.304),(.728,-.348),(.581,-.348),(.565,-.304),(.578,-.195),(.66,-.153)]
        tube(m,[(s*x,y,-.395) for x,y in stirrup],.013,gold,6)
        block(m,(s*.655,-.35,-.395),X*.091,Y*.021,Z*.052,dark,tan)
        disc(m,(s*.733,-.296,-.395),X*s*.026,.022,gold)
        rod(m,(s*.226,.038,-.44),(s*.21,.19,-.436),.031,seam)
        disc(m,(s*.2,.187,-.436),X*s*.046,.034,gold)
    for z,y,r,c in [(-.435,.132,.052,dark),(.27,.216,.062,tan)]:
        tube(m,[(x*.324,y-.184*x*x,z-.066*x*x) for x in line(-1,1,11)],r,c)
    rod(m,(-.213,.192,-.436),(.213,.192,-.436),.025,hide,10)
    for x in [-.126,.126]:
        rod(m,(x-.042,.192,-.436),(x+.042,.192,-.436),.027,seam,10)
    # Dyed bedroll with spiralled ends and tie-downs.
    for s in [-1,1]:
        rod(m,(s*.231,.078,.213),(s*.231,.14,.424),.046,seam)
    rod(m,(-.421,.165,.433),(.421,.165,.433),.122,jade,12)
    for s in [-1,1]:
        end=V((s*.422,.165,.433))
        disc(m,end,s*X*.012,.121,sea,12)
        disc(m,end+X*s*.011,s*X*.008,.099,teal,12)
        tube(m,[end+X*s*.021+(Y*cos(a)+Z*sin(a))*(.01+.0055*a) for a in line(0,4.5*pi,26)],.007,sea,4)
        for x,w,r,c in [(.281,.045,.132,seam),(.28,.032,.135,hide),(.388,.012,.126,wool)]:
            rod(m,(s*x-w,.165,.433),(s*x+w,.165,.433),r,c,12)
        block(m,(s*.28,.18,.564),X*.034,Y*.036,Z*.009,gold,light)
    m.done('Saddle',seat)

def packs():
    # Panniers are supported from the wooden tree, outside the thigh arc.
    m=Mesh('Bags')
    rack=Mesh('PackFrame')
    for s in [-1,1]:
        u=X*s
        for z in [.084,.517]:
            path=[(.184,.057),(.345,.006),(.472,-.071),(.612,-.195),(.722,-.357),(.745,-.411)]
            tube(m,[(s*x,y,z) for x,y in path],.046,dark)
            tube(m,[(s*x,y+.031,z) for x,y in path],.019,tan)
        p=V((s*.771,-.502,.314))
        block(m,p,Z*.334,Y*.272,u*.136,seam,ink)
        block(m,p+u*.018,Z*.322,Y*.258,u*.134,hide,dark)
        # Curved piped lid shading a pair of full-length leather straps.
        def lid(t,z):
            return p+u*t[0]+Y*(t[1]+.084*z*z)+Z*(z*.334)
        profile=[(-.118,.169),(-.109,.258),(-.061,.282),(.103,.283),(.163,.228),(.174,.11),(.178,-.062)]
        zs=line(-1,1,9)
        m.grid([[lid(t,z) for z in zs] for t in profile],lambda k,i:[dark,hide,tan,hide,hide,hide][k])
        for h,k,c in [(-.069,-.034,seam),(-.034,-.013,wax),(-.012,.01,bronze)]:
            m.grid([[lid((.182,y),z) for z in zs] for y in [h,k]],c)
        for sign in [-1,1]:
            tube(m,[lid(t,sign) for t in profile],.012,seam,5)
            q=p+sign*Z*.221
            belt=[(.171,-.223),(.179,-.145),(.197,.031),(.185,.216),(.102,.304),(-.09,.292)]
            m.grid([[q+u*x+Y*y+Z*e for e in [-.043,-.032,.032,.043]] for x,y in belt],
                   lambda k,i:seam if i!=1 else dark)
            for h in [-.164,.134]:
                disc(m,q+u*(.174 if h<0 else .19)+Y*h,u*.019,.017,gold)
            f=q+u*.205-Y*.028
            tube(m,[f+Y*a+Z*b for a,b in [(-.048,0),(-.048,.056),(.048,.056),(.048,-.056),(-.048,-.056),(-.048,0)]],.01,gold,5)
            rod(m,f-Y*.015,f+Y*.054,.007,wax,5)
        # Enamel lozenge with a split leaf like Finch's cape clasp.
        q=p+u*.185+Y*.097
        for d,l,c in [(0,.154,ink),(.004,.141,wax),(.008,.125,sea)]:
            m.face([q+u*d+t*l for t in (Y,Z,-Y,-Z)],c,u)
        crest(m,q+u*.014,Z*.061,Y*.105)
        for j in range(6):
            t=j*.049-.145
            rod(m,p+u*.157+Z*t-Y*.197,p+u*.157+Z*(t+.026)-Y*.197,.004,wool,4)
        # Raised pack frame with a shaped yoke and brass wear plates.
        for z in [-.32,.243]:
            rod(rack,(0,.135,z),(s*.722,.135,z),.05,tan)
            for x in [.247,.51]:
                rod(rack,(s*x,.135,z),(s*(x+.023),.135,z),.056,sea)
            tube(rack,[(s*.25,.125,z),(s*.37,-.015,z),(s*.58,-.211,z),(s*.701,-.29,z)],.059,dark)
            if z<0:
                tube(rack,[(s*.701,-.29,z),(s*.739,-.395,-.264),(s*.735,-.52,-.22)],.048,hide)
                disc(rack,(s*.75,-.463,-.245),u*.045,.049,gold)
            rod(rack,(s*.693,.107,z),(s*.773,.339,z),.043,hide)
            disc(rack,(s*.773,.339,z),Y*.051,.05,gold)
        for x in [.233,.48]:
            block(rack,(s*x,.165,-.046),X*.093,Y*.042,Z*.433,jade,teal)
        block(rack,(s*.622,.083,-.053),X*.059,Y*.052,Z*.448,dark,tan)
    m.done('Packs',seat)
    rack.done('Harness',seat)

def loads(riding):
    # Move the load aft of the stirrups on a ridden animal.
    for full in [False,True]:
        m=Mesh(('Rear' if riding else '')+('FullLoad' if full else 'ShortLoad'))
        for s in [-1,1]:
            # Two clear load states, with end grain, bark and crossed lashings.
            centers=[(.59,.307),(.397,.31),(.515,.487)] if full else [(.542,.311)]
            if riding:
                centers=[(.692,-.074),(.868,-.039)] if full else [(.74,-.076)]
            for i,(x,y) in enumerate(centers):
                az=(.095 if riding else -.49)+.079*i
                end=(1.362 if riding else 1.207)-.102*i
                a=V((s*x,y,az))
                b=V((s*x,y,end))
                tube(m,[a,b],.107,lambda k,j:[dark,hide,bark,dark,tan,hide,dark,bark,hide][j],9)
                for j in range(5):
                    t=j*tau/5+.3*i
                    q=(X*cos(t)+Y*sin(t))*.102
                    tube(m,[a+q+Z*(.07+.082*j),b+q-Z*(.28-.05*j)],[.008,.003],tan,4)
                for o,d in [(a,-Z),(b,Z)]:
                    for l,r,c in [(0,.094,wool),(.004,.075,hide),(.008,.065,wax),(.012,.037,tan)]:
                        m.face([o+d*l+(X*cos(t)+Y*sin(t))*r for t in line(0,tau*8/9,9)],c,d)
                    m.face([o+d*.016+X*.082,o+d*.016+X*.023+Y*.024,o+d*.016+X*.062+Y*.022],dark,d)
            for z in ([.233,.516,1.02] if riding else [-.258,.216,.904]):
                ring=[(.23,.181),(.293,.38),(.463,.605),(.574,.60),(.701,.379),(.73,.135)] if full else [(.36,.16),(.433,.37),(.481,.427),(.60,.427),(.666,.352),(.703,.15)]
                if riding:
                    ring=[(.556,-.205),(.603,.014),(.913,.097),(.998,-.025),(.935,-.227)] if full else [(.60,-.207),(.645,-.003),(.728,.053),(.83,.011),(.894,-.21)]
                    if z>1: ring+=[(.675,-.199),ring[0]]
                    else: ring+=[(.915,-.345)]
                else:
                    if z>.5: ring+=[(.47,.165),ring[0]]
                tube(m,[(s*x,y,z) for x,y in ring],.031,seam,6)
                tube(m,[(s*x,y+.012,z) for x,y in ring],.022,wool,6)
                disc(m,(s*ring[-2][0],ring[-2][1],z),X*s*.034,.024,gold)
        m.done(('Saddle supplies' if riding else 'Full load') if full else ('Saddle cargo' if riding else 'Light load'),seat)

# The tools are authored around the closed fist, with the working end at -Z.
# The reed pipe uses the lip instead, to preserve the two handed animation.
flake=['162432','243747','365063','517481','7fa3aa','bedad2','f1f5d8']
def ash(m,a,b,r=.021,tip=.017):
    ts=[a,a+.006,a+.029,.5*(a+b),b-.021,b-.005,b]
    rs=[r*.76,r,r*.98,(r+tip)*.484,tip,tip,tip*.75]
    tube(m,[Z*t for t in ts],rs,lambda k,i:gold if k in (0,5) else [tan,hide,tan,hide,tan,wax,tan,hide,dark,hide,tan,wax][i],12)
    for k in range(6):
        u=X*cos(.26+k*pi/6)+Y*sin(.26+k*pi/6)
        d=Z.cross(u)
        z0=a+.054+k*.013
        z1=b-.089-k*.02
        def point(t,l):
            z=z0+(z1-z0)*t
            return Z*z+u*((r*(b-z)+tip*(z-a))/(b-a)+.00025)+l*d
        m.face([point(0,0),point(.46,.0011),point(.8,.0017),point(1,.002),point(.58,-.0012)],dark if k%2 else gold)

def wraps(m,z,r,w,c=jade):
    for t,q,shade in [(0,w+.012,ink),(0,w,c),(-w*.5,.003,gold),(w*.5,.003,wax)]:
        radius=r+(.0008 if t else 0)
        rod(m,Z*(z+t-q*.5),Z*(z+t+q*.5),radius,shade,12)
    for i in range(3):
        a=z+w*(.27*i-.28)
        rod(m,Z*a,Z*(a+.0022),r+.0007,teal if c==jade else tan,12)

def haft(m,top,bottom,r=.021):
    ash(m,top,bottom,r,.018)
    rod(m,Z*(-.069),Z*.079,r+.0015,seam,10)
    for j in range(9):
        t=-.068+j*.016
        rod(m,Z*t,Z*(t+.013),r+.0028,dark if j%2 else hide,10)
    for z in [-.082,.09]:
        wraps(m,z,r+.004,.02)
    disc(m,Z*(bottom-.01),Z*.011,.021,bronze,10)
    rod(m,Z*(bottom-.022),Z*(bottom-.012),.0194,jade,10)

def jewel(m,p,u,v,n):
    for h,s,c in [(0,1.12,ink),(.001,1.03,wax),(.002,.925,sea)]:
        m.face([p+n*h+t*s for t in (v,u,-v,-u)],c,n)
    crest(m,p+n*.003,u*.52,v*.68)

def knap(m,coords,heart,thick,at,cut):
    # Split the broad dark core into a few long, irregular flake scars.
    pts=[V((x*.001,y*.001)) for x,y in coords]
    center=V((heart[0]*.001,heart[1]*.001))
    for sign in [-1,1]:
        def p(v,d=0):return at(v.x,v.y,sign*thick*d)
        def bevel(i):
            v=pts[i]
            return p(v.lerp(center,.162+.091*(i%3)),.33+.1*(i%4))
        for i,v in enumerate(pts):
            j=(i+1)%len(pts)
            a,b=p(v),p(pts[j])
            q,w=bevel(i),bevel(j)
            mid=a.lerp(b,.54).lerp(q,.31)
            k=i in cut
            m.face([a,b,mid],flake[6 if k else 3])
            m.face([mid,b,w],flake[(5-i%2) if k else 2])
            m.face([mid,w,q],flake[(3+i%2) if k else (1+i%3)])
            m.face([a,mid,q],flake[5 if k else 4])
            # Offset the inner scar line along the length of the stone.
            # A long spine with staggered chips avoids a radial pinwheel.
            def ridge(k):
                delta=pts[k]-center
                t=V((.57*delta.x,.09*delta.y)) if thick>.03 else V((.08*delta.x,.52*delta.y))
                return p(center+t,.82+.055*(k%4))
            r,t=ridge(i),ridge(j)
            m.face([q,w,r],flake[[1,2,1,3,1,2,2][i%7]])
            m.face([r,t,w],flake[[2,1,1,2,3][i%5]])
            m.face([r,t,p(center,1)],flake[2 if i%4 else 1])
            if k:
                m.face([q,q.lerp(w,.18),q.lerp(r,.43)+V(at(0,0,sign*.0007))-V(at(0,0,0))],flake[4])

def lacing(m,z,r):
    # The broad jade saddle is crossed by two flax bands, on both sides.
    for s in [-1,1]:
        block(m,(0,r*s,z),X*.032,Z*.042,Y*.007,sea,teal)
        for a in [-1,1]:
            for i in [-1,1]:
                x=a*.027
                y=r+.006+(a+1)*.0025
                tube(m,[(.009*a,.009*s,z-.058),(x+.004*i,s*y,z-.033),
                        (-x+.004*i,s*y,z+.034),(-.008*a,.011*s,z+.061)],
                     .0044,wool if i<0 else wax,5)
        disc(m,V((0,s*(r+.009),z)),Y*s*.007,.018,sea)
        jewel(m,V((0,s*(r+.016),z)),X*.019,Z*.028,Y*s)

def axe():
    m=Mesh('Axe')
    haft(m,-.351,.144)
    wraps(m,-.211,.024,.039)
    knap(m,[(62,-335),(58,-273),(-.5,-258),(-63,-254),(-112,-224),(-139,-202),
            (-161,-236),(-169,-272),(-166,-299),(-171,-306),(-164,-342),(-148,-366),
            (-102,-348),(-31,-339)],(-52,-298),.034,lambda x,z,y:V((x,y,z)),range(5,11))
    lacing(m,-.299,.034)
    return m

def spear():
    # Same grip and 1.38 m reach as the thrust and collision reference.
    m=Mesh('Spear')
    haft(m,-1.17,.36,.019)
    knap(m,[(0,-1380),(38,-1292),(56,-1210),(34,-1166),(13,-1148),
            (-14,-1148),(-34,-1168),(-55,-1212),(-35,-1299)],
         (0,-1220),.018,lambda x,z,y:V((x,y,z)),[0,1,6,7,8])
    rod(m,-Z*1.174,-Z*1.079,.021,sea,12)
    wraps(m,-1.158,.023,.03)
    wraps(m,-1.088,.022,.016)
    for side in [-1,1]:
        for i in range(4):
            z=-1.142+i*.011
            rod(m,V((-.019,.014*side,z)),V((.019,.014*side,z+.014)),.003,wax if i%2 else gold,6)
    wraps(m,.316,.020,.024)
    return m

def hammer():
    m=Mesh('Hammer')
    haft(m,-.357,.139)
    z=-.291
    wraps(m,-.204,.024,.033)
    rows=[]
    for x,r in [(-.131,.037),(-.123,.05),(-.104,.057),(-.061,.055),(-.037,.047),
                (.036,.047),(.059,.056),(.101,.054),(.119,.048),(.128,.036)]:
        rows.append(octagon((x,0,z),Y*r,Z*r*1.12,.36))
    for k,(a,b) in enumerate(zip(rows,rows[1:])):
        for j in range(8):
            q=(j+1)%8
            points=[a[j],a[q],b[q],b[j]]
            mid=sum(points,V((0,0,0)))/4
            base=[4,3,1,0,1,0,2,3,4][k]
            for i,t in enumerate(points):
                m.face([t,points[(i+1)%4],mid],flake[base+(j+i+k*3)%3])
    for row in (rows[0],rows[-1]):m.face(row,flake[2])
    for side in [-1,1]:
        t=.074*side
        m.grid([octagon((x,0,z),Y*.0574,Z*.064,.36) for x in (t-.006,t+.006)],gold,True)
    lacing(m,z,.057)
    return m

def hoe():
    m=Mesh('Hoe')
    haft(m,-.453,.278)
    z=-.399
    o=Z*z
    along=V((-.73,-.59,.346)).normalized()
    across=V((-.59,.73,0)).normalized()
    normal=along.cross(across)
    def pt(l,w,h=0):return o+along*l+across*w+normal*h
    rod(m,pt(-.036,0),pt(.088,0),.032,hide,10)
    for t,c in [(-.026,gold),(.034,sea),(.05,wax),(.064,wool)]:
        rod(m,pt(t,0),pt(t+.011,0),.034,c,10)
    knap(m,[(64,-22),(96,-38),(134,-73),(169,-93),(197,-94),(211,-64),(214,-31),
            (209,-18),(216,8),(211,53),(201,88),(171,94),(140,77),(98,41),(64,25)],
         (136,0),.023,pt,range(4,10))
    wraps(m,z+.054,.025,.037)
    for k in [-1,1]:
        for i in [-1,1]:
            rod(m,pt(-.016,.03*k,.035*i),pt(.033,-.03*k,.035*i),.0048,wool,6)
    return m

def bloom():
    m=Mesh('Bloom')
    rod(m,Z*.119,-Z*.212,.006,'4c8643')
    for s in [-1,1]:
        a=-Z*(.101+.016*s)
        b=a+X*(.076*s)-Z*.044
        for i in [-1,1]:
            m.face([a,a.lerp(b,.51)+Y*.008,b,a.lerp(b,.51)+i*Z*.023],['32744d','95ba42'][int(i>0)])
    for layer in range(2):
        for i in range(11):
            a=i*tau/11+layer*.29
            u=(X*cos(a)+Z*sin(a))*(.079-.026*layer)
            v=u.cross(Y)*.27
            p=-Z*.215+Y*layer*.015
            tip=p+u+Y*.016
            for s in [-1,1]:
                m.face([p,p+u*.57+v*s+Y*.008,tip,p+u*.59+Y*.016],
                       [wax,'ffba1c','ffda32',light][2*layer+int(s>0)])
    disc(m,-Z*.215+Y*.012,Y*.02,.029,'9e441e',10)
    disc(m,-Z*.215+Y*.031,Y*.003,.017,'e57518',10)
    return m

def pipe():
    m=Mesh('ReedPipe')
    ash(m,-.821,-.014,.018,.022)
    for z in [-.757,-.569,-.419,-.255,-.108]:
        wraps(m,z,.0235,.037)
    for s in [-1,1]:
        rod(m,(s*.015,.01,-.74),(s*.018,.007,-.284),.0033,gold,6)
    for i in range(4):
        z=-.704+i*.036
        m.face([(-.008,.0189,z),(.0,.0196,z-.021),(.008,.0189,z),(0,.0196,z-.01)],sea)
    for k in range(3):
        z=-.195+.026*k
        disc(m,Z*z+Y*.021,Y*.003,.007,light)
        disc(m,Z*z+Y*.024,Y*.001,.005,ink)
    rod(m,-Z*.82,-Z*.792,.02,sea,10)
    rod(m,-Z*.822,-Z*.817,.021,gold,10)
    rod(m,-Z*.824,-Z*.822,.015,ink,10)
    rod(m,-Z*.029,Z*.0,.018,dark,10)
    jewel(m,V((0,.023,-.248)),X*.012,-Z*.024,Y)
    disc(m,V((0,.02,-.757)),Y*.012,.005,wool)
    return m

def dart():
    m=Mesh('DartBand')
    for t in [-.53,-.228]:
        rod(m,Z*(t-.007),Z*(t+.007),.024,'ec5032',12)
    return m

def sleeve(m,wrist,arm,length=2.3):
    tube(m,[wrist+arm*t for t in [0,.58,.81,length]],[.038,.049,.055,.077],sea,12)
    for a,b,r,c in [(.012,.35,.043,seam),(.024,.073,.045,wax),(.086,.278,.045,jade),(.15,.17,.046,aqua),
                    (.286,.31,.047,gold),(.36,.62,.051,dark),(.39,.42,.052,hide),(.575,.606,.052,tan)]:
        rod(m,wrist+arm*a,wrist+arm*b,r,c,12)

def loose_sleeve():
    m=Mesh('Sleeve')
    sleeve(m,V((0,0,0)),Z*.25,2)
    return m

def glove(pipe,split=False):
    # Continuous tapered loops around each digit, folded over the shaft.
    m=Mesh('Grip' if split else 'PipeGlove' if pipe else 'Glove')
    wrist=V((.074,-.017,.018))
    arm=V((.25,-.162,.15) if pipe else (.219,.087,.198))-wrist
    if not split:sleeve(m,wrist,arm)
    tube(m,[wrist+arm*.06,wrist,(.051,-.004,.013),(.036,.006,0),(.024,.013,0)],[.032,.038,.048,.045,.028],bark,10)
    for i in range(4):
        z=.033-.0218*i
        a=[.003,0,.002,.009][i]
        path=[(.053,.003,z*.89),(.035,.02,z),(.019,.028,z),(-.009,.03,z),(-.024,.023,z),(-.031,.01,z),
              (-.031,-.008,z),(-.024,-.017,z),(-.017,-.018,z)]
        tube(m,[(x+a,y-a*.46,z0) for x,y,z0 in path],
            [.017,.015,.014,.012,.0119,.0117,.011,.010,.007],
            lambda k,j:[bark,dark,'79402f','904a33','9f5535','70372a',dark,seam][k] if j not in (2,6) else bark,8)
        joint=V((-.013+a,.029-.46*a,z))
        end=V((-.025+a,.022-.46*a,z))
        for side in [-1,1]:
            rod(m,joint+Z*.007*side,end+Z*.007*side,.00083,tan,4)
        rod(m,joint+Z*.007,joint-Z*.007,.001,bark,4)
    sign=1 if pipe else -1
    tube(m,[(.059,-.015,.018),(.038,-.024,.021*sign),(.011,-.031,.04*sign),(-.012,-.026,.048*sign),(-.026,-.012,.047*sign),(-.027,.004,.046*sign)],
         [.027,.024,.019,.016,.014,.009],lambda k,j:[bark,dark,hide,hide,tan][k],9)
    return m

def field_kit():
    # Arrange the objects on a second workbench for individual editing.
    for index,m in enumerate([axe(),hammer(),hoe(),spear(),bloom(),pipe(),dart(),glove(False),glove(True),loose_sleeve(),glove(False,True)]):
        m.done('Tools' if index<7 else 'Hands',Matrix.Translation((1.5+index*.45,1,0)))

def generate_requested():
    """All prop families stage edits in a separate background process."""
    if not bpy.app.background:
        raise RuntimeError("Use background mode to preserve your editing session")
    if '--export' in sys.argv:
        if not bpy.data.filepath:
            raise RuntimeError("Open the edited .blend before running --export")
        return False
    if bpy.data.filepath:
        raise RuntimeError("Use -- --export with an edited .blend, or --factory-startup for a new study")
    return True

def prepare():
    global body,rig,mat,folders,weights
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=str(out.parents[1]/'Game/Art/Bracken.glb'),import_pack_images=True)
    body=bpy.data.objects['Folio']
    rig=body.parent
    rig.data.pose_position='REST'
    rig.animation_data_clear()
    for bone in rig.pose.bones:
        bone.matrix_basis=Matrix.Identity(4)
    rig.show_in_front=False
    rig.data.display_type='STICK'
    weights={}
    mat=bpy.data.materials.new('Alderfall • pigment')
    mat.use_nodes=True
    mat.use_backface_culling=False
    nodes=mat.node_tree.nodes
    color=nodes.new('ShaderNodeVertexColor')
    color.layer_name='Pigment'
    color.location=(-600,100)
    mat.node_tree.links.new(color.outputs['Color'],nodes['Principled BSDF'].inputs['Base Color'])
    folders={}
    for title in ['Cloth','Packs','Saddle','Harness','Full load','Light load','Saddle supplies','Saddle cargo','Tools','Hands']:
        group=bpy.data.collections.new(title)
        bpy.context.scene.collection.children.link(group)
        folders[title]=group

def export():
    # Staging is deliberately separate from the editable, assembled model.
    for layer in bpy.context.view_layer.layer_collection.children:
        layer.exclude=False
        layer.collection.hide_viewport=False
    for obj in bpy.context.scene.objects:
        obj.hide_set(False)
    def glb(name,meshes):
        bpy.ops.object.select_all(action='DESELECT')
        for key in meshes:
            obj=bpy.data.objects[key]
            if key not in ('Mantle','Pip'):
                obj.matrix_world=Matrix.Identity(4)
            obj.select_set(True)
        bpy.context.view_layer.update()
        bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),use_selection=True,export_animations=False,
            export_materials='EXPORT',export_vertex_color='ACTIVE',export_texcoords=False,
            export_yup=True,export_skins=True,export_def_bones=False,export_rest_position_armature=True)
    glb('TrailGear',['Pip','Mantle','Tree','Bags','PackFrame','ShortLoad','FullLoad','RearShortLoad','RearFullLoad'])
    if 'ReedPipe' in bpy.data.objects:
        glb('Reed',['ReedPipe'])
        glb('FieldKit',['Axe','Hammer','Hoe','Spear','Bloom','Glove','PipeGlove','DartBand','Sleeve','Grip'])

if __name__=='__main__':
    out.mkdir(parents=True,exist_ok=True)
    if generate_requested():
        prepare()
        fit()
        saddle()
        packs()
        loads(False)
        loads(True)
        field_kit()
        for name in ['Harness','Full load','Light load','Saddle supplies','Saddle cargo']:
            folders[name].hide_viewport=True
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'Equipment.blend'),compress=True)
    export()
