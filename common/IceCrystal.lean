import Lean
open Lean

/-! Executable schema for ICE CRYSTAL. The design instances live in
    assembly.json and graph.json; no native Blender file is required. -/
namespace IceCrystal

abbrev Table (α : Type) := List (String × α)

def table [FromJson α] (j : Json) : Except String (Table α) := do
  let fields ← j.getObj?
  (fields.fold (fun acc k v => (k, v) :: acc) []).mapM fun (k, v) => do
    match fromJson? v with
    | .ok x => pure (k, x)
    | .error e => throw s!"{k}: {e}"

structure Port where
  id : String
  «type» : String
  enabled : Bool
  multi : Bool
  «default» : Option Json := none
  deriving FromJson

structure InterfacePort where
  name : String
  id : String
  direction : String
  «type» : String
  settings : Json
  deriving FromJson

structure Node where
  name : String
  «type» : String
  parent : Option String
  pos : Array Float
  color : Array Float
  custom_color : Bool
  settings : Json
  inputs : Array Port
  outputs : Array Port
  child : Option String := none
  outputDefault : Option Json := none
  deriving FromJson

structure Wire where
  src : String
  out : String
  dst : String
  inp : String
  rank : Int
  deriving FromJson

structure Tree where
  «type» : String
  interface : Array InterfacePort
  nodes : Array Node
  links : Array Wire
  deriving FromJson

structure Material where
  settings : Json
  useNodes : Bool
  deriving FromJson

structure MeshAttribute where
  «type» : String
  domain : String
  values : Array Json
  deriving FromJson

structure Mesh where
  vertices : Array (Array Float)
  loose_edges : Array (Array Nat)
  faces : Array (Array Nat)
  face_materials : Array Nat
  smooth_faces : Array Bool
  sharp_edges : Array (Array Nat)
  materials : Array (Option String)
  attributes : Json
  deriving FromJson

structure Modifier where
  name : String
  group : String
  values : Json
  show_viewport : Bool
  show_render : Bool
  deriving FromJson

structure DriverVar where
  «type» : String
  name : String
  id : String
  path : String
  deriving FromJson

structure Driver where
  path : String
  index : Nat
  «type» : String
  expression : String
  variables : Array DriverVar
  deriving FromJson

structure Part where
  name : String
  data : Option String
  «type» : String
  collections : Array String
  parent : Option String
  parent_inverse : Array (Array Float)
  location : Array Float
  rotation : Array Float
  rotation_mode : String
  scale : Array Float
  hide_render : Bool
  hide_viewport : Bool
  hide_view_layer : Bool
  display_type : String
  display_size : Float
  props : Json
  prop_ui : Json
  modifiers : Array Modifier
  drivers : Array Driver
  deriving FromJson

structure Assembly where
  schema : Nat
  blender : Array Nat
  unit_system : String
  unit_scale : Float
  collections : Array String
  objects : Array Part
  meshes : Json
  root_node_groups : Array String
  root_materials : Array String
  deriving FromJson

def require (ok : Bool) (why : String) : Except String Unit :=
  if ok then pure () else throw why

def getRequired (context : String) (x : Option α) : Except String α :=
  match x with | some v => .ok v | none => .error context

def lookup (t : Table α) (id : String) : Option α :=
  (t.find? (fun p => p.1 == id)).map Prod.snd

def unique [BEq α] (xs : List α) : Bool :=
  xs.eraseDups.length == xs.length

def finite (xs : Array Float) (n : Nat) : Bool :=
  xs.size == n && xs.all Float.isFinite

def requireObject (j : Json) : Except String Unit := do
  let _ ← j.getObj?
  pure ()

-- Ensure every decoded ID default points to something that the assembler will create.
def checkRef (mats objs : List String) (j : Json) : Except String Unit := do
  if let .obj _ := j then
    let kind ← j.getObjValAs? String "id_type"
    let name ← j.getObjValAs? String "name"
    require ((kind == "Material" && mats.contains name) ||
             (kind == "Object" && objs.contains name)) s!"Unknown reference {kind}/{name}"

