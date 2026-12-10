import bpy,json,re,sys,argparse
from mathutils import Matrix,Vector
from pathlib import Path
bpy.context.view_layer.update()
dep=bpy.context.evaluated_depsgraph_get()
s=bpy.context.scene
ctl=next(o for o in s.objects if 'ここで調整' in o.name)
objs=[o for o in s.objects if o.type=='MESH' and (o.name.startswith('glasses ') or o.name.startswith('nose pad '))]
assert len(objs)==33, len(objs)
parser=argparse.ArgumentParser()
parser.add_argument("--fbx",type=Path,required=True)
args=parser.parse_args(sys.argv[sys.argv.index("--")+1:])
out=args.fbx.resolve()
if out.exists() or out.suffix.lower()!=".fbx":
 raise ValueError("A new .fbx path is required.")
# Freeze the measured source-unit conversion from the 145 mm Clear Lens master.
# Do not resize new designs to 145 mm: genuine width changes must survive.
scale=0.007346946743600684
s.unit_settings.system='METRIC'
s.unit_settings.scale_length=1.0
c=bpy.data.collections.new("Unity Export"); s.collection.children.link(c)
root=bpy.data.objects.new('ICE_Crystal_Color',None); c.objects.link(root)
pivots={}
for side in ('left','right'):
 old=bpy.data.objects['IC｜回転軸 '+side]
 o=bpy.data.objects.new('HingePivot_'+side,None); c.objects.link(o); o.parent=root
 o.matrix_world=old.matrix_world.copy(); o.location*=scale
 pivots[old.name]=o
bpy.context.view_layer.update()
def slot(name,mat):
 side='L' if name.endswith('left') else 'R'
 trim=name.rsplit(' ',1)[-1]
 if name=='glasses bridge':return 'Bridge'
 if 'half rim' in name:
  if 'lower rim bevel' in mat:return 'RimEdge'
  if 'graphite' in mat:return 'Rim'
  return 'Shoulder' if 'enamel' in mat else 'ShoulderTrim'
 if 'lens' in name:return 'Lens'+side
 if 'housing' in name:return 'Shoulder' if 'enamel' in mat else 'ShoulderTrim'
 if 'axis pin' in name:return 'Pin'
 if 'hinge' in name:return 'Hinge'
 if 'vine' in name:return 'Modern' if trim.endswith('2') else 'Temple'
 if 'accent' in name:return 'Relief'
 if 'screw' in name:return 'Screw' if trim.endswith('3') else 'ScrewHole'
 if 'wire' in name:return 'NoseArm'
 if 'parts' in name:return 'NoseMetal'
 if name.startswith('nose pad '):return 'NosePad'
 raise ValueError((name,mat))
colors={
'Rim':'303238','RimEdge':'91A9B7','Bridge':'303238','Shoulder':'365C79','ShoulderTrim':'91A9B7','Hinge':'909BAB','Pin':'B0BAC6','Temple':'91A9B7','Modern':'2A4B65','Relief':'B8DCEB','NoseArm':'B0BAC6','NoseMetal':'90A3B4','NosePad':'CBDAE3','Screw':'B0BAC6','ScrewHole':'303238','LensL':'EEF7FF','LensR':'EEF7FF'}
mats={}
def srgb2lin(v):return v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4
for key,h in colors.items():
 m=bpy.data.materials.new('IC_'+key); m.use_nodes=True
 shader=m.node_tree.nodes.get('Principled BSDF')
 rgba=tuple(srgb2lin(int(h[i:i+2],16)/255) for i in (0,2,4))+((.12 if key.startswith('Lens') else (.52 if key=='NosePad' else 1)),)
 m.diffuse_color=rgba; shader.inputs['Base Color'].default_value=rgba;shader.inputs['Alpha'].default_value=rgba[3]
 shader.inputs['Metallic'].default_value=.58 if key in {'Temple','Hinge','Pin','NoseArm','NoseMetal','Screw','ShoulderTrim','RimEdge'} else 0
 shader.inputs['Roughness'].default_value=.16 if key.startswith('Lens') else (.20 if key=='Modern' else .39)
 mats[key]=m
