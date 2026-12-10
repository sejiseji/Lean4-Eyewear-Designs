"""Build a checked ICE CRYSTAL variation; optionally create a ready Prefab in Unity."""
import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent

def executable(s):
    path = Path(s).expanduser()
    if path.is_file():
        return str(path.resolve())
    found = shutil.which(s)
    if not found:
        raise ValueError("Executable not found: " + s)
    return found

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("motif", nargs="?", help="snow / cloud / cat / shiba / shima-enaga")
    p.add_argument("--source", default=HERE/"design", type=Path, help="checked Lean/Blender design pack")
    p.add_argument("--design", help="alternative to the positional motif name")
    p.add_argument("--output", type=Path, help="new output directory (default: out-MOTIF beside script)")
    p.add_argument("--lean")
    p.add_argument("--blender")
    p.add_argument("--unity", help="Unity Editor executable")
    p.add_argument("--project", type=Path, help="Unity project with the included Assets already installed")
    p.add_argument("--template")
    p.add_argument("--fbx-only", action="store_true", help="skip Unity without changing local settings")
    args = p.parse_args()
    if (args.design is None) == (args.motif is None):
        p.error("specify exactly one motif, e.g. cat")
    args.design = args.design if args.design is not None else args.motif
    config = HERE/"eyewear.local.json"
    settings = {}
    if config.is_file():
        try:
            settings = json.loads(config.read_text(encoding="utf-8-sig"))
            if not isinstance(settings, dict) or any(
                key not in {"lean", "blender", "unity", "project", "template"}
                or not isinstance(value, str) for key, value in settings.items()
            ):
                raise ValueError("expected named path strings (see eyewear.example.json)")
        except (OSError, ValueError) as ex:
            p.error("eyewear.local.json: " + str(ex))

    def configured_path(key):
        val = settings.get(key, "")
        if not val:
            return None
        path = Path(val).expanduser()
        return str(path if path.is_absolute() else HERE/path) if path.parent != Path(".") or (HERE/path).is_file() else val

    args.lean = args.lean or configured_path("lean") or "lean"
    args.blender = args.blender or configured_path("blender") or "blender"
    if args.fbx_only:
        if args.unity or args.project:
            p.error("--fbx-only cannot be combined with --unity or --project")
    else:
        args.unity = args.unity or configured_path("unity")
        project = settings.get("project", "")
        if args.project is None and project:
            args.project = HERE/Path(project).expanduser()
    args.template = args.template or settings.get("template") or "Assets/ICECrystal/Ready/ICE_CRYSTAL_Ready.prefab"
    if not re.fullmatch(r"[a-z0-9][a-z0-9-]{0,39}", args.design):
        p.error("invalid design name")
    if bool(args.unity) != bool(args.project):
        p.error("--unity and --project must be specified together")
    src = args.source.resolve()
    out = args.output.resolve() if args.output is not None else HERE/("out-"+args.design)
    if args.output is None:
        number = 2
        while out.exists():
            out = HERE/("out-"+args.design+"-"+str(number))
            number += 1
    if out.exists() or not out.parent.is_dir():
        p.error("choose a new output folder under an existing directory")
    if not (src/"build.py").is_file() or not (src/"variants"/args.design/"relief.json").is_file():
        p.error("design pack or selected motif not found")
    try:
        lean = executable(args.lean)
        blender = executable(args.blender)
        unity = executable(args.unity) if args.unity else None
        version = subprocess.check_output([lean,"--version"],text=True)
        if not re.search(r"\bversion 4\.19\.0\b",version):
            p.error("use Lean 4.19.0 for this design pack")
    except (ValueError,OSError,subprocess.CalledProcessError) as ex:
        p.error(str(ex))
    if unity:
        project = args.project.resolve()
        if (project/"Temp"/"UnityLockfile").exists():
            p.error("close this Unity project before running batch import")
        if not (project/"Assets"/"ICECrystal"/"Editor"/"IceCrystalAutoImport.cs").is_file():
            p.error("copy the included Assets into the Unity project first")
        if not (args.template.startswith("Assets/") and "\\" not in args.template
                and ".." not in Path(args.template).parts and args.template.endswith(".prefab")
                and (project/args.template).is_file()):
            p.error("compatible template path inside Assets required")
    out.mkdir()
    name = "ICE_CRYSTAL_"+args.design
    blend = out/(name+".blend")
    fbx = out/(name+".fbx")
    subprocess.run([sys.executable,str(src/"build.py"),"--design",args.design,
                    "--output",str(blend),"--lean",lean,"--blender",blender],check=True)
    subprocess.run([blender,"--background","--disable-autoexec",str(blend),"-t","4",
                    "--python-exit-code","1","--python",str(HERE/"export_fbx.py"),
                    "--","--fbx",str(fbx)],check=True)
    b = json.loads(fbx.with_suffix(".bindings.json").read_text(encoding="utf-8"))
    if not fbx.is_file() or len(b["colors"]) != 17:
        raise RuntimeError("FBX or canonical material slots missing")
    print("FBX:",fbx,"neutral width:",round(1000*b["bounds_metres"][0],2),"mm",flush=True)
    if unity:
        log = out/"unity-import.log"
        subprocess.run([unity,"-batchmode","-nographics","-quit","-projectPath",str(project),
                        "-executeMethod","IceCrystalTools.IceCrystalAutoImport.Batch",
                        "-iceFbx",str(fbx),"-iceTemplate",args.template,
                        "-iceName",name,"-logFile",str(log)],check=True)
        marker = re.findall(r"^ICE_AUTO_PREFAB (Assets/[^\r\n]+\.prefab)\s*$",
                            log.read_text(encoding="utf-8",errors="replace"),re.M)
        if len(marker)!=1 or not (project/marker[0]).is_file():
            raise RuntimeError("Unity did not verify a saved Prefab. See unity-import.log.")
        print("Unity Prefab:",marker[0],flush=True)

if __name__ == "__main__":
    main()
