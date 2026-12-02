#!/usr/bin/env python3
"""
Universal script for Shell surface area calculation from VSFX data

JSON with Shell data as input:
- vertices: vertices coordinates (supports two formats: lines "x, y, z" or arrays [x, y, z])
- facelist: flat facet list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]
  OR
- faces: list of facets [[v1, v2, v3, v4], [v5, v6, v7], ...]

Uses cross product for triangle area calculation.

How to use:
    python surface_area.py input.json
    python surface_area.py --stdin < input.json
    echo '{"vertices": [...], "facelist": [...]}' | python surface_area.py --stdin
"""

import json
import math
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


def parse_facelist_flat(facelist):
    """
    Parse flat FaceList into list of faces.

    Args:
        facelist: flat list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]

    Returns:
        List of faces, each face is a list of vertex indices
    """
    faces = []
    i = 0
    while i < len(facelist):
        num_verts = int(facelist[i])
        i += 1
        if i + num_verts > len(facelist):
            raise ValueError("Invalid facelist: not enough vertices for face")
        face_indices = [int(facelist[i + j]) for j in range(num_verts)]
        faces.append(face_indices)
        i += num_verts
    return faces


def parse_faces(faces_data):
    """
    Parse faces from different formats:
    - Flat list: [4, 0, 1, 2, 3, 3, 4, 5, 6, ...]
    - List of lists: [[0, 1, 2, 3], [4, 5, 6], ...]

    Returns:
        List of faces, every face is a list of vertex indices
    """
    if not faces_data:
        raise ValueError("faces_data is empty")

    if isinstance(faces_data[0], (list, tuple)):
        return [[int(v) for v in face] for face in faces_data]
    else:
        return parse_facelist_flat(faces_data)


def cross(a, b):
    """Cross product: a x b"""
    return [
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    ]


def magnitude(v):
    """Vector length: ||v||"""
    return math.sqrt(v[0] ** 2 + v[1] ** 2 + v[2] ** 2)


def triangle_area(v0, v1, v2):
    """Area of triangle via cross product of two edge vectors."""
    e1 = [v1[i] - v0[i] for i in range(3)]
    e2 = [v2[i] - v0[i] for i in range(3)]
    return 0.5 * magnitude(cross(e1, e2))


def polygon_area(vertices, face):
    """Area of a polygon face by fan triangulation from first vertex."""
    area = 0.0
    v0 = vertices[face[0]]
    for j in range(1, len(face) - 1):
        v1 = vertices[face[j]]
        v2 = vertices[face[j + 1]]
        area += triangle_area(v0, v1, v2)
    return area


def calculate_surface_area(vertices_data, faces_data):
    """
    Calculates total surface area of a Shell mesh.

    Args:
        vertices_data: vertices (strings or arrays)
        faces_data: faces (flat list or list of lists)

    Returns:
        float: Surface area in square units (if input is in mm, result is in mm2)
    """
    vertices = [parse_vertex(v) for v in vertices_data]
    faces = parse_faces(faces_data)

    total = 0.0
    for face in faces:
        if len(face) < 3:
            continue
        total += polygon_area(vertices, face)

    return total, len(vertices), len(faces)


def format_area(area_mm2):
    """Format surface area in multiple units."""
    return {
        "mm2": area_mm2,
        "cm2": area_mm2 / 100.0,
        "m2": area_mm2 / 1e6
    }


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

    if "facelist" in data:
        faces = data["facelist"]
    elif "faces" in data:
        faces = data["faces"]
    else:
        raise ValueError("Missing 'facelist' or 'faces' in input data")

    area_mm2, num_vertices, num_faces = calculate_surface_area(vertices, faces)

    result = {
        "surface_area": format_area(area_mm2),
        "num_vertices": num_vertices,
        "num_faces": num_faces
    }

    return result


def main():
    """Main function - processes command line arguments"""
    parser = argparse.ArgumentParser(
        description="Calculate surface area of a Shell from VSFX geometry data",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""
Examples:
  # From file
  python surface_area.py input.json

  # From stdin
  echo '{"vertices": [...], "facelist": [...]}' | python surface_area.py --stdin

  # Pretty output
  python surface_area.py input.json --pretty

  # Output specific unit
  python surface_area.py input.json --unit m2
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
        "--unit",
        choices=["mm2", "cm2", "m2"],
        help="Output only specific unit value"
    )
    parser.add_argument(
        "--quiet",
        action="store_true",
        help="Output only the area value (for scripting)"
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
            if args.unit:
                print(result["surface_area"][args.unit])
            else:
                print(result["surface_area"]["m2"])
        elif args.unit:
            print(f"{result['surface_area'][args.unit]:.6f}")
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
