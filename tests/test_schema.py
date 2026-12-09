"""Assert the real Lean executable rejects incompatible or malformed reliefs."""
import argparse
import copy
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
p = argparse.ArgumentParser(description=__doc__)
p.add_argument("--lean", default="lean")
args = p.parse_args()
base = json.loads((ROOT/"common"/"assembly.json").read_text())
graph = (ROOT/"common"/"graph.json").read_bytes()
relief = json.loads((ROOT/"variants"/"cloud"/"relief.json").read_text())

def alter(case, a, r):
    if case == "unrelated override":
        r["meshes"] = {"glasses bridge": {}}
        return "Unexpected field relief/meshes"
    if case == "material override":
        r["left"]["materials"] = ["Winter / graphite titanium"]
        return "Unexpected field relief/left/materials"
    if case == "missing side":
        del r["right"]
        return "right"
    if case == "wrong id":
        r["id"] = "snow"
        return "schema or id"
    if case == "bad index":
        r["left"]["faces"][0][0] = len(r["left"]["points"])
        return "Invalid face/edge index"
    if case == "duplicate mount":
        a["meshes"][a["relief_mounts"]["left"]["mesh"]] = {}
        return "already contains relief mesh"
    if case == "unsafe shared control":
        next(o for o in a["objects"] if o["name"]=="ICE CRYSTAL｜ここで調整")["props"]["02 ツルの伸縮"]=2
        return "Invalid control range"
    raise ValueError(case)

for case in ("unrelated override", "material override", "missing side", "wrong id",
             "bad index", "duplicate mount", "unsafe shared control"):
    a,r=copy.deepcopy(base),copy.deepcopy(relief)
    expected=alter(case,a,r)
    with tempfile.TemporaryDirectory(prefix="eyewear-invalid-") as temp:
        t=Path(temp)
        for file, data in [(t/"assembly.json",a),(t/"relief.json",r)]:
            file.write_text(json.dumps(data,ensure_ascii=False),encoding="utf8")
        (t/"graph.json").write_bytes(graph)
        target=t/"validated"
        proc=subprocess.run([args.lean,"--run",str(ROOT/"common"/"IceCrystal.lean"),
                             str(t),str(t/"relief.json"),"cloud",str(target)],
                            cwd=ROOT,text=True,capture_output=True)
        assert proc.returncode==1 and expected in proc.stderr and not target.exists(),(case,proc.stdout,proc.stderr)
        print("PASS rejected:",case,flush=True)
