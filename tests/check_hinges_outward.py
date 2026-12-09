import bpy,sys,math,bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from collections import defaultdict
C=bpy.context;D=bpy.data.objects
ctrl=D['ICE CRYSTAL｜ここで調整'];sides=('left','right')
front={s:['glasses half rim '+s,'glasses lens '+s,'glasses cross accent '+s,'glasses hinge fixed upper '+s,'glasses hinge fixed lower '+s,'glasses hinge axis pin '+s] for s in sides}
moving={s:[x+s+y for x,y in [('glasses hinge moving ',''),('glasses temple hinge housing ',''),('glasses vine ','1'),('glasses vine ','2')]] for s in sides}
def setc(prop):
 for k,v in prop.items():ctrl[k]=float(v)
 ctrl.update_tag();C.view_layer.update()
def arr(n):
 o=D[n].evaluated_get(C.evaluated_depsgraph_get())
 return ([o.matrix_world@v.co for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
def bvh(n):return BVHTree.FromPolygons(*arr(n))
def deg(sd):
 d=D['IC｜回転軸 '+sd].evaluated_get(C.evaluated_depsgraph_get())
 return round(math.degrees(d.rotation_euler.z),2)
static=[*front['left'],*front['right'],'glasses bridge',*[o.name for o in C.scene.objects if o.name.startswith('nose pad ')]]
setc({'05 ツルの折りたたみ':0})
f0={n:bvh(n) for n in static}
M0={n:bvh(n) for ls in moving.values() for n in ls}
for s in sides:
 a=front[s][0]
 for tag in ['upper','lower']:assert f0[a].overlap(f0['glasses hinge fixed '+tag+' '+s]),(s,'fixed anchor')
 assert M0[moving[s][0]].overlap(M0[moving[s][1]]),(s,'moving anchor')
 assert M0[moving[s][1]].overlap(M0[moving[s][2]]),(s,'rail anchor')
for s in sides:
 for n in front[s][3:]+moving[s][:2]:
  o=D[n].evaluated_get(C.evaluated_depsgraph_get());bm=bmesh.new();bm.from_mesh(o.data)
  assert all(e.is_manifold and e.is_contiguous for e in bm.edges) and bm.calc_volume(signed=True)>0,n
  bm.free()
counts=defaultdict(list)
fine='fine' in sys.argv
for bend in ([-1,0,1] if fine else [0]):
 for ext in ([0,.25,.5,.7,.85,1] if fine else [0,.7,1]):
  for i in range(41 if fine else 11):
   k=-i/(40 if fine else 10)
   setc({'02 ツルの伸縮':ext,'03 耳当てのカーブ':bend,'05 ツルの折りたたみ':k})
   assert abs(deg('left')-10*k)<.006 and abs(deg('right')+10*k)<.006, (k,deg('left'),deg('right'))
   m={n:bvh(n) for ls in moving.values() for n in ls}
   for n in m:
    for q,b in f0.items():
     if m[n].overlap(b):counts[(n,q)].append((bend,ext,k,deg('left'),deg('right')))
   for a in moving['left']:
    for b in moving['right']:
     if m[a].overlap(m[b]):counts[(a,b)].append((bend,ext,k,deg('left'),deg('right')))
   for s in sides:
    rail=moving[s][2];rear=moving[s][3];assert not m[rail].overlap(m[rear]),(s,k,ext,'rail intersects sleeve')
  print('poses checked',bend,ext,flush=True)
print('END',deg('left'),deg('right'))
for (a,b),pts in counts.items():print('COLLIDE',a,'WITH',b,len(pts),pts[:2],pts[-2:],flush=True)
assert not counts, len(counts)
print('PASS',flush=True)