# Sample the evaluated geometry at the original controller's fit limits.
from mathutils import Quaternion
fit_key=next(k for k in ctl.keys() if k.startswith("02 "))
fit_default=float(ctl[fit_key])
assert abs(fit_default-.7)<1e-5
manifest={}
fit_objects=[]
export_objs=[root]+list(pivots.values())
points=[]
for orig in objs:
 e=orig.evaluated_get(dep); geo=bpy.data.meshes.new_from_object(e,preserve_all_data_layers=True,depsgraph=dep)
 w=e.matrix_world.copy()
 targets=[slot(orig.name,m.name) for m in geo.materials]
 assert all(0<=p.material_index<len(targets) for p in geo.polygons)
 for i,k in enumerate(targets):geo.materials[i]=mats[k]
 mesh_name='IC_'+re.sub(r'[^a-zA-Z0-9]+','_',orig.name)
 obj=bpy.data.objects.new(mesh_name,geo); c.objects.link(obj)
 parent=pivots.get(orig.parent.name,root)
 obj.parent=parent
 # Blend's scene units are 100× our chosen metre unit; apply scale to evaluated mesh, not parent's rotations.
 geo.transform(Matrix.Scale(scale,4))
 target=w.copy();target.translation=w.translation*scale;obj.matrix_world=target
 points += [target @ v.co for v in geo.vertices]
 export_objs.append(obj)
 if orig.name in {"glasses vine left2","glasses vine right2"}:fit_objects.append((orig,obj))
 manifest[mesh_name]={'original':orig.name,'slots':targets,'surface_slots':sorted({targets[p.material_index] for p in geo.polygons}),'polygons':len(geo.polygons)}
assert set(colors)=={k for v in manifest.values() for k in v['surface_slots']}
bounds=[max(p[i] for p in points)-min(p[i] for p in points) for i in range(3)]
assert .125 <= bounds[0] <= .165 and .06 <= bounds[1] <= .18 and .015 <= bounds[2] <= .065, bounds
assert len(fit_objects)==2
for side,pivot in zip(("left","right"),pivots.values()):
 obj_sign=1 if side=="left" else -1
 for variant,angle in (("Neutral",0),("Out",-10*obj_sign),("Fold",(87 if side=="left" else 74)*obj_sign)):
  ref=bpy.data.objects.new("ICFit_"+side+"_"+variant,None);c.objects.link(ref);ref.parent=root
  ref.location=pivot.location
  ref.rotation_mode='QUATERNION';ref.rotation_quaternion=Quaternion((0,0,1),__import__('math').radians(angle)) @ pivot.matrix_local.to_quaternion()
  export_objs.append(ref)
for orig,obj in fit_objects:obj.shape_key_add(name="Basis",from_mix=False)
for t,name in ((0.0,"ICFitShort"),(0.5,None),(1.0,"ICFitLong")):
 ctl[fit_key]=t;ctl.update_tag();bpy.context.view_layer.update()
 dep=bpy.context.evaluated_depsgraph_get()
 for orig,obj in fit_objects:
  e=orig.evaluated_get(dep); geo=e.data
  assert len(geo.vertices)==len(obj.data.vertices)
  assert all(tuple(a.vertices)==tuple(b.vertices) for a,b in zip(geo.polygons,obj.data.polygons))
  coords=[v.co*scale for v in geo.vertices]
  dx=coords[0]-obj.data.vertices[0].co
  assert max(((v-p.co)-dx).length for v,p in zip(coords,obj.data.vertices))<2e-6,orig.name
  if name:
   sh=obj.shape_key_add(name=name,from_mix=False)
   for v,p in zip(sh.data,coords):v.co=p
  print("fit sample",orig.name,t,dx.length*1000)
ctl[fit_key]=fit_default;ctl.update_tag();bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for o in export_objs:o.select_set(True)
assert bpy.ops.export_scene.fbx(filepath=str(out),use_selection=True,object_types={'MESH','EMPTY'},bake_anim=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y')=={'FINISHED'}
out.with_suffix('.bindings.json').write_text(json.dumps(dict(meshes=manifest,colors=colors,bounds_metres=bounds),ensure_ascii=False,indent=2))
print('EXPORT OK',len(manifest),len(colors),bounds)
