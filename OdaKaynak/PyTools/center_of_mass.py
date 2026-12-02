#!/usr/bin/env python3
"""
Universal script for Shell center of mass (centroid) calculation from VSFX data

Assumes uniform density solid. Uses the divergence theorem: for each triangle,
compute the signed volume of the tetrahedron formed with the origin and
accumulate weighted centroids.

JSON with Shell data as input:
- vertices: vertices coordinates (supports two formats: lines "x, y, z" or arrays [x, y, z])
- facelist: flat facet list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]
  OR
- faces: list of facets [[v1, v2, v3, v4], [v5, v6, v7], ...]

How to use:
    python center_of_mass.py input.json
    python center_of_mass.py --stdin < input.json
    echo '{"vertices": [...], "facelist": [...]}' | python center_of_mass.py --stdin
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


def tetrahedron_volume_and_centroid(v0, v1, v2):
    """
    Signed volume and centroid contribution of tetrahedron (origin, v0, v1, v2).

    Signed volume = det([v0, v1, v2]) / 6.
    Centroid of tetrahedron = (v0 + v1 + v2) / 4  (origin is the 4th vertex at 0,0,0).
    """
    vol = (
        v0[0] * (v1[1] * v2[2] - v2[1] * v1[2])
        - v1[0] * (v0[1] * v2[2] - v2[1] * v0[2])
        + v2[0] * (v0[1] * v1[2] - v1[1] * v0[2])
    ) / 6.0

    cx = (v0[0] + v1[0] + v2[0]) / 4.0
    cy = (v0[1] + v1[1] + v2[1]) / 4.0
    cz = (v0[2] + v1[2] + v2[2]) / 4.0

    return vol, cx, cy, cz


def calculate_center_of_mass(vertices_data, faces_data):
    """
    Center of mass of a closed triangulated surface (uniform density solid).

    CoM = sum(vol_i * centroid_i) / sum(vol_i)
    where vol_i is the signed volume of tetrahedron (origin, tri_vertices).
    Polygon faces are fan-triangulated from the first vertex.

    Args:
        vertices_data: vertices (strings or arrays)
        faces_data: faces (flat list or list of lists)

    Returns:
        tuple: (volume, (cx, cy, cz), num_vertices, num_faces)
    """
    vertices = [parse_vertex(v) for v in vertices_data]
    faces = parse_faces(faces_data)

    total_vol = 0.0
    weighted_x = 0.0
    weighted_y = 0.0
    weighted_z = 0.0

    for face in faces:
        if len(face) < 3:
            continue

        v0 = vertices[face[0]]
        for j in range(1, len(face) - 1):
            v1 = vertices[face[j]]
            v2 = vertices[face[j + 1]]

            vol, cx, cy, cz = tetrahedron_volume_and_centroid(v0, v1, v2)
            total_vol += vol
            weighted_x += vol * cx
            weighted_y += vol * cy
            weighted_z += vol * cz

    if abs(total_vol) < 1e-15:
        return 0.0, (0.0, 0.0, 0.0), len(vertices), len(faces)

    com = (
        weighted_x / total_vol,
        weighted_y / total_vol,
        weighted_z / total_vol,
    )
    return total_vol, com, len(vertices), len(faces)


def format_volume(volume_mm3):
    """Format volume in multiple units."""
    return {
        "mm3": volume_mm3,
        "cm3": volume_mm3 / 1000.0,
        "m3": volume_mm3 / 1e9,
        "liters": volume_mm3 / 1e6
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

    volume, (cx, cy, cz), num_vertices, num_faces = calculate_center_of_mass(
        vertices, faces
    )

    abs_volume = abs(volume)

    result = {
        "center_of_mass": {
            "x": cx,
            "y": cy,
            "z": cz
        },
        "volume": format_volume(abs_volume),
        "num_vertices": num_vertices,
        "num_faces": num_faces
    }

    return result


def main():
    """Main function - processes command line arguments"""
    parser = argparse.ArgumentParser(
        description="Calculate center of mass of a Shell from VSFX geometry data",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""
Examples:
  # From file
  python center_of_mass.py input.json

  # From stdin
  echo '{"vertices": [...], "facelist": [...]}' | python center_of_mass.py --stdin

  # Pretty output
  python center_of_mass.py input.json --pretty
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
        help="Output only the CoM coordinates (for scripting)"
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
            com = result["center_of_mass"]
            print(f"{com['x']}, {com['y']}, {com['z']}")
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
