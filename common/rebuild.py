"""Build the ICE CRYSTAL model from Lean-validated assembly.json and graph.json."""
import argparse,bpy,json,sys,re
from mathutils import Matrix,Vector
from pathlib import Path
P=Path(__file__).resolve().parent
p=argparse.ArgumentParser()
p.add_argument('--output',type=Path,default=P/'ICE_CRYSTAL_Rebuilt.blend')
p.add_argument('--validated',type=Path,required=True)
args=p.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
outfile=args.output.resolve()
if outfile.exists():raise SystemExit(f'Refusing to overwrite an existing file: {outfile}')
D=bpy.data; C=bpy.context
j=json.loads((args.validated/'assembly.json').read_text(encoding='utf-8'))
assert j['schema']==1
assert tuple(bpy.app.version[:2])==(4,3), 'Validated on Blender 4.3.x; use 4.3 for exact reproducibility.'
# Run from --factory-startup; no destructive reset of an existing project.
assert all(o.name in ('Cube','Camera','Light') for o in C.scene.objects),'Use Blender --factory-startup.'
for o in list(C.scene.objects):D.objects.remove(o,do_unlink=True)
sys.path.insert(0,str(P))
from create_graph import create_graph
# Create object identities first for Geometry Nodes Object Info.
for d in j['objects']:
    D.objects.new(d['name'],D.meshes.new('stub') if d['data'] else None)
socket_ids=create_graph(json.loads((args.validated/'graph.json').read_text(encoding='utf-8')))
def val(v):
    if isinstance(v,dict) and 'id_type' in v:
        return {'Material':D.materials,'Object':D.objects}[v['id_type']][v['name']]
    return v
cols={n:D.collections.new(n) for n in j['collections']}
for c in cols.values():C.scene.collection.children.link(c)
for c in list(C.scene.collection.children):
    if c not in cols.values() and not c.objects and not c.children:D.collections.remove(c)
def build_mesh(name,s):
    m=D.meshes.new(name+'｜復元')
    m.from_pydata(s['vertices'],s['loose_edges'],s['faces'])
    m.update()
    for k in s['materials']:m.materials.append(D.materials[k] if k else None)
    for p,ma,sm in zip(m.polygons,s['face_materials'],s['smooth_faces']):p.material_index=ma;p.use_smooth=sm
    sharp={tuple(a) for a in s['sharp_edges']}
    for e in m.edges:e.use_edge_sharp=tuple(sorted(e.vertices)) in sharp
    for name,a in s['attributes'].items():
        at=m.attributes.new(name,a['type'],a['domain'])
        f={'FLOAT2':'vector','FLOAT_VECTOR':'vector','FLOAT':'value','INT':'value','BOOLEAN':'value'}[a['type']]
        assert len(at.data)==len(a['values']),(m.name,name)
        for x,v in zip(at.data,a['values']):setattr(x,f,v)
    m.update();return m
meshes={n:build_mesh(n,s) for n,s in j['meshes'].items()}
objects={}
for d in j['objects']:
    data=meshes[d['data']] if d['data'] else None
    o=D.objects[d['name']]
    o.data=data
    for m in list(o.modifiers):o.modifiers.remove(m)
    if o.animation_data:o.animation_data_clear()
    objects[d['name']]=o
    for c in list(o.users_collection):c.objects.unlink(o)
    for c in d['collections']:cols[c].objects.link(o)
for d in j['objects']:
    o=objects[d['name']]
    if d['parent']:o.parent=objects[d['parent']]
    o.matrix_parent_inverse=Matrix(d['parent_inverse'])
    o.rotation_mode=d['rotation_mode'];o.location=d['location'];o.rotation_euler=d['rotation'];o.scale=d['scale']
    o.empty_display_type=d['display_type'];o.empty_display_size=d['display_size']
    for k,v in d['props'].items():
        # Lean's exact JSON number printer omits trailing .0. Blender ID
        # properties take their type from the Python value on creation.
        ui=d['prop_ui'].get(k,{})
        if 'precision' in ui and type(v) in (int,float):
            v=float(v)
        o[k]=val(v)
    for k,v in d['prop_ui'].items():o.id_properties_ui(k).update(**v)
    for rec in d['modifiers']:
        mod=o.modifiers.new(rec['name'],'NODES');mod.node_group=D.node_groups[rec['group']]
        mod.show_render=rec['show_render'];mod.show_viewport=rec['show_viewport']
        inputs={s.identifier:s.socket_type for s in mod.node_group.interface.items_tree
                if s.item_type=='SOCKET' and s.in_out=='INPUT'}
        for k,x in rec['values'].items():
            ids=socket_ids[rec['group']]
            for suffix in ('_use_attribute','_attribute_name',''):
                base=k.removesuffix(suffix)
                if base in ids:
                    k=ids[base]+suffix
                    break
            if inputs.get(k,'').startswith('NodeSocketFloat') and type(x) in (int,float):
                x=float(x)
            mod[k]=val(x)
    for rec in d['drivers']:
        path=rec['path']
        if match:=re.fullmatch(r'modifiers\["([^"]+)"\]\["([^"]+)"\]',path):
            mod_name,old_id=match.groups()
            group=o.modifiers[mod_name].node_group.name
            path=f'modifiers["{mod_name}"]["{socket_ids[group][old_id]}"]'
        f=o.driver_add(path,rec['index']) if path=='rotation_euler' else o.driver_add(path)
        x=f.driver;x.type=rec['type']
        if x.type=='SCRIPTED':x.expression=rec['expression']
        for q in rec['variables']:
            assert q['type']=='SINGLE_PROP'
            v=x.variables.new();v.type=q['type'];v.name=q['name']
            v.targets[0].id=objects[q['id']];v.targets[0].data_path=q['path']
    o.hide_viewport=d['hide_viewport'];o.hide_render=d['hide_render'];o.hide_set(d['hide_view_layer'])
for m in list(D.meshes):
    if not m.users:D.meshes.remove(m)
C.scene.unit_settings.system=j['unit_system'];C.scene.unit_settings.scale_length=j['unit_scale']
ctrl=objects['ICE CRYSTAL｜ここで調整']
C.view_layer.objects.active=ctrl;ctrl.select_set(True)
for screen in D.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            v=a.spaces.active
            v.region_3d.view_location=(0,4.45,4.25);v.region_3d.view_distance=29
            v.region_3d.view_rotation=Vector((19,-24,12)).to_track_quat('Z','Y')
            v.region_3d.view_perspective='ORTHO'
            v.overlay.show_overlays=False;v.shading.color_type='MATERIAL'
        if a.type=='PROPERTIES':
            try:a.spaces.active.context='OBJECT'
            except TypeError:pass
C.view_layer.update()
assert all(o.library is None for o in objects.values())
assert all(g.library is None for g in D.node_groups)
assert all(m.library is None for m in D.materials)
outfile.parent.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=str(outfile),compress=True)
print(f'Rebuilt {len(objects)} objects / {len(meshes)} meshes to {outfile}',flush=True)
