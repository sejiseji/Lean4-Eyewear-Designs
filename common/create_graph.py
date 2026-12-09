"""Recreate all node trees from literal typed design data."""
import bpy
D=bpy.data

def create_graph(graph):
    specs=graph['trees']
    groups={}; socket_ids={}
    for name, spec in graph['materials'].items():
        m=D.materials.new(name)
        m.use_nodes=spec['useNodes']
        for k,v in spec['settings'].items():
            setattr(m,k,v)
        m.use_fake_user=True
        if m.use_nodes: groups['Material/'+name]=m.node_tree
    for name,s in specs.items():
        if name not in groups:
            groups[name]=D.node_groups.new(name,s['type'])
            groups[name].use_fake_user=True
    def value(v):
        if isinstance(v,dict):
            return {'Material':D.materials,'Object':D.objects}[v['id_type']][v['name']]
        return v
    for name,spec in specs.items():
        tree=groups[name]; tree.nodes.clear()
        idmap=socket_ids[name]={}
        # Allocate in original identifier order. Deleted indices are reserved
        # temporarily; then restore the original editor order.
        by_index={int(s['id'].removeprefix('Socket_')):s for s in spec['interface']}
        ports={}; unused=[]
        for idx in range(max(by_index,default=-1)+1):
            s=by_index.get(idx)
            if s is None:
                unused.append(tree.interface.new_socket(name='_reserved',in_out='INPUT',socket_type='NodeSocketFloat'))
                continue
            v=tree.interface.new_socket(name=s['name'],in_out=s['direction'],socket_type=s['type'])
            idmap[s['id']]=v.identifier
            ports[s['id']]=v
            for k,x in s['settings'].items():setattr(v,k,value(x))
        for v in unused:tree.interface.remove(v)
        for i,s in enumerate(spec['interface']):tree.interface.move(ports[s['id']],i)
    for name,spec in specs.items():
        tree=groups[name]
        nodes={}
        child={}
        for d in spec['nodes']:
            n=tree.nodes.new(d['type']); n.name=d['name']
            nodes[d['name']]=n
            if 'child' in d:
                child[n.name]=d['child']
                n.node_tree=groups[d['child']]
            for k,v in d['settings'].items():
                if k!='is_active_output':setattr(n,k,v)
            n.color=d['color'];n.use_custom_color=d['custom_color']
        def sock(n,ident,incoming):
            node=nodes[n]
            mapping=socket_ids[name] if node.bl_idname in ('NodeGroupInput','NodeGroupOutput') else socket_ids.get(child.get(n),{})
            return (node.inputs if incoming else node.outputs)[mapping.get(ident,ident)]
        for d in spec['nodes']:
            n=nodes[d['name']]
            if d['parent']:n.parent=nodes[d['parent']]
            n.location=d['pos']
            if d['settings'].get('is_active_output'):n.is_active_output=True
            for s in d['inputs']:
                if 'default' in s:
                    recipient=sock(n.name,s['id'],True)
                    assert recipient.enabled and recipient.bl_idname==s['type'],(name,n.name,s['id'])
                    recipient.default_value=value(s['default'])
            if 'outputDefault' in d:n.outputs[0].default_value=value(d['outputDefault'])
        made=[]
        for w in spec['links']:
            a=sock(w['src'],w['out'],False)
            b=sock(w['dst'],w['inp'],True)
            wire=tree.links.new(a,b)
            assert wire.is_valid,(name,w)
            if b.is_multi_input:made.append((w['rank'],wire))
        # Match relative rank at each multi-input socket (creation order isn't portable).
        for b in {l.to_socket for _,l in made}:
            wanted=[l for _,l in sorted(((i,l) for i,l in made if l.to_socket==b),key=lambda a:a[0])]
            current=sorted(wanted,key=lambda l:l.multi_input_sort_id)
            for idx,target in enumerate(wanted):
                if current[idx]!=target:
                    other=current.index(target)
                    current[idx].swap_multi_input_sort_id(target)
                    current[idx],current[other]=current[other],current[idx]
    return socket_ids
