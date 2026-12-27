"""Blender 4.4+ authoring scene for Neoni House. Not an app resource.
blender -b -t 10 --factory-startup --python-exit-code 1 -P house-coop.py -- <fresh directory> [draft]
Origin: front-left fence post. X right, Y back, Z up; distances in metres.
"""
import math
import random
import sys
from math import cos, sin, pi, atan2, hypot
from pathlib import Path

import bpy
from mathutils import Vector, Euler

args = sys.argv[sys.argv.index("--") + 1:]
out = Path(args[0]).resolve()
out.mkdir(parents=True, exist_ok=False)
draft = "draft" in args
rng = random.Random(52)
rand = rng.uniform
bpy.context.preferences.filepaths.save_version = 0
# Build in a new scene so no startup object or user data needs to be removed.
scene = bpy.data.scenes.new("Neoni House | Coop")
bpy.context.window.scene = scene
scene.unit_settings.system = "METRIC"
scene.render.engine = "CYCLES"
scene.cycles.samples = 4 if draft else 30
scene.cycles.max_bounces = 5
scene.cycles.use_denoising = True
scene.render.resolution_percentage = 100
scene.view_settings.view_transform = "AgX"
scene.view_settings.look = "AgX - Medium High Contrast"
scene.render.image_settings.file_format = "PNG"

def group(name):
    global layer
    layer = bpy.data.collections.new(name)
    scene.collection.children.link(layer)

def obj(name, data, loc=(0, 0, 0), rot=(0, 0, 0)):
    o = bpy.data.objects.new(name, data)
    layer.objects.link(o)
    o.location, o.rotation_euler = loc, rot
    return o

def rgb(h):
    return tuple((int(h[i:i+2], 16) / 255) ** 2.2 for i in (0, 2, 4)) + (1,)

