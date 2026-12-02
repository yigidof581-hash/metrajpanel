#!/usr/bin/env python3
"""
Universal script for Shell volume calculation from VSFX data

JSON with Shell data as input:
- vertices: vertices coordinates (supports two formats: lines "x, y, z" or arrays [x, y, z])
- facelist: flat facet list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]
  OR
- faces: list of facets [[v1, v2, v3, v4], [v5, v6, v7], ...]

Uses divergence theorem for closed shell volume calculation.

How to use:
    python shell_volume.py input.json
    python shell_volume.py --stdin < input.json
    echo '{"vertices": [...], "facelist": [...]}' | python shell_volume.py --stdin
"""

import json
import math
import sys
import argparse


def vec_sub(a, b):
    """Vectors subtraction: a - b"""
    return [a[i] - b[i] for i in range(3)]


def vec_add(a, b):
    """Vectors addition: a + b"""
    return [a[i] + b[i] for i in range(3)]


def vec_scale(v, s):
    """Vector multiplication to scalar: v * s"""
    return [v[i] * s for i in range(3)]


def vec_cross(a, b):
    """Cross product: a × b"""
    return [
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0]
    ]


def vec_dot(a, b):
    """Scalar product: a · b"""
    return sum(a[i] * b[i] for i in range(3))


def vec_norm(v):
    """Vector length: ||v||"""
    return math.sqrt(sum(x * x for x in v))


def parse_vertex(vertex):
    """
    Parse vertex from different formats:
    - Line: "x, y, z"
    - Triplex: [x, y, z]

    Returns: [x, y, z] as list of float
    """
    if isinstance(vertex, str):
        # Format as string "x, y, z"
        coords = [float(x.strip()) for x in vertex.split(',')]
        return coords
    elif isinstance(vertex, (list, tuple)):
        # In array format [x, y, z]
        return [float(x) for x in vertex]
    else:
        raise ValueError(f"Unsupported vertex format: {type(vertex)}")


def parse_facelist_flat(facelist):
    """
    Parse flat list FaceList into the list of faces

    Args:
        facelist: flat list [num_verts, v1, v2, ..., num_verts, v1, v2, ...]

    Returns:
        List of faces, each face - list of vertice indices
    """
    faces = []
    i = 0
    while i < len(facelist):
        num_verts = int(facelist[i])
        i += 1
        if i + num_verts > len(facelist):
            raise ValueError(f"Invalid facelist: not enough vertices for face")
        face_indices = [int(facelist[i + j]) for j in range(num_verts)]
        faces.append(face_indices)
        i += num_verts
    return faces


def parse_faces(faces_data):
    """
    Parce faces from different formats:
    - Flat list: [4, 0, 1, 2, 3, 3, 4, 5, 6, ...]
    - List of lists: [[0, 1, 2, 3], [4, 5, 6], ...]

    Returns:
        List of faces, every face - list of vertex indices
    """
    if not faces_data:
        raise ValueError("faces_data is empty")

    # Check format
    if isinstance(faces_data[0], (list, tuple)):
        # In format of faces list
        return [[int(v) for v in face] for face in faces_data]
    else:
        # Flat list - parse
        return parse_facelist_flat(faces_data)


def calculate_shell_volume(vertices_data, faces_data):
    """
    Calculates closed Shell volume by using divergence theorem.

    Base formula for the method:
    V = (1/3) * Σ (n · p) * A

    Where:
    - n - normal vector (normalized)
    - p - point on face (triangle center)
    - A - face area

    Args:
        vertices_data: vertices (strings or arrays)
        faces_data: faces (flat list or list of lists)

    Returns:
        float: Volume in cubic units (if input is in mm, result is in mm3)
    """
    # Parse vertices
    vertices = [parse_vertex(v) for v in vertices_data]

    # Parce faces
    faces = parse_faces(faces_data)

    # Calculate volume by using divergence theorem
    volume = 0.0

    for face in faces:
        if len(face) < 3:
            # Face must have at least three vertices
            continue

        # Triangulate polygon (starting from first vertex)
        v0 = vertices[face[0]]

        for i in range(1, len(face) - 1):
            v1 = vertices[face[i]]
            v2 = vertices[face[i + 1]]

            # Calculate triangle edges
            edge1 = vec_sub(v1, v0)
            edge2 = vec_sub(v2, v0)

            # Vector product gets normal (double square)
            normal = vec_cross(edge1, edge2)
            norm_length = vec_norm(normal)

            # Triangle volume = ||normal|| / 2
            area = 0.5 * norm_length

            if area > 1e-10:  # Avoid degenerative triangles
                # Normalized normal
                normal = vec_scale(normal, 1.0 / norm_length)

                # Triangle center
                center = vec_scale(vec_add(vec_add(v0, v1), v2), 1.0 / 3.0)

                # Triangle input into volume (after divergence theorem)
                # V = (1/3) * Σ (center · n) * area
                volume += vec_dot(center, normal) * area / 3.0

    # Return absolute value (if faces orientation is incorrect)
    return abs(volume)


def format_volume(volume_mm3):
    """
    Formatting output

    Args:
        volume_mm3: volume in mm3

    Returns:
        dict with different units
    """
    return {
        "mm3": volume_mm3,
        "cm3": volume_mm3 / 1000.0,
        "m3": volume_mm3 / 1e9,
        "liters": volume_mm3 / 1e6
    }


def process_shell_data(data):
    """
    Process Shell and returns result

    Args:
        data: dict with keys 'vertices' and ('facelist' or 'faces')

    Returns:
        dict with calculation results
    """
    # Extracting vertices
    if "vertices" not in data:
        raise ValueError("Missing 'vertices' in input data")
    vertices = data["vertices"]

    # Extracting facets (supports both formats)
    if "facelist" in data:
        faces = data["facelist"]
    elif "faces" in data:
        faces = data["faces"]
    else:
        raise ValueError("Missing 'facelist' or 'faces' in input data")

    # Volume calculation
    volume_mm3 = calculate_shell_volume(vertices, faces)

    # Formatting result
    result = {
        "volume": format_volume(volume_mm3),
        "num_vertices": len(vertices),
        "num_faces": len(parse_faces(faces)) if isinstance(faces, list) else 0
    }

    return result


def main():
    """Main function - processes command line arguments"""
    parser = argparse.ArgumentParser(
        description="Calculate volume of a Shell from VSFX geometry data",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog="""
Examples:
  # From file
  python shell_volume.py input.json

  # From stdin
  echo '{"vertices": [...], "facelist": [...]}' | python shell_volume.py --stdin

  # Pretty output
  python shell_volume.py input.json --pretty

  # Output specific unit
  python shell_volume.py input.json --unit m3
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
        choices=["mm3", "cm3", "m3", "liters"],
        help="Output only specific unit value"
    )
    parser.add_argument(
        "--quiet",
        action="store_true",
        help="Output only the volume value (for scripting)"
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
            # For scripts mode - value only
            if args.unit:
                print(result["volume"][args.unit])
            else:
                print(result["volume"]["m3"])
        elif args.unit:
            # Unit output
            print(f"{result['volume'][args.unit]:.6f}")
        else:
            # Full output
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
