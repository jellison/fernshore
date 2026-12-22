"""Blender 4.3.2. Build a new study or export a refined source without regeneration.
See docs/ASSET-WORKFLOW.md. Coordinates in the generator are Y up, in metres.
"""
import sys
from pathlib import Path
from math import sin, cos, tau, pi, copysign
from functools import lru_cache
import bpy
from mathutils import Matrix, Vector as V, geometry
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import MakeTrailGear as kit
from MakeTrailGear import (X,Y,Z,Mesh,rod,tube,block,disc,crest,ink,sea,jade,teal,
                           aqua,gold,light,wax,bronze,seam,dark,hide,tan,wool)

out=Path(__file__).resolve().parents[1]/'Builds'/'Recovery'
rigid=['Pouch','TrailMarker','Drop']
fitted=['Wound','Dressing']

def soft(t):
    return copysign(abs(t)**.62,t)

def pouch():
    m=Mesh('Pouch')
    rings=[]
    for j,(y,r) in enumerate([(-.054,.71),(.055,.95),(.098,1),(.117,1),(.2,.99),(.26,.91),
                               (.337,.54),(.37,.35),(.409,.41),(.50,.61),(.486,.42),(.406,.12)]):
        row=[]
        for i in range(24):
            a=tau*i/24
            w=r*(1+(.03 if j<5 else .116)*cos(8*a)+.029*sin(5*a))
            row.append(V((.298*cos(a)*w+.13*y, y+(.026 if j>=9 else .006)*sin(4*a+.9),.258*sin(a)*w)))
        rings.append(row)
    shades=[seam,dark,tan,hide,tan,'ce7334',hide,seam,'a54b29',wax,dark]
    m.grid(rings,lambda j,i: dark if 3<=j<=6 and i%3==1 else shades[j],True)
    m.face(rings[0],dark)
    m.face(rings[-1],ink)
    for y,c in [(.369,gold),(.391,wax)]:
        tube(m,[(.05+.124*cos(i*tau/14),y,.109*sin(i*tau/14)) for i in range(15)],.015,c,6,False)
    for s in [-1,1]:
        # Teal tabs identify player property from either approach.
        for f in [-1,1]:
            tube(m,[(.055,.384,.112*s),(.085*f,.327,.165*s),(.127*f,.227,.233*s),
                    (.138*f,.184+.03*f,.233*s)],[.013,.012,.01,.017],gold,6)
        p=V((.025,.265,.254*s))
        block(m,p,X*.071,Y*.098,Z*.016,sea,teal)
        crest(m,p+Z*.018*s,X*.052,Y*.076)
        disc(m,p+Y*.099+Z*.014*s,Z*.012*s,.016,gold)
    m.done('Packs',Matrix.Translation((2.02,0,0)))

