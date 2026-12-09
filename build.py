"""Assemble a checked design and build it in Blender without a source .blend."""
import argparse
import json
from pathlib import Path
import re
import shlex
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parent
COMMON = ROOT / "common"

def restore_native_snapshot(common, validated):
    """Retain Blender-sensitive float/attribute/ID ordering validated by Lean.

    Lean's exact JSON values are canonicalized on output. Blender
    Boolean evaluations are sensitive to the order of the common data blocks.
    Restore only the representation, and assert the checked values didn't change.
    """
    blob = json.loads(validated.read_text(encoding="utf-8"))
    base = {k: v for k, v in common.items() if k != "relief_mounts"}
    mesh_order = dict.fromkeys(o["data"] for o in base["objects"] if o["data"])
    if set(mesh_order) != set(blob["meshes"]):
        raise ValueError("The assembly must reference every declared mesh.")
    base["meshes"] = {k: common["meshes"][k] if k in common["meshes"] else blob["meshes"][k] for k in mesh_order}
    if base != blob:
        raise ValueError("Blender serialization does not match Lean's validated values.")
    validated.write_text(json.dumps(base,ensure_ascii=False,allow_nan=False),encoding="utf-8")

def main():
    variants = ROOT / "variants"
    designs = sorted(p.parent.name for p in variants.glob("*/relief.json")
                     if re.fullmatch(r"[a-z0-9][a-z0-9-]{0,39}", p.parent.name))
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--design", choices=designs, default="snow")
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--verify", action="store_true", help="Check the packaged snow/cloud reference")
    parser.add_argument("--lean", default="lean", help="Lean 4.19.0 executable")
    parser.add_argument("--blender", default="blender", help="Blender 4.3.2 executable")
    opts = parser.parse_args()
    output = opts.output.resolve()
    if output.suffix.lower() != ".blend" or output.exists():
        parser.error("Choose a new path ending in .blend.")
    if opts.verify and opts.design not in {"snow", "cloud"}:
        parser.error("No visual regression reference for "+opts.design+
                     "; omit --verify to build the variant.")
    def run(*argv):
        argv = [str(value) for value in argv]
        print("+ " + shlex.join(argv), flush=True)
        subprocess.run(argv, check=True, cwd=ROOT)
    common = json.loads((COMMON/"assembly.json").read_text(encoding="utf-8"))
    with tempfile.TemporaryDirectory(prefix="eyewear-validated-") as tmp:
        run(opts.lean, "--run", COMMON/"IceCrystal.lean", COMMON,
            variants/opts.design/"relief.json", opts.design, tmp)
        restore_native_snapshot(common, Path(tmp)/"assembly.json")
        run(opts.blender, "--background", "--factory-startup", "--disable-autoexec", "-t", "4",
            "--python-exit-code", "1", "--python", COMMON/"rebuild.py", "--",
            "--validated", tmp, "--output", output)
    if opts.verify:
        run(opts.blender, "--background", "--disable-autoexec", output, "-t", "4",
            "--python-exit-code", "1", "--python", ROOT/"tests"/"verify.py", "--", opts.design)

if __name__ == "__main__":
    main()
