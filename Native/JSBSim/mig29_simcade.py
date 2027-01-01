"""Generate the original, gameplay-only JSBSim profile for the MiG-29 visual."""

import xml.etree.ElementTree as ET

from install_local import stage_turbine


def write(root, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    ET.indent(root)
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def fields(parent, **values):
    for key, value in values.items():
        ET.SubElement(parent, key).text = str(value)


def location(parent, x, y=0, z=0, name=None):
    attributes = {"unit": "M"}
    if name:
        attributes["name"] = name
    fields(ET.SubElement(parent, "location", attributes), x=x, y=y, z=z)


def expression(parent, value):
    if isinstance(value, tuple):
        node = ET.SubElement(parent, value[0])
        for operand in value[1:]:
            expression(node, operand)
    elif isinstance(value, str):
        fields(parent, property=value)
    else:
        fields(parent, value=value)


def stage_mig29(upstream, data_root):
    # A generic twin-jet response for the game. This is not an RD-33 engine deck.
    stage_turbine(upstream / "engine/F100-PW-229.xml", data_root / "engine/flightlab-twin-jet.xml",
                  "FlightLab twin-jet turbine", thrust=(11200, 17500))

    aircraft = ET.Element("fdm_config", name="FlightLab MiG-29 simcade", version="2.0", release="ALPHA")
    fields(ET.SubElement(aircraft, "fileheader"),
           description="Original game dynamics; not a reconstruction or validated aircraft model.")
    metrics = ET.SubElement(aircraft, "metrics")
    fields(metrics, wingarea=410, wingspan=37, chord=11)
    location(metrics, 0, name="AERORP")
    location(metrics, 0, name="VRP")
    location(metrics, -3.8, z=0.9, name="EYEPOINT")
    mass = ET.SubElement(aircraft, "mass_balance")
    fields(mass, ixx=18000, iyy=87000, izz=99000, emptywt=24600)
    location(mass, 0, name="CG")

    gear = ET.SubElement(aircraft, "ground_reactions")
    for name, x, y, spring, damper, turn, brake in (
            ("nose", -2.69, 0, 16000, 3000, 12, "NONE"),
            ("left", 0.85, -1.61, 25000, 5000, 0, "LEFT"),
            ("right", 0.85, 1.61, 25000, 5000, 0, "RIGHT")):
        contact = ET.SubElement(gear, "contact", type="BOGEY", name=name)
        location(contact, x, y, -1.91)
        fields(contact, static_friction=0.85, dynamic_friction=0.48, rolling_friction=0.018,
               spring_coeff=spring, damping_coeff=damper, max_steer=turn, brake_group=brake, retractable=1)

    propulsion = ET.SubElement(aircraft, "propulsion")
    for lateral in (-0.79, 0.79):
        engine = ET.SubElement(propulsion, "engine", file="flightlab-twin-jet")
        fields(engine, feed=0)
        thruster = ET.SubElement(engine, "thruster", file="direct")
        location(thruster, 4, lateral, 0)
        fields(ET.SubElement(thruster, "orient", unit="DEG"), pitch=0, roll=0, yaw=0)
    tank = ET.SubElement(propulsion, "tank", type="FUEL", number="0")
    location(tank, 0)
    fields(tank, capacity=5600, contents=3700)

    controls = ET.SubElement(aircraft, "flight_control", name="FlightLab simcade controls")
    channel = ET.SubElement(controls, "channel", name="Systems")
    fields(ET.SubElement(channel, "pure_gain", name="gear travel"),
           input="gear/gear-cmd-norm", gain=1, output="gear/gear-pos-norm")
    fields(ET.SubElement(channel, "lag_filter", name="speedbrake travel"),
           input="fcs/speedbrake-cmd-norm", c1=5, output="fcs/speedbrake-pos-norm")

    aero = ET.SubElement(aircraft, "aerodynamics")
    fields(ET.SubElement(aero, "alphalimits", unit="DEG"), min=-19, max=22)
    alpha = "aero/alpha-rad"
    beta = "aero/beta-rad"
    elevator = "fcs/elevator-cmd-norm"
    aileron = "fcs/aileron-cmd-norm"
    rudder = "fcs/rudder-cmd-norm"
    pitch_rate = ("product", "velocities/q-aero-rad_sec", "aero/ci2vel")
    roll_rate = ("product", "velocities/p-aero-rad_sec", "aero/bi2vel")
    yaw_rate = ("product", "velocities/r-aero-rad_sec", "aero/bi2vel")
    for axis, scale, terms in (
            ("LIFT", (), (("lift-curve", None), ("pitch-control", ("product", -0.11, elevator)))),
            ("DRAG", (), (("parasite", 0.028),
                          ("induced", ("product", 0.105, "aero/function/flightlab-lift", "aero/function/flightlab-lift")),
                          ("gear", ("product", 0.046, "gear/gear-pos-norm")),
                          ("speedbrake", ("product", 0.084, "fcs/speedbrake-pos-norm")),
                          ("wave", None))),
            ("SIDE", (), (("sideslip", ("product", -0.65, beta)),
                          ("rudder", ("product", 0.11, rudder)))),
            ("ROLL", ("metrics/bw-ft",), (("dihedral", ("product", -0.035, beta)),
                                          ("aileron", ("product", 0.075, aileron)),
                                          ("damping", ("product", -0.72, roll_rate)))),
            ("PITCH", ("metrics/cbarw-ft",), (("stability", ("sum", 0.04, ("product", -0.52, alpha))),
                                             ("elevator", ("product", -0.22, elevator)),
                                             ("damping", ("product", -30, pitch_rate)))),
            ("YAW", ("metrics/bw-ft",), (("stability", ("product", 0.15, beta)),
                                         ("rudder", ("product", -0.08, rudder)),
                                         # Remove the oscillation after yaw/roll input without locking heading.
                                         ("damping", ("product", -1.45, yaw_rate))))):
        forces = ET.SubElement(aero, "axis", name=axis)
        for name, value in terms:
            force = ET.SubElement(forces, "function", name=f"aero/flightlab/{axis.lower()}/{name}")
            product = ET.SubElement(force, "product")
            for item in ("aero/qbar-psf", "metrics/Sw-sqft", *scale):
                expression(product, item)
            if name == "lift-curve":
                expression(product, "aero/function/flightlab-lift")
            elif name == "wave":
                table(product, "velocities/mach", "0.0 0\n0.82 0\n1.05 0.055\n1.4 0.044\n2.0 0.06")
            else:
                expression(product, value)

    lift = ET.Element("function", name="aero/function/flightlab-lift")
    table(lift, alpha, "-1 -0.32\n-0.36 -0.92\n-0.15 -0.54\n0 0.15\n0.17 0.92\n0.33 1.58\n0.44 1.52\n0.67 0.90\n1 0.43")
    aero.insert(1, lift)
    write(aircraft, data_root / "aircraft/flightlab-mig29/flightlab-mig29.xml")


def table(parent, variable, values):
    fields(ET.SubElement(parent, "table"), independentVar=variable, tableData="\n" + values + "\n")