def mat(name, base, light=None, freq=(3, 3, 3), relief=.0, metal=0, gloss=.63, glow=0):
    m = bpy.data.materials.new(name)
    m.diffuse_color = rgb(base)
    m.use_nodes = True
    node = m.node_tree.nodes.new
    link = m.node_tree.links.new
    shader = m.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = rgb(base)
    shader.inputs["Roughness"].default_value = gloss
    shader.inputs["Metallic"].default_value = metal
    if glow:
        shader.inputs["Emission Color"].default_value = rgb(base)
        shader.inputs["Emission Strength"].default_value = glow
    if light:
        tex = node("ShaderNodeTexCoord")
        scale = node("ShaderNodeVectorMath")
        scale.operation = "MULTIPLY"
        scale.inputs[1].default_value = freq
        noise = node("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 1
        noise.inputs["Detail"].default_value = 5
        noise.inputs["Roughness"].default_value = .64
        ramp = node("ShaderNodeValToRGB")
        for stop, h, pos in zip(ramp.color_ramp.elements, (base, light), (.29, .74)):
            stop.position, stop.color = pos, rgb(h)
        bump = node("ShaderNodeBump")
        bump.inputs["Distance"].default_value = relief
        for n, x, y in [(tex, -1160, 50), (scale, -930, 50), (noise, -700, 50),
                        (ramp, -430, 310), (bump, -390, -90)]:
            n.location = (x, y)
        link(tex.outputs["Object"], scale.inputs[0])
        link(scale.outputs[0], noise.inputs[0])
        link(noise.outputs["Fac"], ramp.inputs[0])
        link(ramp.outputs[0], shader.inputs["Base Color"])
        link(noise.outputs["Fac"], bump.inputs["Height"])
        link(bump.outputs[0], shader.inputs["Normal"])
    return m

def wood(kind, a, b, along=2):
    return mat(kind, a, b, tuple(2.1 if axis == along else 39 for axis in range(3)), .006)

siding = [wood("Cedar | " + str(i), a, b) for i, (a,b) in enumerate([
    ("67452d", "b98855"), ("543522", "a9774c"), ("6d442b", "b77c42"), ("623d27","ae7746")])]
timber = [wood("Oiled beams "+axis, "2c1c16", "865c3c", i) for i,axis in enumerate("XYZ")]
oak = wood("Ramp boards", "705037", "cb9c62", 0)
steel = mat("Zinc | standing ribs", "4d5d65", "a2b2b8", (1.9, 6, 8), .003, .59, .42)
iron = mat("Blued iron", "20252a", "4f5c5e", (11,11,11), .002, .66, .45)
wire = mat("Galvanised wire", "7a8789", metal=.5, gloss=.42)
bolt = mat("Fasteners", "a7afaa", metal=.76, gloss=.31)
black = mat("Interior", "1a1311")
soil = mat("Packed earth", "251d16", "735333", (3,3,4), .043)
grass = mat("Grass", "102618", "46662e", (1,1,2), .06)
hays = [mat("Straw "+h,h) for h in ("b78941","d4b875","948046","806339","e0c179")]
water = mat("Water", "354d57", "597682", (11,11,3), .009, .64, .19)
grain = mat("Mash", "574126", "bea363", (58,58,58), .009)
amber = mat("Lantern glass", "ffac43", glow=6)

def mesh(name, verts, faces, material, loc=(0,0,0), rot=(0,0,0), edge=0):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    data.materials.append(material)
    data.update()
    o = obj(name, data, loc, rot)
    if edge:
        bevel = o.modifiers.new("Edge wear", "BEVEL")
        bevel.width, bevel.segments = edge, 2
        bevel.harden_normals = True
        o.modifiers.new("Face normals", "WEIGHTED_NORMAL")
    return o

def box(name, loc, dims, material, edge=.009, rot=(0,0,0)):
    x,y,z = [v*.5 for v in dims]
    ring = [(-x,-y), (x,-y), (x,y), (-x,y)]
    v = [(a,b,c) for c in (-z,z) for a,b in ring]
    f = [(0,3,2,1),(4,5,6,7)] + [(i,(i+1)%4,(i+1)%4+4,i+4) for i in range(4)]
    return mesh(name,v,f,material,loc,rot,min(edge,min(dims)*.28))

def tube(name,p,q,r,material,n=12,top=None):
    a,b = Vector(p),Vector(q)
    r2 = top if top is not None else r
    v = [(radius*cos(2*pi*i/n),radius*sin(2*pi*i/n),z)
         for z,radius in ((0,r),((b-a).length,r2)) for i in range(n)]
    f = [tuple(reversed(range(n))),tuple(range(n,2*n))]
    f += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,v,f,material,p,(b-a).to_track_quat('Z','Y').to_euler())

def lines(name,paths,r,m):
    curve = bpy.data.curves.new(name,"CURVE")
    curve.dimensions,curve.bevel_depth,curve.bevel_resolution = "3D",r,0
    curve.materials.append(m)
    for path in paths:
        s=curve.splines.new("POLY")
        s.points.add(len(path)-1)
        s.points.foreach_set("co",[n for p in path for n in (*p,1)])
    return obj(name,curve)

def lamp(name,loc,power,col,size,aim=None):
    d=bpy.data.lights.new(name,"AREA" if aim else "POINT")
    d.energy=power
    d.color=col
    light=obj(name,d,loc)
    if aim:
        d.shape,d.size="DISK",size
        light.rotation_euler=(Vector(aim)-Vector(loc)).to_track_quat('-Z','Y').to_euler()
    else:
        d.shadow_soft_size=size
    return light

# 40 plan pixels per metre. Divider runs from the west fence to the south-west corner.
W, D, split, corner = 5.82,7.50,3.65,3.05
front, rear = 3.66,7.35
left,right = 3.08,5.77
ridge=(left+right)/2
mid=(front+rear)/2
deck,eave=.74,2.25
group("01 | Roost frame")

for x in [left,right]:
    for y in [front,mid,rear]:
        box("Stilt",(x,y,.39),(.165,.165,.78),timber[2])
        box("Boot",(x,y,.09),(.2,.2,.18),iron)
        box("Saddle",(x,y,.63),(.21,.21,.18),iron)
    box("Sill",(x,mid,deck-.11),(.15,rear-front+.16,.2),timber[1])