def cache():
    m=Mesh('TrailMarker')
    rings=[]
    for y,r in [(-.061,.77),(.055,1),(.128,1.03),(.15,1.03),(.162,1),(.441,.97),
                (.45,1.05),(.48,1.045),(.61,.963),(.68,.65)]:
        rings.append([V((.38*soft(cos(i*tau/16))*r,y,.245*soft(sin(i*tau/16))*r-y*.042)) for i in range(16)])
    m.grid(rings,lambda j,i:[seam,dark,tan,seam,jade if i%4 else sea,sea,wax,teal,jade][j],True)
    m.face(rings[0],seam)
    m.face(rings[-1],sea)
    # A double rolled blanket across the mouth. Loops run continuously to the foot.
    bed=V((0,.727,-.063))
    rod(m,bed-X*.45,bed+X*.45,.149,'ae4826',14)
    for s in [-1,1]:
        for k,(r,c) in enumerate([(.14,wax),(.116,seam),(.095,tan),(.069,hide),(.044,dark)]):
            disc(m,bed+X*s*(.45+k*.004),X*s*.005,r,c,14)
        p=bed+X*s*.23
        rod(m,p-X*.04,p+X*.04,.161,seam,14)
        rod(m,p-X*.031,p+X*.031,.164,hide,14)
        for f in [-1,1]:
            def strap(y,z):
                return V((s*.222,y,z*f-y*.042))
            for w,d,c in [(.047,0,seam),(.036,.003,hide),(.023,.006,tan)]:
                rows=[]
                for y,z in [(.026,.216),(.13,.251),(.43,.249),(.46,.263),(.62,.236),(.753,.144)]:
                    rows.append([strap(y,z+d)+X*w*t for t in [-1,1]])
                m.grid(rows,c)
            b=strap(.349,.264)
            block(m,b,X*.057,Y*.062,Z*.012,bronze,gold)
            block(m,b+Z*f*.013,X*.033,Y*.04,Z*.004,seam)
            disc(m,b+Z*f*.017,Z*f*.015,.014,light)
            for i in range(4):
                disc(m,strap(.185+i*.03,.257),Z*f*.004,.005,wool,5)
        b=V((0,.412,.26*s-.016))
        block(m,b,X*.129,Y*.16,Z*.016,sea,teal)
        crest(m,b+Z*s*.019,X*.081,Y*.117)
    # A bound staff and split pennant separate a casualty from a loose stack.
    staff=V((-.297,0,-.158))
    rod(m,staff,staff+Y*1.64,.026,dark,9)
    for y in [.95,1.086,1.435,1.556,1.605]:
        rod(m,staff+Y*y,staff+Y*(y+.035),.033,gold,9)
    tube(m,[staff+Y*y for y in [1.64,1.716,1.82]],[.022,.065,.002],lambda k,i: [gold,wax,light,bronze][i%4],6)
    def flag(t,v):
        w=t*(.635-.167*max(0,1-abs(2*v-1)*1.52))
        return staff+V((w,1.578-.475*v-.095*w+.022*sin(11*w),.062*sin(w*9)+.026*v))
    height=[0,.045,.083,.31,.5,.69,.917,.955,1]
    width=[0,.058,.16,.29,.41,.57,.69,.81,.94,.97,1]
    rows=[[flag(t,v) for t in width] for v in height]
    def fabric(j,i):
        if j in (0,7) or i==9:return seam
        if j in (1,6) or i in (0,8):return gold
        return ['ac3424','d64b26','ef652d','db4924','c13724','a12d24','c34422','e3512a'][i]
    m.grid(rows,fabric)
    # A cream diamond with a cut emerald cross on both faces of the fabric.
    for s in [-1,1]:
        def at(x,v,d):
            t=.212+x
            return staff+V((t,1.321+v,.062*sin(t*9)+.013+d*s))
        for r,c,d in [(.165,dark,.014),(.148,light,.019)]:
            for sign in [-1,1]:
                m.face([at(0,r,d),at(sign*r,0,d),at(0,-r,d)],c)
        for w,h in [(.084,.024),(.024,.085)]:
            m.face([at(x*w,y*h,.036) for x,y in [(-1,-1),(1,-1),(1,1),(-1,1)]],sea)
    obj=m.done('Packs',Matrix.Translation((3.02,0,0)))
    group=obj.vertex_groups.new(name='Pennant tips')
    group.add([v.index for v in obj.data.vertices if v.co.z>1 and v.co.x>.287],1,'REPLACE')
    return obj

