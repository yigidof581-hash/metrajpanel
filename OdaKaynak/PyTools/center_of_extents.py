#!/usr/bin/env python3
"""
Universal script for Shell center of extents (bounding box center) calculation from VSFX data

Computes axis-aligned bounding box (AABB) of all vertices and returns its center point.

JSON with Shell data as input:
- vertices: vertices coordinates (supports two formats: lines "x, y, z" or arrays [x, y, z])
- facelist: flat facet list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]
  OR
- faces: list of facets [[v1, v2, v3, v4], [v5, v6, v7], ...]

How to use:
    python center_of_extents.py input.json
    python center_of_extents.py --stdin < input.json
    echo '{"vertices": [...], "facelist": [...]}' | python center_of_extents.py --stdin
"""

import json
import sys
import argparse


def parse_vertex(vertex):
    """
    Parse vertex from different formats:
    - String: "x, y, z"
    - Array: [x, y, z]

    Returns: [x, y, z] as list of float
    """
    if isinstance(vertex, str):
        coords = [float(x.strip()) for x in vertex.split(',')]
        return coords
    elif isinstance(vertex, (list, tuple)):
        return [float(x) for x in vertex]
    else:
        raise ValueError(f"Unsupported vertex format: {type(vertex)}")


def calculate_center_of_extents(vertices_data):
    """
    Center of extents (bounding box center) of a Shell mesh.

    Finds min/max for each axis across all vertices, returns midpoint.

    Args:
        vertices_data: vertices (strings or arrays)

    Returns:
        tuple: (center, extents_min, extents_max, extents_size, num_vertices)
    """
    vertices = [parse_vertex(v) for v in vertices_data]

    if not vertices:
        raise ValueError("No vertices provided")

    min_x = max_x = vertices[0][0]
    min_y = max_y = vertices[0][1]
    min_z = max_z = vertices[0][2]

    for v in vertices[1:]:
        if v[0] < min_x: min_x = v[0]
        if v[0] > max_x: max_x = v[0]
        if v[1] < min_y: min_y = v[1]
        if v[1] > max_y: max_y = v[1]
        if v[2] < min_z: min_z = v[2]
        if v[2] > max_z: max_z = v[2]

    center = (
        (min_x + max_x) / 2.0,
        (min_y + max_y) / 2.0,
        (min_z + max_z) / 2.0,
    )
    extents_min = (min_x, min_y, min_z)
    extents_max = (max_x, max_y, max_z)
    extents_size = (max_x - min_x, max_y - min_y, max_z - min_z)

    return center, extents_min, extents_max, extents_size, len(vertices)


def process_shell_data(data):
    """
    Process Shell and return result.

    Args:
        data: dict with keys 'vertices' and ('facelist' or 'faces')

    Returns:
        dict with calculation results
    """
    if "vertices" not in data:
        raise ValueError("Missing 'vertices' in input data")
    vertices = data["vertices"]

    center, ext_min, ext_max, ext_size, num_vertices = calculate_center_of_extents(vertices)

    result = {
        "center_of_extents": {
            "x": center[0],
            "y": center[1],
            "z": center[2]
        },
        "extents_min": {
            "x": ext_min[0],
            "y": ext_min[1],
            "z": ext_min[2]
        },
        "extents_max": {
            "x": ext_max[0],
            "y": ext_max[1],
            "z": ext_max[2]
        },
        "extents_size": {
            "x": ext_size[0],
            "y": ext_size[1],
            "z": ext_size[2]
        },
        "num_vertices": num_vertices
    }

    return result


def main():
    """Main function - processes command line arguments"""
    parser = argparse.ArgumentParser(
        description="Calculate center of extents (bounding box center) of a Shell from VSFX geometry data",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""
Examples:
  # From file
  python center_of_extents.py input.json

  # From stdin
  echo '{"vertices": [...], "facelist": [...]}' | python center_of_extents.py --stdin

  # Pretty output
  python center_of_extents.py input.json --pretty
        """
    )

    parser.add_argument(
        "input_file",
        nargs="?",
        help="JSON file with Shell data (or use --stdin)"
    )
    parser.add_argument(
        "--stdin",
        action="store_true",
        help="Read JSON from stdin instead of file"
    )
    parser.add_argument(
        "--pretty",
        action="store_true",
        help="Pretty-print JSON output"
    )
    parser.add_argument(
        "--quiet",
        action="store_true",
        help="Output only the center coordinates (for scripting)"
    )

    args = parser.parse_args()

    # Input data reading
    try:
        if args.stdin:
            data = json.loads(sys.stdin.buffer.read().decode('utf-8-sig'))
        elif args.input_file:
            with open(args.input_file, 'r', encoding='utf-8-sig') as f:
                data = json.load(f)
        else:
            parser.error("Either provide input_file or use --stdin")
            return 1
    except FileNotFoundError:
        print(f"Error: File '{args.input_file}' not found", file=sys.stderr)
        return 1
    except json.JSONDecodeError as e:
        print(f"Error: Invalid JSON - {e}", file=sys.stderr)
        return 1

    # Data processing
    try:
        result = process_shell_data(data)

        # Result output
        if args.quiet:
            c = result["center_of_extents"]
            print(f"{c['x']}, {c['y']}, {c['z']}")
        else:
            indent = 2 if args.pretty else None
            print(json.dumps(result, indent=indent, ensure_ascii=False))

        return 0

    except Exception as e:
        print(f"Error: {e}", file=sys.stderr)
        if "--debug" in sys.argv:
            import traceback
            traceback.print_exc()
        return 1


if __name__ == "__main__":
    sys.exit(main())