for y in [front,mid,rear]:
    box("Joist",(ridge,y,deck-.11),(right-left+.18,.15,.2),timber[0])
box("Floor",(ridge,mid,deck-.04),(right-left,rear-front,.08),timber[0])
for x in [left,right]:
    for y in [front,rear]:
        box("Corner",(x,y,(eave+deck)/2),(.16,.16,eave-deck+.04),timber[2])
        for z in [.79,2.16]:
            box("Angle iron",(x,y,z),(.177,.177,.09),iron)
            tube("Rivet",(x,y-.1,z),(x,y+.1,z),.02,bolt,8)
            tube("Rivet",(x-.1,y,z),(x+.1,y,z),.02,bolt,8)

def wall(name,origin,angle,width,entry=None,vent=None):
    group(name)
    def here(x,y,z):
        return (origin[0]+x*cos(angle)-y*sin(angle),origin[1]+x*sin(angle)+y*cos(angle),z)
    def plank(title,x,y,z,w,t,h,m):
        box(title,here(x,y,z),(w,t,h),m,.007,(0,0,angle))
    holes=[]
    if entry:
        holes.append((entry-.31,entry+.31,deck,deck+.86))
    if vent:
        holes.append((vent-.47,vent+.47,1.35,1.86))
    cursor=.065
    def clad(a,b,z,end):
        count=max(1,round((b-a)/.155))
        w=(b-a)/count
        for i in range(count):
            plank("Shiplap",a+w*(i+.5),0,(z+end)*.5,w-.003,.095,end-z,rng.choice(siding))
    for a,b,z,end in sorted(holes):
        clad(cursor,a,deck,eave)
        cursor=b
        if z>deck:
            clad(a,b,deck,z)
        clad(a,b,end,eave)
        for x in [a,b]:
            plank("Jamb",x,-.055,(end+z)*.5,.075,.10,end-z,timber[2])
        for h in [z,end]:
            plank("Lintel",(a+b)/2,-.055,h,b-a+.13,.108,.075,timber[0])
    clad(cursor,width-.065,deck,eave)
    plank("Top plate",width/2,0,eave-.025,width,.16,.135,timber[0])
    if vent:
        for k in range(6):
            plank("Vent slat",vent,0,1.395+.082*k,.88,.10,.041,iron)
    if not entry:
        return

    # The ramp's local Y axis points up the slope into the opening.
    run=1.78 if angle else 1.45
    tilt=atan2(deck,run)
    length=hypot(run,deck)
    slope=(tilt,0,angle)
    def ramp(title,x,d,height,w,t,h,m):
        loc=here(entry+x,-.08-d*cos(tilt)-height*sin(tilt),deck-d*sin(tilt)+height*cos(tilt))
        box(title,loc,(w,t,h),m,.006,slope)
    for x in [-.2,.2]:
        ramp("Stringer",x,length/2,-.068,.05,length,.095,timber[1])
    for i in range(10):
        ramp("Tread",0,(i+.5)*length/10,0,.59,length/10-.004,.05,oak)
        ramp("Cleat",0,(i+.82)*length/10,.042,.56,.037,.034,timber[0])
    for dx in [-.33,.33]:
        plank("Guide",entry+dx,-.115,1.56,.031,.036,1.11,iron)
    for k in range(4):
        plank("Raised hatch",entry,-.096,1.687+.122*k,.602,.045,.119,oak)
    plank("Hatch bar",entry,-.122,1.693,.62,.045,.041,iron)
    lamp("Warm interior",here(entry,.41,1.23),18,(1,.43,.13),.22)

wall("02 | Front pen entrance",(left,front),0,right-left,1.48)
wall("03 | Side pen entrance",(left,rear),-pi/2,rear-front,1.5,2.78)
wall("04 | Back wall",(right,rear),pi,right-left)
wall("05 | East wall",(right,front),pi/2,rear-front,None,1.92)
group("06 | Corrugated roof")
pitch=.46
height=eave+(ridge-left)*pitch
for y in [front,rear]:
    for s in [-1,1]:
        for j in range(9):
            w=(ridge-left)/9
            h=(8.95-j)*pitch*w
            box("Gable",(ridge+s*w*(j+.5),y,eave+h/2),(w-.004,.085,h),rng.choice(siding))

