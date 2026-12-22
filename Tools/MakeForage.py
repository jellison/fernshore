"""Alderfall understory. Run from the repository root with Blender 4.3.2.

blender -b --factory-startup --python-exit-code 1 -P Tools/MakeForage.py
blender -b Models/Forage.blend --python-exit-code 1 -P Tools/MakeForage.py -- --export
"""
import sys
from pathlib import Path
from math import sin, cos, tau
from random import Random
import bpy
from mathutils import Matrix, Vector as V

sys.path.insert(0,str(Path(__file__).resolve().parent))
import MakeTrailGear as kit
from MakeTrailGear import X,Y,Z,Mesh,tube,rod
out=Path(__file__).resolve().parents[1]/'Builds'/'Forage'
out.mkdir(parents=True,exist_ok=True)

def radial(a):
    return X*cos(a)+Z*sin(a)

def ring(center,u,v,r,n):
    return [center+(u*cos(i*tau/n)+v*sin(i*tau/n))*r for i in range(n)]

def fan(m,row,peak,c):
    for i,a in enumerate(row):
        m.face([a,row[(i+1)%len(row)],peak],c[i%len(c)] if isinstance(c,list) else c)

# A bright spine and a crease down each flank. The blade splits at the knee.
def blade(m,base,d,reach,rise,w,colors,bend=.14):
    a=base+d*reach*.45+Y*(rise*.69+bend)
    b=base+d*reach+Y*rise+d.cross(Y)*w*.52
    for side in [-1,1]:
        edge=a+d.cross(Y)*w*side-(Y+d)*w*.37
        m.face([base,a,edge],colors[0 if side<0 else 1])
        m.face([a,b,edge],colors[1 if side<0 else 2])

def sun(m,p,d,scale):
    axis=(Y+d*.59).normalized()
    u=d.cross(Y)
    v=axis.cross(u)
    # Sepals sit below two offset whorls. A darker honey ring frames the seed head.
    for layer in range(2):
        for i in range(10):
            a=(i+.47*layer)*tau/10
            ray=(u*cos(a)+v*sin(a))*scale
            side=axis.cross(ray)*(.043-.013*layer)
            q=p+axis*(.006+layer*.023)*scale
            mid=q+ray*(.133-layer*.055)
            tip=q+ray*(.185-layer*.062)+axis*scale*(.013+.038*layer+.028*sin(i*13.4))
            for s in [-1,1]:
                edge=mid+s*side+axis*scale*.017
                m.face([q,edge,tip,mid],['ed7919','ffad1d','ffca25','fff27e'][layer*2+int(s>0)])
    rows=[ring(p+axis*y*scale,u,v,r*scale,10) for y,r in [(-.023,.029),(.01,.072),(.047,.058),(.054,.046)]]
    m.grid(rows,lambda k,i:['5f7525','a94418','fc9d23'][k],True)
    fan(m,rows[-1],p+axis*.066*scale,['7e341c','562032','8d381f'])
    for i in range(10):
        m.face([rows[2][i],rows[2][(i+1)%10],rows[3][i]+axis*.009],'ffe987')

def bell(m,p,d,scale):
    axis=(d*.43-Y).normalized()
    u=d.cross(Y)
    v=axis.cross(u)
    rows=[ring(p+axis*y*scale,u,v,r*scale,10)
          for y,r in [(-.012,.029),(.027,.082),(.085,.086),(.161,.072),(.215,.124)]]
    for i in range(10):
        if i%2:
            rows[4][i]+=axis*scale*.038
            rows[1][i]+=axis*scale*.018
    hues=[('5c803d','b3be57'),('5b356d','8f5bc5'),('7031a7','c076ed'),('9d4dc8','da8df5')]
    m.grid(rows,lambda k,i:hues[k][i%2],True)
    # Recurved points, wine-colored throat and a pair of hanging anthers.
    inner=ring(p+axis*.194*scale,u,v,.073*scale,10)
    m.grid([rows[4],inner],'642a8e',True)
    fan(m,inner,p+axis*.132*scale,'391e54')
    for k in [-1,1]:
        a=p+axis*.16*scale+u*.022*k*scale
        b=a+axis*(.115+.016*k)*scale
        rod(m,a,b,.006*scale,'ffd372',3)
        rod(m,b-axis*.012,b+axis*.012,.015*scale,'ffac29',4)