def aid():
    # Work in the rest space of Pip. Project each point onto the actual neck
    # and interpolate the three sets of skin weights, including across joints.
    body=kit.body
    verts=[kit.to_blender.transposed()@v.co for v in body.data.vertices]
    body.data.calc_loop_triangles()
    faces=[tuple(f.vertices) for f in body.data.loop_triangles]
    tree=BVHTree.FromPolygons(verts,faces,all_triangles=True)
    axis=V((0,.58,.815)).normalized()
    up=V((0,axis.z,-axis.y))
    @lru_cache(None)
    def point(a,t,h):
        ray=X*cos(a)+up*sin(a)
        p,n,fi,dist=tree.ray_cast(V((0,2.0,1.91))+axis*t,ray,.85)
        if p is None:raise ValueError((a,t,'outside neck'))
        tri=faces[fi]
        bary=geometry.barycentric_transform(p,*[verts[i] for i in tri],X,Y,Z)
        weights={}
        for index,w in zip(tri,bary):
            for g in body.data.vertices[index].groups:
                weights[g.group]=weights.get(g.group,0)+g.weight*max(0,w)
        weights=dict(sorted(weights.items(),key=lambda pair:-pair[1])[:4])
        p=p+ray*h
        kit.weights[tuple(p)]={k:w/sum(weights.values()) for k,w in weights.items()}
        return p
    m=Mesh('Wound')
    for side in [-1,1]:
        for scar in range(3):
            rows=[]
            for i in range(14):
                f=i/13
                angle=.44-.96*f-.07*scar+.055*sin(5*f+scar)
                u=angle if side>0 else pi-angle
                t=-.164+.081*scar+.128*f+.006*sin(9*f)
                w=(.004+.029*sin(pi*f))*(1-.1*scar)
                rows.append([point(u,t+w*d,.012+z) for d,z in [(-1,0),(-.53,.004),(.27,.006),(.64,.005),(1,0)]])
            m.grid(rows,lambda j,i:[seam,'962032','e55636','681a26'][i])
    m.done('Cloth',skin=True)
    print('Drip origin',point(-.52,.048,.027))
    m=Mesh('Dressing')
    def wrap(center,w,offset,slope,c):
        def edge(a,d):
            return point(a,center+d*w+slope*sin(a+.35),offset)
        m.grid([[edge(i*tau/40,t) for i in range(40)] for t in [-1,0,1]],c,True)
    wrap(0,.17,.019,0,'9b623e')
    wrap(0,.153,.025,0,'f1d498')
    wrap(0,.088,.035,.092,'bc895b')
    wrap(0,.076,.039,.092,light)
    wrap(0,.049,.048,-.094,sea)
    wrap(0,.036,.052,-.094,teal)
    wrap(0,.006,.056,-.094,aqua)
    for side in [0,pi]:
        for w,h,c in [(.213,.059,bronze),(.169,.064,gold),(.122,.069,jade)]:
            m.face([point(side+w*i,.365*w*j,h) for i,j in [(1,0),(0,1),(-1,0),(0,-1)]],c)
    m.done('Cloth',skin=True)
    m=Mesh('Drop')
    tube(m,[Y*y for y in [-.027,-.015,.001,.034]],[.004,.021,.017,.002],
         lambda k,i:['761c24','c63829','f1693d','aa2530'][i%4],7)
    m.done('Hands',Matrix.Translation((2.0,.66,0)))

def generate():
    kit.prepare()
    aid()
    pouch()
    obj=cache()
    kit.rig.hide_set(True)
    bpy.data.objects['Wound'].hide_set(True)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    from mathutils import Euler
    for a in bpy.context.screen.areas:
        if a.type!='VIEW_3D':continue
        space=a.spaces.active
        space.shading.color_type='VERTEX'
        space.overlay.show_overlays=False
        space.region_3d.view_location=(2.74,0,.88)
        space.region_3d.view_distance=3.6
        space.region_3d.view_rotation=Euler((1.32,0,2.91)).to_quaternion()
        space.region_3d.view_perspective='ORTHO'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/'Recovery.blend'),compress=True)

def export():
    bpy.ops.object.select_all(action='DESELECT')
    for group in bpy.data.collections:
        group.hide_viewport=False
    for name in rigid+fitted+['Pip']:
        obj=bpy.data.objects[name]
        obj.hide_set(False)
        obj.select_set(True)
        if name in rigid:obj.matrix_world=Matrix.Identity(4)
        if name!='Pip':
            assert obj.data.color_attributes.get('Pigment') and len(obj.data.materials)==1
            if name in fitted:assert obj.parent.name=='Pip' and all(v.groups for v in obj.data.vertices)
    bpy.context.view_layer.update()
    result=bpy.ops.export_scene.gltf(filepath=str(out/'Recovery.glb'),use_selection=True,export_animations=False,
        export_materials='EXPORT',export_vertex_color='ACTIVE',export_texcoords=False,
        export_yup=True,export_skins=True,export_def_bones=False,export_rest_position_armature=True)

    if 'FINISHED' not in result:
        raise RuntimeError("Recovery export failed")

if __name__=='__main__':
    out.mkdir(exist_ok=True,parents=True)
    if kit.generate_requested():generate()
    export()
