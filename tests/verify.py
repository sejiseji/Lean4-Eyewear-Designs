"""Reopen and verify an ICE CRYSTAL Blender model on nine model settings."""
import bpy,hashlib,json,sys
from pathlib import Path
P=Path(__file__).resolve().parent
D=bpy.data; C=bpy.context
setup=json.loads((P.parent/'common'/'assembly.json').read_text(encoding='utf8'))
ctrl=D.objects['ICE CRYSTAL｜ここで調整']
keys=['01 輪郭の丸み','02 ツルの伸縮','03 耳当てのカーブ','04 ブリッジの反り','05 ツルの折りたたみ','06 レンズ反射']
initial=[ctrl[k] for k in keys]
assert initial==[0,.7,0,0,0,True],initial
poses=[
 ('home',0,.7,0,0,0,True),('home_reflection_off',0,.7,0,0,0,False),
 ('out_short',0,0,-1,-1,-1,True),('out_long_rounded',1,1,1,1,-1,False),
 ('closed_long_rounded',1,1,1,1,1,True),('closed_short',0,0,-1,-1,1,False),
 ('fold_stage_one',.3,.4,.5,-.5,.27,True),('fold_stage_two',.8,.1,1,-1,.7,False),
 ('negative_mid',.1,.9,-1,1,-.5,True)]
def qvec(v):return tuple(round(float(x),5) or 0.0 for x in v)
def cycle(fs):
    i=min(range(len(fs)),key=lambda i:fs[i])
    return fs[i:]+fs[:i]
def sha(x):
    return hashlib.sha256(repr(x).encode('utf-8')).hexdigest()
def sample(name):
    o=D.objects[name].evaluated_get(C.evaluated_depsgraph_get());m=o.data
    v=[qvec(o.matrix_world@p.co) for p in m.vertices]
    face=[]
    for p in m.polygons:
        material=m.materials[p.material_index] if m.materials else None
        face.append((cycle(tuple(v[k] for k in p.vertices)),material.name if material else '',p.use_smooth))
    sharp=sorted(tuple(sorted((v[a],v[b]))) for e in m.edges if e.use_edge_sharp for a,b in [e.vertices])
    return dict(vertices=len(v),faces=len(face),geo=sha((sorted(v),sorted(face),sharp)),
                materials=sorted({x[1] for x in face}))
def core_sum():
    # Compare render behavior, not labels or graph editor coordinates.
    t=D.node_groups['ICE CRYSTAL｜上下左右から流れる光']
    a=[]
    for n in t.nodes:
        if n.type=='FRAME':continue
        inputs=[]
        for s in n.inputs:
            if not s.enabled or s.is_linked or not hasattr(s,'default_value'):continue
            v=s.default_value
            if isinstance(v,(bool,int,float,str)):x=v
            else:x=tuple(v)
            inputs.append((s.identifier,x))
        a.append((n.name,n.bl_idname,getattr(n,'operation',''),getattr(n,'interpolation_type',''),inputs))
    wires=sorted((q.from_node.name,q.from_socket.identifier,q.to_node.name,q.to_socket.identifier) for q in t.links)
    return sha((sorted(a),wires))
records={}
names=[o['name'] for o in setup['objects'] if o['type']=='MESH' and not o['hide_render']]
assert len(names)==33
for label,*values in poses:
    for k,v in zip(keys,values):ctrl[k]=v
    ctrl.update_tag();C.view_layer.update()
    records[label]={n:sample(n) for n in names}
    lens='Winter / clear optical lens' if values[-1] else 'Winter / clear optical lens | No reflection'
    assert all(records[label]['glasses lens '+s]['materials']==[lens] for s in ('left','right'))
for k,v in zip(keys,initial):ctrl[k]=v
ctrl.update_tag();C.view_layer.update()
actual=dict(precision=5,poses=records,lens_shader=core_sum())

design=sys.argv[sys.argv.index('--')+1]
expected=json.loads((P/'reference.json').read_text(encoding='utf8'))
assert actual['lens_shader']==expected['lens_shader'],'Lens shader differs.'
assert set(records)==set(expected['poses'])
for pose, parts in records.items():
    base=expected['poses'][pose]
    want=base['common'] | base['reliefs'][design]
    assert set(parts)==set(want)
    different=[k for k in parts if parts[k]!=want[k]]
    assert not different,(design,pose,different)
print(f'PASS {design}: 33 meshes × 9 settings match the packaged reference; lens shader matches.',flush=True)