span=ridge-left+.19
depth=rear-front+.38
for side in [-1,1]:
    angle=side*math.atan(pitch)
    reach=span/math.cos(angle)
    x,z=ridge+side*span/2,height-pitch*span/2
    box("Roof lining",(x,mid,z),(reach,depth,.07),timber[1],.008,(0,angle,0))
    for y in [mid-depth/2,mid+depth/2]:
        box("Rake",(x,y,z-.019),(reach,.088,.13),timber[0],.008,(0,angle,0))
    v,f=[],[]
    # Physical rolled channels; no stripes painted onto the roof.
    ribs=40
    for j in range(ribs*10+1):
        wave=.021*cos(j*pi/5)
        y=mid+depth*(j/(ribs*10)-.5)
        for edge in [0,1]:
            v.append((ridge+side*span*edge,y,height+.08+wave-edge*pitch*span))
        if j:
            i=j*2
            quad=(i-2,i-1,i+1,i)
            f.append(quad if side>0 else quad[::-1])
    sheet=mesh("Rolled zinc",v,f,steel)
    for face in sheet.data.polygons:
        face.use_smooth=True
    sheet.modifiers.new("Sheet gauge","SOLIDIFY").thickness=.011
    box("Ridge cap",(ridge+side*.072,mid,height+.111),(.172,depth+.07,.041),steel,.009,(0,angle,0))
    box("Fascia",(ridge+side*span,mid,eave-.085),(.074,depth+.02,.149),timber[1])
    for j in range(1,ribs,4):
        y=mid+depth*(j/ribs-.5)
        for a in [.07,.91]:
            x,z=ridge+side*span*a,height+.09-pitch*span*a
            tube("Roof bolt",(x,y,z),(x,y,z+.028),.018,bolt,8)

group("07 | Lanterns")
for x,y in [(left-.24,6.55),(3.69,front-.24)]:
    loc=Vector((x,y,1.86))
    q=Vector((.23,0,0)) if x<left else Vector((0,.23,0))
    tube("Crook",loc,loc+q,.025,iron)
    tube("Shade",(x,y,1.8),(x,y,1.9),.151,iron,12,.05)
    tube("Glass",(x,y,1.55),(x,y,1.8),.082,amber)
    tube("Base",(x,y,1.53),(x,y,1.57),.116,iron)
    for dx in [-.072,.072]:
        for dy in [-.072,.072]:
            tube("Guard",(x+dx,y+dy,1.55),(x+dx,y+dy,1.8),.009,iron,6)
    lamp("Warm pool",loc-q*.49-Vector((0,0,.215)),42,(1,.49,.16),.19)

group("08 | Fencing")

def panel(a,b,z=.88):
    x,y=a
    dx,dy=b[0]-x,b[1]-y
    length=hypot(dx,dy)
    angle=atan2(dy,dx)
    centre=(x+dx/2,y+dy/2)
    for h in [.065,z]:
        box("Rail",(*centre,h),(length,.069,.078),timber[0],.009,(0,0,angle))
    paths=[]
    def at(u,h):
        return (x+u*dx/length,y+u*dy/length,h)
    for i in range(-8,int(length/.114)+9):
        start=i*.114
        lo=max(0,-start)
        hi=min(z-.06,length-start)
        if hi<=lo:
            continue
        paths.append((at(start+lo,.06+lo),at(start+hi,.06+hi)))
        paths.append((at(start+lo,z-lo),at(start+hi,z-hi)))
    lines("Woven wire",paths,.0018,iron)