def checkDefault (mats objs : List String) (ty : String) (j : Json) : Except String Unit := do
  if j == .null then
    require (["NodeSocketObject","NodeSocketMaterial"].contains ty) s!"Null default for {ty}"
  else if ty == "NodeSocketObject" || ty == "NodeSocketMaterial" then
    let actual ← j.getObjValAs? String "id_type"
    require ("NodeSocket" ++ actual == ty) s!"Invalid ID default for {ty}"
    checkRef mats objs j
  else
    let valid ←
      if ty.startsWith "NodeSocketFloat" then pure ((← fromJson? (α := Float) j).isFinite)
      else if ty.startsWith "NodeSocketInt" then pure (fromJson? (α := Int) j).isOk
      else if ty == "NodeSocketBool" then pure (fromJson? (α := Bool) j).isOk
      else if ty == "NodeSocketString" then pure (fromJson? (α := String) j).isOk
      else if ty.startsWith "NodeSocketVector" || ty == "NodeSocketRotation" then pure (finite (← fromJson? j) 3)
      else if ty == "NodeSocketColor" then pure (finite (← fromJson? j) 4)
      else throw s!"Unsupported default for {ty}"
    require valid s!"Invalid default for {ty}"

-- A finite fuel budget detects any cycle on the walk through nested groups.
def acyclicFrom (children : String → List String) : Nat → String → Bool
  | 0, _ => false
  | fuel+1, name => (children name).all (acyclicFrom children fuel)

def compatible (a b : String) : Bool :=
  a == b || (a == "NodeSocketFloat" && b == "NodeSocketFloatFactor")

def boundedAncestors (next : String → Option String) : Nat → String → Bool
  | 0, _ => false
  | fuel + 1, id => match next id with
    | none => true
    | some p => boundedAncestors next fuel p