def plume(m,p,d,scale):
    axis=(Y+d*.44).normalized()
    u=d.cross(Y)
    v=axis.cross(u)
    colors=['1f526b','2778aa','359fce','85dcf7','dbfaff']
    for k in range(4):
        n=5
        q=p+axis*.066*k*scale
        ring0=ring(q,u,v,.027*scale,n)
        ring1=ring(q+axis*.071*scale,u,v,(.072-.006*k)*scale,n)
        for i in range(n):
            j=(i+1)%n
            peak=ring1[i]+axis*.091*scale+(ring1[i]-q)*.19
            m.face([ring0[i],ring0[j],ring1[j],peak],colors[min(k+i%2,4)])
            m.face([ring0[i],peak,ring1[(i-1)%n]],colors[k+1])
    fan(m,ring1,q+axis*.212*scale,'b9ecf6')

def stand(m,kind,seed,cut):
    rng=Random(351+seed*219)
    is_reed=kind=='Reed'
    is_bell=kind=='Poppy'
    green=['204736','547a38','a1b635'] if kind=='Bloom' else ['173f3d','317353','71af5b']
    count=8 if is_reed else 5
    for i in range(count):
        d=radial(i*2.4+seed)
        s=rng.uniform(.76,1.025) if i else 1.015
        p=d*(rng.uniform(.19,.355) if i else .028)-Y*.08
        high=(1.05 if is_bell else 1.01 if is_reed else .98)*s
        b=p+Y*high*.43+d*.061-d.cross(Y)*.052
        tip=p+Y*high+d*(.182 if i else .04)
        r=.012 if is_reed else .015
        if cut:
            end=p.lerp(b,.49+.159*sin(i*11.3))
            rod(m,p,end,r,green[1],5)
            rod(m,end,end+Y*.019,r+.002,'edc87b',5)
            continue
        pts=[p,b,tip]
        if is_bell:
            pts=[p,b,tip-Y*.073,tip+d*.114,tip+d*.198-Y*.057]
        tube(m,pts,r,lambda k,j:green[(int(j%2==0)+int(k>0))],5)
        if is_reed:
            plume(m,tip,d,s)
        elif is_bell:
            bell(m,pts[-1],d,s)
        else:
            sun(m,tip,d,s)
        if not is_reed:
            for sign in [-1,1]:
                blade(m,b.lerp(tip,.09+.14*sign),(d.cross(Y)+d*.41)*sign,.24,.144,.081,green,.042)
    for i in range(13 if cut else 34):
        a=i*2.4+seed
        d=radial(a)
        p=d*rng.uniform(.061,.285)-Y*.052
        h=rng.uniform(.1,.22) if cut else rng.uniform(.33,.92) if is_reed else rng.uniform(.15,.47)
        blade(m,p,radial(a+.35),rng.uniform(.15,.43),h,.031 if is_reed else .083,green,.062 if cut else .123)