def fence(points):
    for a,b in zip(points,points[1:]):
        panel(a,b)
    for x,y in points:
        if (x,y) in posts: continue
        posts.add((x,y))
        box("Post",(x,y,.48),(.119,.119,.96),timber[2])
        for z in [.083,.87]:
            box("Collar",(x,y,z),(.126,.126,.116),iron)
            tube("Fence pin",(x-.074,y,z),(x+.074,y,z),.018,bolt,6)
            tube("Fence pin",(x,y-.074,z),(x,y+.074,z),.018,bolt,6)
        box("Post cap",(x,y,.958),(.133,.133,.036),steel)
posts=set()
fence([(0,D),(1.54,D),(corner,D)])
fence([(0,0),(1.46,0),(2.94,0),(4.36,0),(W,0),(W,1.83),(W,split)])
group("08a | Divider")
divider=layer
fence([(0,split),(1.53,split),(corner,split)])
group("08b | Foreground")
foreground=layer
fence([(0,D),(0,5.52),(0,split),(0,1.83),(0,0)])
group("08c | Draught boards")
# The slatted side skirt continues the divider up to the rear fence.
# Leave the space under the house as a shaded refuge from the front pen only.
for x in (left,right):
    for i in range(5):
        box("Skirt",(x,mid,.068+i*.123),(.049,rear-front,.115),timber[1])
for i in range(5):
    box("Rear skirt",(ridge,rear,.068+i*.123),(right-left,.049,.115),timber[0])
    box("Back corner",(left,(D+rear)/2,.068+i*.123),(.05,D-rear,.115),timber[1])
group("09 | Run floors")
box("Soil",(W/2,D/2,-.07),(W,D,.135),soil,.03)
box("Ground",(0,0,-.19),(120,120,.335),grass,0)

# Open water pan in the side yard.
def bowl(radius,z):
    return [(.98+radius*cos(i*pi/32),6.44+radius*sin(i*pi/32),z) for i in range(65)]
tube("Pail",(.98,6.44,.0),(.98,6.44,.193),.195,iron,64,.251)
lines("Pail hoops",[bowl(.222,.075),bowl(.246,.194),bowl(.247,.234)],.008,steel)
lines("Pail rim",[bowl(.238,.211)],.022,iron)
tube("Water",(.98,6.44,.193),(.98,6.44,.21),.216,water,64)
a=-.56
def trough(x,y,z,sizes,m):
    box("Grain trough",(1.23+x*cos(a)-y*sin(a),.94+x*sin(a)+y*cos(a),z),
        sizes,m,.013,(0,0,a))
trough(0,0,.083,(1.17,.52,.16),iron)
trough(0,0,.161,(1.07,.435,.045),grain)
for x in [-.42,.42]:
    trough(x,0,.251,(.04,.50,.021),iron)
for s in [-1,1]:
    trough(.56*s,0,.19,(.05,.52,.115),steel)
    trough(0,.24*s,.19,(1.17,.04,.115),steel)
group("10 | Straw")

def scatter(name,items,mats):
    verts,faces,slots=[],[],[]
    for x,y,z,l,w,h in items:
        yaw=rand(0,2*pi)
        u,v=cos(yaw)*l,sin(yaw)*l
        i=len(verts)
        verts.extend([(x,y,z),(x+v*w,y-u*w,z+.002),(x+u+.4*v*w,y+v-.4*u*w,z+h)])
        faces.append((i,i+1,i+2))
        slots.append(rng.randrange(len(mats)))
    o=mesh(name,verts,faces,mats[0])
    for material in mats[1:]: o.data.materials.append(material)
    for f,j in zip(o.data.polygons,slots): f.material_index=j

def straw():
    for cx,cy,radius,count in [(1.35,5.97,1.15,5700),(2.23,4.53,.91,3800),
             (4.28,.7,1,3400),(.92,1.01,1,4200),(5.64,1.28,1,1700),(2.6,3.7,5,1500)]:
        for _ in range(count):
            x,y=rng.gauss(cx,radius*.56),rng.gauss(cy,radius*.56)
            if .13<x<W-.13 and .16<y<D-.15:
                yield x,y,rand(.001,.019),rand(.078,.245),rand(.036,.105),rand(.004,.055)

