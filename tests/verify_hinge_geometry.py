import bpy,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
D=bpy.data.objects;C=bpy.context;ctrl=D['ICE CRYSTAL｜ここで調整']
for setting in (0,.25,.5,.75,1):
 ctrl['05 ツルの折りたたみ']=float(setting);ctrl.update_tag();C.view_layer.update()
 for side,s in [('left',1),('right',-1)]:
  axis=Vector((s*9.43,2.46,5.075))
  pins=D['glasses hinge axis pin '+side].evaluated_get(C.evaluated_depsgraph_get())
  def tree(o):
   return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
  p=tree(pins)
  for label,z in [('fixed lower',-.12),('moving',0),('fixed upper',.12)]:
   a=D['glasses hinge '+label+' '+side].evaluated_get(C.evaluated_depsgraph_get())
   th=tree(a)
   for i in range(64):
    t=2*math.pi*(i+.371)/64;v=Vector((math.cos(t),math.sin(t),0))
    base=axis+Vector((0,0,z))
    r0=th.ray_cast(base,v,2)[3];r1=p.ray_cast(base,v,2)[3]
    assert r0 and r1 and .0195<r0-r1<.0205,(label,setting,i,r0,r1)
print('PASS: shared-axis through-bores, 5 folds, 3 knuckles x 2 sides, 64 clearance rays each.')