def flint(m,seed,cut):
    rng=Random(seed+37)
    def shard(p,h,w,rise):
        n=7 if h>.18 else 5
        rim=[radial((i+rng.uniform(-.26,.26))*tau/n)*w*rng.uniform(.82,1.18) for i in range(n)]
        low=[p+d*.73-Y*.08 for d in rim]
        high=[p+d+Y*rng.uniform(.24,.58)*h for d in rim]
        m.grid([low,high],lambda k,i:['132a3b','253b4b','39465a'][i%3],True)
        inner=[p+(d*rng.uniform(.42,.71)+rise*w)+Y*h*(.83+d.dot(rise)) for d in rim]
        for i in range(n):
            j=(i+1)%n
            a,b,c,d=high[i],high[j],inner[j],inner[i]
            # Cold fresh fracture with a narrow chalk lip above each flake scar.
            e=d.lerp(a,.245)
            f=c.lerp(b,.071)
            m.face([a,b,e],rng.choice(['253849','335567','274454']))
            m.face([b,f,e],rng.choice(['477688','63849a','506373']))
            m.face([d,e,f,c],rng.choice(['8fb7de','b2dff7','edfefe']))
        fan(m,inner,p+rise*w*.5+Y*h,['587397','314969','6382a6','385876'])
    for i in range(7):
        d=radial(i*2.4)
        shard(d*rng.uniform(.27,.74),rng.uniform(.037,.125),rng.uniform(.056,.122),d*.32)
    if cut:return
    shard(-Z*.05,.52,.387,X*.22-Z*.14)
    for i in range(4):
        d=radial(i*1.65+seed)
        shard(d*.416,rng.uniform(.2,.37),rng.uniform(.191,.275),-d*.22)

def log(m,a,b,r,pale,rng,n=10):
    d=(b-a).normalized()
    u=d.cross(Y).normalized()
    v=d.cross(u)
    rays=[u*cos(i*tau/n)+v*sin(i*tau/n) for i in range(n)]
    facets=['6e3b29','48272c','78442c','935332','502a23'] if not pale else ['d59454','ffca83','a76037','e6aa73','b97b49']
    rows=[]
    for k,t in enumerate([0,.37,.74,1.0]):
        p=a.lerp(b,t)
        if k in (1,2):p+=u*r*rng.uniform(-.32,.32)+Y*r*.13
        rows.append([p+ray*r*(1.07-.34*t)*rng.uniform(.9,1.09)+d*r*rng.uniform(-.28,.28) for ray in rays])
    for i,ray in enumerate(rays):
        for k in range(3):
            j=(i+1)%n
            A,B,C,D=rows[k][i],rows[k][j],rows[k+1][j],rows[k+1][i]
            c=facets[(i*31+int(k==2))%5]
            m.face([A,B,C,D],c)
            if ray.y<-.44:continue
            peak=A.lerp(D,rng.uniform(.45,.94))
            m.face([A+ray*r*.014,A.lerp(B,.29)+ray*r*.016,peak+ray*r*.042],
                   ('814931' if pale else '432128') if i%3 else ('ffdc93' if pale else 'c38145'))
            if not pale and ray.y>.33 and rng.random()<.57:
                # Slivers below the split catch warmer light than the bark.
                m.face([A.lerp(B,.71)+ray*r*.017,B+ray*r*.021,C.lerp(B,.19)+ray*r*.039],
                       rng.choice(['8a4823','ce8f58','6f3a22']))
    for end in [0,1]:
        p=[a,b][end]
        side=d*(2*end-1)
        rim=rows[3*end]
        lip=[q.lerp(p,.24)+side*.016*r for q in rim]
        core=[q.lerp(p,.58)+side*.035*r for q in lip]
        m.grid([rim,lip,core],lambda k,i:['5a3022' if not pale else 'af6938','fbc278'][k],True)
        fan(m,core,p+side*.057*r,'c1773b')
        m.face([lip[0]+side*.003,lip[1]+side*.003,p+side*.083*r],'572b23')