def validate (a : Assembly) (trees : Table Tree) (mats : Table Material) : Except String Unit := do
  require (a.schema == 1 && a.blender == #[4,3,2]) "Unrecognized design / Blender snapshot version"
  require (a.unit_scale.isFinite && a.unit_scale > 0) "Invalid unit scale"
  let meshes : Table Mesh ← table a.meshes
  let partNames := a.objects.toList.map (·.name)
  let matNames := mats.map Prod.fst
  require (unique partNames && unique a.collections.toList) "Duplicate object or collection name"
  let parts := a.objects.toList.map fun p => (p.name,p)
  for g in a.root_node_groups do
    let t ← getRequired s!"Missing root graph {g}" (lookup trees g)
    require (t.type == "GeometryNodeTree") s!"Wrong root graph kind {g}"
  for m in a.root_materials do
    let _ ← getRequired s!"Missing root material {m}" (lookup mats m)
  for (name, m) in mats do
    requireObject m.settings
    if m.useNodes then
      let t ← getRequired s!"Missing shader of {name}" (lookup trees ("Material/" ++ name))
      require (t.type == "ShaderNodeTree") s!"Wrong shader kind of {name}"
  for (name, mesh) in meshes do
    require (mesh.vertices.all (fun v => finite v 3)) s!"Invalid vertices: {name}"
    let indices := fun (xs : Array Nat) => xs.all (· < mesh.vertices.size)
    require (mesh.faces.all (fun f => f.size >= 3 && indices f) &&
      (mesh.loose_edges ++ mesh.sharp_edges).all (fun e => e.size == 2 && indices e))
      s!"Invalid face/edge index: {name}"
    require (mesh.face_materials.size == mesh.faces.size && mesh.smooth_faces.size == mesh.faces.size &&
      mesh.face_materials.all (· < max 1 mesh.materials.size)) s!"Invalid material or smooth flags: {name}"
    require (mesh.materials.all (fun m => m.isNone || matNames.contains (m.getD ""))) s!"Invalid material slot: {name}"
    let attrs : Table MeshAttribute ← table mesh.attributes
    for (k, x) in attrs do
      let supported := ["FLOAT2","FLOAT_VECTOR","FLOAT","INT","BOOLEAN"]
      require (supported.contains x.type) s!"Unsupported attribute {name}/{k}"
      let count ← match x.domain with
        | "POINT" => pure mesh.vertices.size
        | "FACE" => pure mesh.faces.size
        | "CORNER" => pure (mesh.faces.foldl (fun sum f => sum + f.size) 0)
        | _ => throw s!"Unsupported attribute domain {name}/{k}"
      require (x.values.size == count) s!"Wrong attribute size {name}/{k}"
      for v in x.values do
        let ok ← match x.type with
          | "FLOAT2" => pure (finite (← fromJson? v) 2)
          | "FLOAT_VECTOR" => pure (finite (← fromJson? v) 3)
          | "FLOAT" => pure ((← fromJson? (α := Float) v).isFinite)
          | "INT" => pure ((fromJson? (α := Int) v).isOk)
          | _ => pure ((fromJson? (α := Bool) v).isOk)
        require ok s!"Invalid attribute value {name}/{k}"
  for p in a.objects do
    require ((p.type == "EMPTY" && p.data.isNone) ||
      (p.type == "MESH" && (lookup meshes (p.data.getD "")).isSome)) s!"Invalid mesh reference {p.name}"
    require (p.collections.size > 0 && p.collections.all a.collections.contains) s!"Invalid collection {p.name}"
    if let some par := p.parent then
      require (partNames.contains par) s!"Unknown parent of {p.name}"
    require (boundedAncestors (fun k => (lookup parts k).bind (·.parent)) (parts.length+1) p.name)
      s!"Parent cycle at {p.name}"
    require (finite p.location 3 && finite p.rotation 3 && finite p.scale 3 &&
      p.parent_inverse.size == 4 && p.parent_inverse.all (fun v => finite v 4)) s!"Invalid transform {p.name}"
    requireObject p.props
    requireObject p.prop_ui
    for mod in p.modifiers do
      let t ← getRequired s!"Missing modifier group {mod.group}" (lookup trees mod.group)
      require (t.type == "GeometryNodeTree") s!"Modifier uses a non-geometry group: {mod.group}"
      for (_, v) in (← table (α := Json) mod.values) do
        checkRef matNames partNames v
    for drv in p.drivers do
      require (["SCRIPTED","AVERAGE"].contains drv.type && unique (drv.variables.toList.map (·.name))) s!"Invalid driver: {p.name}/{drv.path}"
      for v in drv.variables do
        require (v.type == "SINGLE_PROP" && partNames.contains v.id) s!"Invalid driver target: {p.name}/{drv.path}"
  let children := fun name =>
    ((lookup trees name).map (fun t => t.nodes.toList.filterMap (·.child))).getD []
  for (name,t) in trees do
    require (acyclicFrom children (trees.length+1) name) s!"Cyclic nested graphs: {name}"
    require (["GeometryNodeTree","ShaderNodeTree"].contains t.type && unique (t.nodes.toList.map (·.name)) &&
      unique (t.interface.toList.map (·.id))) s!"Invalid tree type or duplicate IDs: {name}"
    let nodes := t.nodes.toList.map fun n => (n.name,n)
    for s in t.interface do
      require (["INPUT","OUTPUT"].contains s.direction) s!"Invalid interface direction {name}/{s.name}"
      requireObject s.settings
      if let .ok v := s.settings.getObjVal? "default_value" then checkDefault matNames partNames s.type v
    for n in t.nodes do
      require (finite n.pos 2 && finite n.color 3) s!"Invalid editor coordinates {name}/{n.name}"
      requireObject n.settings
      if let some p := n.parent then
        let frame ← getRequired s!"Missing frame {name}/{p}" (lookup nodes p)
        require (frame.type == "NodeFrame") s!"Invalid node parent {name}/{n.name}"
      require (boundedAncestors (fun k => (lookup nodes k).bind (·.parent)) (nodes.length+1) n.name)
        s!"Frame cycle at {name}/{n.name}"
      if let some child := n.child then
        let g ← getRequired s!"Missing subgraph {name}/{child}" (lookup trees child)
        require (g.type == t.type && child != name) s!"Invalid subgraph {name}/{child}"
        for s in g.interface do
          let ports := if s.direction == "INPUT" then n.inputs else n.outputs
          let p ← getRequired s!"Missing subgraph port {name}/{child}/{s.id}" (ports.find? (·.id == s.id))
          require (p.type == s.type) s!"Invalid subgraph port type {name}/{child}/{s.id}"
      for s in n.inputs do
        if let some v := s.default then checkDefault matNames partNames s.type v
    for w in t.links do
      let src ← getRequired s!"Missing source {name}/{w.src}" (lookup nodes w.src)
      let dst ← getRequired s!"Missing destination {name}/{w.dst}" (lookup nodes w.dst)
      let x ← getRequired s!"Missing output {name}/{w.src}/{w.out}" (src.outputs.find? (·.id == w.out))
      let y ← getRequired s!"Missing input {name}/{w.dst}/{w.inp}" (dst.inputs.find? (·.id == w.inp))
      require (x.enabled && y.enabled && compatible x.type y.type) s!"Invalid link {name}/{w.src} → {w.dst}: {x.type} → {y.type}"
      let incoming := t.links.filter (fun z => z.dst == w.dst && z.inp == w.inp)
      require (if y.multi then unique (incoming.toList.map (·.rank)) else incoming.size == 1)
        s!"Conflicting connections {name}/{w.dst}/{w.inp}"
  let ctrl ← getRequired "Missing user controls" (lookup parts "ICE CRYSTAL｜ここで調整")
  for (k,lo,hi) in ([("01 輪郭の丸み",0,1),("02 ツルの伸縮",0,1),("03 耳当てのカーブ",-1,1),
                    ("04 ブリッジの反り",-1,1),("05 ツルの折りたたみ",-1,1)] : List (String × Float × Float)) do
    let n ← ctrl.props.getObjValAs? Float k
    let ui ← ctrl.prop_ui.getObjVal? k
    let l ← ui.getObjValAs? Float "min"
    let h ← ui.getObjValAs? Float "max"
    require (lo == l && hi == h && lo <= n && n <= hi) s!"Invalid control range {k}"
  let _ ← ctrl.props.getObjValAs? Bool "06 レンズ反射"

def validateFiles (assembly graph : String) : Except String (Nat × Nat × Nat) := do
  let a : Assembly ← fromJson? (← Json.parse assembly)
  let g ← Json.parse graph
  let trees : Table Tree ← table (← g.getObjVal? "trees")
  let mats : Table Material ← table (← g.getObjVal? "materials")
  validate a trees mats
  return (a.objects.size,trees.length,mats.length)


/-! A variant owns only embossed geometry. Placement, material and the rest
    of the model are assigned by the two common mounts, not by variants. -/
structure ReliefMount where
  mesh : String
  center : Array JsonNumber
  material : String
  deriving FromJson

structure ReliefShape where
  points : Array (Array JsonNumber)
  faces : Array (Array Nat)
  smooth_faces : Array Bool
  sharp_edges : Array (Array Nat)
  uv : Option (Array (Array JsonNumber)) := none
  deriving FromJson

def fields (j : Json) : Except String (Table Json) := do
  let o ← j.getObj?
  return o.fold (fun acc k v => (k, v) :: acc) []

def restrict (j : Json) (allowed : List String) (context : String) : Except String Unit := do
  for (k, _) in (← fields j) do
    require (allowed.contains k) s!"Unexpected field {context}/{k}"

def meshFromRelief (m : ReliefMount) (r : ReliefShape) : Json :=
  let attr := fun (ty domain : String) (values : Json) =>
    Json.mkObj [("type",toJson ty),("domain",toJson domain),("values",values)]
  let n := r.points.size
  let uv := match r.uv with
    | some values => [("UVMap", attr "FLOAT2" "CORNER" (toJson values))]
    | none => []
  Json.mkObj [
    ("vertices", toJson (Array.replicate n (#[0,0,0] : Array Nat))),
    ("loose_edges", .arr #[]),
    ("faces", toJson r.faces),
    ("materials", toJson #[m.material]),
    ("face_materials", toJson (Array.replicate r.faces.size (0 : Nat))),
    ("smooth_faces", toJson r.smooth_faces),
    ("sharp_edges", toJson r.sharp_edges),
    ("attributes", Json.mkObj ([
      ("IC_Section_Center", attr "FLOAT_VECTOR" "POINT" (toJson (Array.replicate n m.center))),
      ("IC_Section_Profile", attr "FLOAT_VECTOR" "POINT" (toJson r.points))] ++ uv))]

def compose (base relief : Json) (design : String) : Except String Json := do
  restrict relief ["schema","id","left","right"] "relief"
  let schema ← relief.getObjValAs? Nat "schema"
  let id ← relief.getObjValAs? String "id"
  require (schema == 1 && id == design) "Relief schema or id does not match the selected design"
  let mountSpecs ← base.getObjVal? "relief_mounts"
  restrict mountSpecs ["left","right"] "relief_mounts"
  let mut meshes ← fields (← base.getObjVal? "meshes")
  for side in ["left","right"] do
    let spec ← mountSpecs.getObjVal? side
    restrict spec ["mesh","center","material"] s!"mount/{side}"
    let mount : ReliefMount ← fromJson? spec
    let modelId := "glasses cross accent " ++ side ++ "｜断面トポロジー"
    require (mount.mesh == modelId) s!"Invalid designated mount for {side}"
    require ((lookup meshes mount.mesh).isNone) s!"Common data already contains relief mesh {mount.mesh}"
    require (mount.center.size == 3) s!"Invalid mount center for {side}"
    let shape ← relief.getObjVal? side
    restrict shape ["points","faces","smooth_faces","sharp_edges","uv"] s!"relief/{side}"
    let geometry : ReliefShape ← fromJson? shape
    require (!geometry.points.isEmpty && !geometry.faces.isEmpty) s!"Empty relief for {side}"
    meshes := (mount.mesh, meshFromRelief mount geometry) :: meshes
  let other := (← fields base).filter fun (k, _) => !["relief_mounts","meshes"].contains k
  return Json.mkObj (("meshes", Json.mkObj meshes) :: other)

end IceCrystal

set_option maxRecDepth 4096 in
set_option maxHeartbeats 0 in
def main (args : List String) : IO UInt32 := do
  let [source, variant, design, dest] := args |
    IO.eprintln "Usage: lean --run common/IceCrystal.lean COMMON_DIR RELIEF_JSON DESIGN_ID VALIDATED_DIR"; return 2
  let s : System.FilePath := source
  let d : System.FilePath := dest
  let base ← IO.FS.readFile (s / "assembly.json")
  let relief ← IO.FS.readFile variant
  let graph ← IO.FS.readFile (s / "graph.json")
  let result := do
    let model ← IceCrystal.compose (← Json.parse base) (← Json.parse relief) design
    let assembly := model.compress
    let counts ← IceCrystal.validateFiles assembly graph
    pure (assembly, counts)
  match result with
  | .error err => IO.eprintln s!"Invalid design: {err}"; return 1
  | .ok (assembly, parts, trees, mats) =>
    IO.FS.createDirAll d
    IO.FS.writeFile (d / "assembly.json") assembly
    IO.FS.writeFile (d / "graph.json") graph
    IO.println s!"PASS Lean 4 ({design}): {parts} objects; {trees} node trees; {mats} materials"
    return 0
