#!/usr/bin/env python3
"""
Mass calculation from volume and material density.

Accepts volume in the output format of shell_volume.py or as a plain number,
and density as a JSON field or via --density argument.

Input JSON formats supported:
  1. shell_volume.py output:
       {"volume": {"mm3": 22956.56, "cm3": 22.96, ...}, ...}
  2. Plain volume object:
       {"volume_mm3": 22956.56, "density": 7.85}
  3. Plain volume in cm3:
       {"volume_cm3": 22.96, "density": 7.85}

Density units: g/cm3.
If density is not provided in JSON it must be supplied via --density.

How to use:
    python mass.py input.json --density 7.85
    python mass.py input.json                  # density must be in JSON
    python mass.py --stdin --density 2.5 < input.json
    echo '{"volume_mm3": 22956.56}' | python mass.py --stdin --density 1.2
"""

import json
import sys
import argparse


def parse_args():
    parser = argparse.ArgumentParser(description="Mass calculation from volume and density")
    parser.add_argument(
        "input",
        nargs="?",
        help="Path to input JSON file (shell_volume.py output or plain volume JSON)"
    )
    parser.add_argument(
        "--stdin",
        action="store_true",
        help="Read input JSON from stdin instead of a file"
    )
    parser.add_argument(
        "--density",
        type=float,
        default=None,
        metavar="G_PER_CM3",
        help="Material density in g/cm3 (overrides density in JSON)"
    )
    parser.add_argument(
        "--density-unit",
        choices=["g/cm3", "kg/m3"],
        default="g/cm3",
        help="Unit of the --density value (default: g/cm3)"
    )
    return parser.parse_args()


def load_input(args):
    if args.stdin:
        return json.loads(sys.stdin.buffer.read().decode("utf-8-sig"))
    if args.input:
        with open(args.input, "r", encoding="utf-8-sig") as f:
            return json.load(f)
    print(json.dumps({"error": "No input provided. Use a file path or --stdin."}))
    sys.exit(1)


def extract_volume_cm3(data):
    """
    Extract volume in cm3 from various input formats.
    Supported:
      - data["volume"]["cm3"]   (shell_volume.py output)
      - data["volume"]["mm3"]
      - data["volume_cm3"]
      - data["volume_mm3"]
    """
    v = data.get("volume")
    if isinstance(v, dict):
        if "cm3" in v:
            return float(v["cm3"])
        if "mm3" in v:
            return float(v["mm3"]) / 1000.0
    if "volume_cm3" in data:
        return float(data["volume_cm3"])
    if "volume_mm3" in data:
        return float(data["volume_mm3"]) / 1000.0
    return None


def main():
    args = parse_args()
    data = load_input(args)

    # --- Resolve volume ---
    volume_cm3 = extract_volume_cm3(data)
    if volume_cm3 is None:
        print(json.dumps({"error": "Cannot find volume in input. Expected 'volume.cm3', 'volume.mm3', 'volume_cm3', or 'volume_mm3'."}))
        sys.exit(1)

    # --- Resolve density ---
    density_g_cm3 = args.density
    if density_g_cm3 is not None:
        if args.density_unit == "kg/m3":
            density_g_cm3 = density_g_cm3 / 1000.0
    else:
        d = data.get("density")
        if d is None:
            print(json.dumps({"error": "Density not provided. Use --density <g/cm3> or add 'density' field to input JSON."}))
            sys.exit(1)
        density_g_cm3 = float(d)

    # --- Calculate ---
    mass_g  = volume_cm3 * density_g_cm3
    mass_kg = mass_g / 1000.0

    result = {
        "mass": {
            "g":  round(mass_g,  6),
            "kg": round(mass_kg, 9)
        },
        "volume": {
            "mm3": round(volume_cm3 * 1000.0, 6),
            "cm3": round(volume_cm3,          6),
            "m3":  round(volume_cm3 * 1e-6,  12)
        },
        "density": {
            "g_cm3": round(density_g_cm3,          4),
            "kg_m3": round(density_g_cm3 * 1000.0, 2)
        }
    }

    print(json.dumps(result))


if __name__ == "__main__":
    main()