def wood(m,kind,seed,cut):
    rng=Random(seed+10)
    heavy=kind=='Timber'
    loose=kind=='Wood'
    # Broken flakes underneath the load survive the chop.
    for i in range(13):
        d=radial(i*2.395+seed)
        a=d*rng.uniform(.18,.64)*(1 if loose else 1.42)
        a.z*=.74
        b=a+radial(i*7.7)*rng.uniform(.086,.29)
        c=a.lerp(b,.23)+Y*rng.uniform(.037,.083)
        for side in [-1,1]:
            e=a+d.cross(Y)*.051*side-Y*.044
            m.face([a,e,c],['ffc774','844526'][int(side>0)])
            m.face([b,e,c],['b77644','eb9651'][int(side>0)])
    if cut:return
    if loose:
        for i in range(5):
            d=radial(i*1.89+seed*.52)
            offset=d.cross(Y)*rng.uniform(-.31,.31)
            a=d*rng.uniform(.54,.81)+offset+Y*.044
            b=-d*rng.uniform(.3,.73)+offset+Y*(.092+.072*i)
            log(m,a,b,rng.uniform(.053,.089),i%2==0,rng,7)
            if i%2==0:
                p=a.lerp(b,.61)
                rod(m,p,p+Y*.156-d*.22,[.045,.017],'cd884d',5)
        return
    for i,(x,z) in enumerate([(0,-.21),(.2,.225),(-.18,.03)] if heavy else [(0,-.2),(.15,.19)]):
        a=V((x-1,.48 if i==2 else .18,z-.22 if i==2 else z))
        b=V((x+1.04,.51 if i==2 else .152,z+rng.uniform(-.19,.17)+(.27 if i==2 else 0)))
        log(m,a,b,.192 if i==2 else .231,i==0 and not heavy,rng)
        p=a.lerp(b,.31+i*.14)
        e=p+V((-.22,.38,.32 if i==1 else -.21))
        log(m,p,e,.09,False,rng,6)
        rod(m,e-(e-p)*.46,e+Z*.18-X*.075,[.053,.029],'966039',5)
        if i==1:
            # Tiers of pale-rimmed shelf fungi tucked against the bark.
            for k in range(4):
                q=a.lerp(b,.62+k*.068)+Z*.173+Y*(.044+.039*sin(k*4))
                r=.103+.024*cos(k*5.6)
                rows=[ring(q+Y*h,X,Z,r*s,8) for h,s in [(-.029,.52),(-.008,1),(.009,1),(.019,.68)]]
                m.grid(rows,lambda j,t:['7d4a29','fdda9a','d7812f'][j],True)
                fan(m,rows[-1],q+.047*Y,'8e4923')

def author():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj,do_unlink=True)
    kit.mat=bpy.data.materials.new('Understory')
    kit.mat.use_nodes=True
    tree=kit.mat.node_tree
    rgb=tree.nodes.new('ShaderNodeVertexColor')
    rgb.layer_name='Pigment'
    rgb.location=(-550,60)
    tree.links.new(rgb.outputs['Color'],tree.nodes['Principled BSDF'].inputs['Base Color'])
    kit.folders={}
    for i,kind in enumerate(['Bloom','Poppy','Reed','Stone','Wood','Shore','Timber']):
        group=bpy.data.collections.new(kind)
        bpy.context.scene.collection.children.link(group)
        kit.folders[kind]=group
        # Use the same seed for each pair. Stubble aligns with the stem bases
        # and individual rock flakes stay put when the large stones go away.
        for j in range(6):
            cut=j>=3
            seed=j%3
            m=Mesh(kind+('Cut' if cut else '')+str(seed))
            if i<3:stand(m,kind,seed,cut)
            elif i==3:flint(m,seed,cut)
            else:wood(m,kind,seed,cut)
            m.done(kind,Matrix.Translation(((j-2.5)*3,0,(i-3)*2)))
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'Forage.blend'),compress=True)

if '--export' not in sys.argv:
    author()
# Object translations are for inspecting the layout in Blender only.
for obj in bpy.context.scene.objects:
    obj.matrix_world=Matrix.Identity(4)
bpy.context.view_layer.update()
bpy.ops.export_scene.gltf(filepath=str(out/'Forage.glb'),export_animations=False,export_materials='EXPORT',
    export_vertex_color='ACTIVE',export_texcoords=False,export_yup=True,export_skins=False)
