"""Prepare the optional, locally supplied FlightGear roster for FlightLab."""

import argparse
from collections import defaultdict
from io import BytesIO
import json
import math
from pathlib import Path, PurePosixPath
import re
from shutil import copy2
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from PIL import Image

from install_local import stage_turbine
from mig29_simcade import expression, stage_mig29


def read_ac3d(contents, origin, require_gear=True):
    """Read the static, untransformed AC3Db meshes used by the two local packages."""
    lines = iter(contents.decode("latin-1").splitlines())
    if next(lines) != "AC3Db":
        raise ValueError("Expected an AC3Db model")
    materials = []
    parts = defaultdict(list)

    def read_object(gear=False, glass=False, hidden=False):
        name, texture = "", ""
        repeat = (1.0, 1.0)
        offset = (0.0, 0.0)
        vertices = []
        for line in lines:
            key, _, value = line.partition(" ")
            if key == "name":
                name = value.strip('"').lower()
                gear |= name == "landinggear" or bool(re.match(
                    r"^(?:gear[12]\.|nosegear[12]$|nosewheels$|wheel\.|(?:fwd|rear)geardoor|(?:fwd)?nosegeardoor)", name))
                glass |= name == "glass" or bool(re.match(r"canopy(?:back|forward)", name))
                hidden |= name in {"afetrburner", "afterburner", "logos", "lights"}
            elif key == "texture":
                texture = value.strip('"')
            elif key == "texrep":
                repeat = tuple(map(float, value.split()))
            elif key == "texoff":
                offset = tuple(map(float, value.split()))
            elif key in {"loc", "rot"}:
                raise ValueError(f"Unsupported transform in AC3D object {name}")
            elif key == "data":
                if int(value):
                    next(lines)
            elif key == "numvert":
                for _ in range(int(value)):
                    x, y, z = map(float, next(lines).split())
                    vertices.append((-z - origin[0], y - origin[1], -x - origin[2]))
            elif key == "numsurf":
                for _ in range(int(value)):
                    flags = int(next(lines).split()[1], 16)
                    material = int(next(lines).split()[1])
                    count = int(next(lines).split()[1])
                    polygon = []
                    for _ in range(count):
                        index, u, v = next(lines).split()
                        polygon.append((*vertices[int(index)], float(u) * repeat[0] + offset[0],
                                        float(v) * repeat[1] + offset[1]))
                    if hidden or flags & 0x0f or count < 3:
                        continue
                    mesh = parts[gear, glass, texture, material]
                    # Mirroring to Unity coordinates reverses the AC3D winding.
                    for i in range(1, count - 1):
                        mesh.extend((*polygon[0], *polygon[i + 1], *polygon[i]))
            elif key == "kids":
                for _ in range(int(value)):
                    if not next(lines).startswith("OBJECT "):
                        raise ValueError("Missing AC3D child object")
                    read_object(gear, glass, hidden)
                return
        raise ValueError("Unexpected end of AC3D object")

    for line in lines:
        if line.startswith("MATERIAL "):
            rgb = line.split(" rgb ", 1)[1].split()[:3]
            materials.append([float(channel) for channel in rgb])
        elif line == "OBJECT world":
            read_object()
            break
    if not parts or (require_gear and not any(key[0] for key in parts)):
        raise ValueError("AC3D model is missing its airframe or landing gear")
    return [dict(gear=gear, glass=glass, texture=texture, color=materials[material], vertices=vertices)
            for (gear, glass, texture, material), vertices in parts.items()]


def mig29_nozzles(package, origin):
    directory = "Mig-29/Models/"
    source = read_ac3d(package.read(directory + "mesh_nozzleseg.ac"), (0, 0, 0), require_gear=False)
    placement = ET.fromstring(package.read(directory + "Mig-29_Nozzles.xml"))
    result = [dict(part, vertices=[]) for part in source]
    for offsets in placement.findall("./model/offsets"):
        angle = math.radians(float(offsets.findtext("roll-deg", "0")))
        sine, cosine = math.sin(angle), math.cos(angle)
        dx = float(offsets.findtext("y-m")) - origin[0]
        dy = float(offsets.findtext("z-m")) - origin[1]
        dz = -float(offsets.findtext("x-m")) - origin[2]
        for part, target in zip(source, result):
            points = part["vertices"]
            for index in range(0, len(points), 5):
                x, y, z, u, v = points[index:index + 5]
                target["vertices"].extend((dx + x * cosine - y * sine, dy + x * sine + y * cosine, dz + z, u, v))
    return result


