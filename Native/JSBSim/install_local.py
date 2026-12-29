"""Stage a local Windows JSBSim build and its evaluation aircraft for Unity."""

import argparse
from pathlib import Path
from shutil import copy2
import re


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("jsbsim_source", type=Path)
    parser.add_argument("native_build", type=Path)
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[2]
    bridge = args.native_build / "FlightLabJSBSim.dll"
    runtimes = [path for path in args.native_build.glob("*.dll")
                if re.fullmatch(r"(lib)?JSBSim(-[^.]+)?\.dll", path.name, re.IGNORECASE)]
    if not bridge.is_file() or len(runtimes) != 1:
        parser.error("build the FlightLabJSBSim target and supply its directory containing both DLLs")

    data = {
        "aircraft/f15/f15.xml": "aircraft/f15/f15.xml",
        "engine/F100-PW-229.xml": "engine/F100-PW-229.xml",
        "engine/direct.xml": "engine/direct.xml",
        "LICENSE.txt": "COPYING",
    }
    for source in data.values():
        if not (args.jsbsim_source / source).is_file():
            parser.error(f"missing JSBSim source data: {source}")

    plugins = project / "Assets/Plugins/x86_64"
    plugins.mkdir(parents=True, exist_ok=True)
    for library in (bridge, *runtimes):
        copy2(library, plugins / library.name)

    data_root = project / "Assets/StreamingAssets/JSBSim"
    for destination, source in data.items():
        target = data_root / destination
        target.parent.mkdir(parents=True, exist_ok=True)
        copy2(args.jsbsim_source / source, target)
    print("Plugin and evaluation data staged for Unity.")


if __name__ == "__main__":
    main()