scatter("Threshings",straw(),hays)
def mash():
    for _ in range(1750):
        x,y=rand(-.52,.52),rand(-.205,.205)
        yield 1.23+x*cos(a)-y*sin(a),.94+x*sin(a)+y*cos(a),.185,.017,.73,rand(.001,.01)

scatter("Crushed grain",mash(),hays)
group("11 | Meadow and evening")
leaves=[mat("Grass "+k,k) for k in ["375225","567344","193721","486232"]]
def meadow():
    for _ in range(30000):
        x,y=rand(-2,16),rand(-2,10)
        if -.02<x<W+.02 and -.02<y<D+.02: continue
        for _ in range(5):
            yield x+rand(-.06,.06),y+rand(-.06,.06),-.025,rand(.03,.08),.26,rand(.03,.113)

scatter("Fringe",meadow(),leaves)
scene.world=bpy.data.worlds.new("Dusk")
scene.world.use_nodes=True
sky=scene.world.node_tree.nodes.get("Background")
sky.inputs["Color"].default_value=(.16,.29,.48,1)
sky.inputs["Strength"].default_value=.53
lamp("Moon",(6,9,9),1020,(.38,.73,1),6,(2,2,1))
lamp("House spill",(-3,1,5),450,(.61,.86,1),5,(3,4,1))
lamp("Fill",(3,-4,6),280,(1,.88,.68),6,(3,4,1))

group("12 | House path")
slate=mat("Stepping stones","494639","9b9989",(8,7,5),.012)
for i in range(14):
    x=-.86+rand(-.07,.07)
    y=.19+i*.69
    tube("Path stone",(x,y,-.04),(x,y,.056),rand(.292,.345),slate,7,.26)
    stone=layer.objects[-1]
    stone.scale.x=1.35
    stone.rotation_euler.z=rand(-.48,.48)


group("13 | Review cameras")
def camera(name,loc,target,width):
    cam=bpy.data.cameras.new(name)
    cam.type,cam.ortho_scale="ORTHO",width
    return obj(name,cam,loc,(Vector(target)-Vector(loc)).to_track_quat('-Z','Y').to_euler())

plan=camera("House plan",(W/2,D/2,18),(W/2,D/2,0),8.69)
match=camera("House plan | wall visible",(W/2-2.89,D/2,18),(W/2+.08,D/2,0),8.69)
side=camera("Through fence",(-13.09,3.75,7.02),(2.91,3.75,1.30),9.61)
overview=camera("Both runs",(-6,-6.5,10.3),(2.9,3.75,1.22),12.0)
def view(cam,w,h):
    scene.camera=cam
    scene.render.resolution_x=w
    scene.render.resolution_y=h

view(side,1860,1000)
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            s=area.spaces.active
            s.overlay.show_overlays=False
            s.region_3d.view_perspective='CAMERA'
            s.region_3d.view_camera_zoom=8
            s.shading.color_type="MATERIAL"
            s.clip_end=200

bpy.ops.wm.save_as_mainfile(filepath=str(out/"Neoni House - Coop.blend"),compress=True)
for cam,w,h,slug in [(side,1860,1000,"Side"),(plan,1280,1560,"Plan"),
                     (overview,1860,1320,"Runs"),(match,1280,1560,"House")]:
    view(cam,w//2 if draft else w,h//2 if draft else h)
    scene.render.filepath=str(out/("Neoni-House-Coop-3D-"+slug+".png"))
    bpy.ops.render.render(write_still=True,scene=scene.name)
# Render the near wire as a cutout from the very same camera. No image editor or
# paint-over needed. The saved .blend still opens on the full scene.
view(side,930 if draft else 1860,500 if draft else 1000)
for part,slug in [(None,"Yard"),(divider,"Divider"),(foreground,"Fence")]:
    scene.render.film_transparent=part is not None
    for o in scene.objects:
        if o.type not in ("CAMERA","LIGHT"):
            o.visible_camera = (o.name in part.objects if part else
                                o.name not in foreground.objects and o.name not in divider.objects)
    scene.render.filepath=str(out/("Neoni-House-Coop-3D-"+slug+".png"))
    bpy.ops.render.render(write_still=True,scene=scene.name)