def stage_visual(archive, member, origin, target, notices, extra_meshes=None):
    target.mkdir(parents=True, exist_ok=True)
    with ZipFile(archive) as package:
        meshes = read_ac3d(package.read(member), origin)
        if extra_meshes:
            meshes.extend(extra_meshes(package, origin))
        for index, name in enumerate(sorted({mesh["texture"] for mesh in meshes if mesh["texture"]})):
            # Use the selected model's textures only; unrelated content stays in the archive.
            source = PurePosixPath(member).parent / name
            filename = f"skin-{index}.png"
            with Image.open(BytesIO(package.read(str(source)))) as image:
                image.convert("RGBA").save(target / filename)
            for mesh in meshes:
                if mesh["texture"] == name:
                    mesh["texture"] = filename
        for notice in notices:
            name = PurePosixPath(notice).name
            (target / name).write_bytes(package.read(notice))
    (target / "mesh.json").write_text(json.dumps({"meshes": meshes}, separators=(",", ":")), encoding="utf-8")


def stage_f16(upstream, data_root):
    root = ET.parse(upstream / "aircraft/f16/f16.xml").getroot()
    for system in root.findall("system"):
        # Pushback and arresting gear aren't part of the free-flight prototype.
        root.remove(system)
    root.set("name", "FlightLab F-16A")
    for engine in root.findall("./propulsion/engine[@file='F100-PW-229']"):
        engine.set("file", "flightlab-f100")
    pitch = root.find("./flight_control/channel[@name='Pitch']")
    schedule = pitch.find("./scheduled_gain[@name='fcs/elevator-scheduler']")

    # Retain AoA limiting when increasing alpha, but don't suppress the recovery input.
    recovery = ET.Element("fcs_function", name="fcs/flightlab-elevator-schedule-alpha")
    alpha = "aero/alpha-rad"
    elevator = "fcs/elevator-cmd-limiter"
    expression(ET.SubElement(recovery, "function"), ("ifthen", ("gt", ("product", alpha, elevator), 0), 0, alpha))
    pitch.insert(list(pitch).index(schedule), recovery)
    schedule.find("./table/independentVar").text = "fcs/flightlab-elevator-schedule-alpha"
    target = data_root / "aircraft/flightlab-f16/flightlab-f16.xml"
    target.parent.mkdir(parents=True, exist_ok=True)
    ET.indent(root)
    ET.ElementTree(root).write(target, encoding="utf-8", xml_declaration=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("jsbsim_source", type=Path)
    parser.add_argument("flightgear_archives", type=Path)
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[2]
    visuals = project / "Assets/FlightLab/Local/FlightGear"
    data_root = project / "Assets/StreamingAssets/JSBSim"
    stage_visual(args.flightgear_archives / "f16.zip", "f16/Models/f16.ac", (0, -0.20, 0), visuals / "F16",
                 ("f16/LICENSE", "f16/copyright.txt"))
    stage_visual(args.flightgear_archives / "Mig-29.zip", "Mig-29/Models/Mig-29.ac", (0, 0, -9), visuals / "MiG29",
                 ("Mig-29/COPYING.txt", "Mig-29/README.txt"), mig29_nozzles)
    for case in ("F100-PW-229", "direct"):
        engine_path = data_root / f"engine/{case}.xml"
        engine_path.parent.mkdir(parents=True, exist_ok=True)
        copy2(args.jsbsim_source / f"engine/{case}.xml", engine_path)
    stage_turbine(args.jsbsim_source / "engine/F100-PW-229.xml", data_root / "engine/flightlab-f100.xml", "FlightLab F100")
    stage_f16(args.jsbsim_source, data_root)
    stage_mig29(args.jsbsim_source, data_root)
    print("F-16 and MiG-29 local visuals and separate JSBSim profiles staged.")


if __name__ == "__main__":
    main()
