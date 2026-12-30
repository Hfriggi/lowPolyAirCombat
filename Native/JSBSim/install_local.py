"""Stage a local Windows JSBSim build and its evaluation aircraft for Unity."""

import argparse
from pathlib import Path
from shutil import copy2
import re
import xml.etree.ElementTree as ET


def stage_turbine(source, destination, name, thrust=None):
    """Stage a slightly softer game engine without modifying the upstream engine deck."""
    tree = ET.parse(source)
    engine = tree.getroot()
    engine.set("name", name)
    limits = [engine.find(kind) for kind in ("milthrust", "maxthrust")]
    original = [float(limit.text) for limit in limits] if thrust is None else thrust
    for limit, force in zip(limits, original):
        limit.text = f"{force * 0.90:.2f}"
    destination.parent.mkdir(parents=True, exist_ok=True)
    ET.indent(tree)
    tree.write(destination, encoding="utf-8", xml_declaration=True)


def stage_f15_profile(source, destination):
    """Keep the upstream data intact and author a local, game-tuned aircraft variant."""
    ET.register_namespace("xsi", "http://www.w3.org/2001/XMLSchema-instance")
    tree = ET.parse(source, parser=ET.XMLParser(target=ET.TreeBuilder(insert_comments=True)))
    aircraft = tree.getroot()
    aircraft.set("name", "FlightLab F-15")
    for engine in aircraft.findall("./propulsion/engine[@file='F100-PW-229']"):
        engine.set("file", "flightlab-f100")
    rudder_gain = aircraft.find(".//aerosurface_scale[@name='Rudder Control']/gain")
    rudder_travel = aircraft.find(".//kinematic[@name='rudder position']/traverse")
    drag = aircraft.find("./aerodynamics/axis[@name='DRAG']")
    if rudder_gain is None or rudder_travel is None or drag is None:
        raise ValueError("Unexpected upstream F-15 flight model")

    aileron_travel = aircraft.find(".//kinematic[@name='aileron pos norm']/traverse")
    aileron_gains = [aircraft.find(f".//aerosurface_scale[@name='{side} Aileron Control']/gain")
                     for side in ("Left", "Right")]
    if aileron_travel is None or any(gain is None for gain in aileron_gains):
        raise ValueError("Unexpected upstream F-15 aileron model")
    elevator = aircraft.find(".//kinematic[@name='elevator position']/traverse")
    if elevator is None:
        raise ValueError("Unexpected upstream F-15 elevator model")

    # Simcade tuning, not a claim about the performance of a real aircraft.
    rudder_gain.text = str(float(rudder_gain.text) * 1.20)
    for duration in rudder_travel.findall("setting/time"):
        duration.text = str(float(duration.text) * 0.55)
    for gain in aileron_gains:
        gain.text = str(float(gain.text) * 1.28)
    for duration in aileron_travel.findall("setting/time"):
        duration.text = str(float(duration.text) * 0.50)
    for duration in elevator.findall("setting/time"):
        duration.text = str(float(duration.text) * 0.70)

    effect = ET.SubElement(drag, "function", name="aero/force/flightlab-speedbrake")
    ET.SubElement(effect, "description").text = "FlightLab gameplay speedbrake drag"
    product = ET.SubElement(effect, "product")
    for prop in ("aero/qbar-psf", "metrics/Sw-sqft", "fcs/speedbrake-pos-norm"):
        ET.SubElement(product, "property").text = prop
    ET.SubElement(product, "value").text = "0.065"
    destination.parent.mkdir(parents=True, exist_ok=True)
    ET.indent(tree)
    tree.write(destination, encoding="utf-8", xml_declaration=True)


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
    stage_turbine(args.jsbsim_source / "engine/F100-PW-229.xml", data_root / "engine/flightlab-f100.xml", "FlightLab F100")
    stage_f15_profile(args.jsbsim_source / "aircraft/f15/f15.xml", data_root / "aircraft/flightlab-f15/flightlab-f15.xml")
    print("Plugin and evaluation data staged for Unity.")


if __name__ == "__main__":
    main()
