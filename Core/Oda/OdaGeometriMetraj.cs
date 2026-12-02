using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.Oda
{
    /// <summary>3B nokta / vektör (mm).</summary>
    public struct Vec3
    {
        public double X, Y, Z;

        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);

        public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;

        public Vec3 Cross(Vec3 b) => new Vec3(
            Y * b.Z - Z * b.Y,
            Z * b.X - X * b.Z,
            X * b.Y - Y * b.X);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        public Vec3 Normalized()
        {
            double l = Length;
            return l > 0 ? new Vec3(X / l, Y / l, Z / l) : new Vec3(0, 0, 0);
        }

        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
    }

    /// <summary>
    /// ODA VSFX Shell mesh'i: köşe listesi + yüz listesi.
    /// Her yüz, köşe indekslerinden oluşan bir dizidir (poligon).
    /// </summary>
    public sealed class OdaMesh
    {
        public List<Vec3> Vertices { get; }
        public List<int[]> Faces { get; }

        public OdaMesh(List<Vec3> vertices, List<int[]> faces)
        {
            Vertices = vertices ?? throw new ArgumentNullException(nameof(vertices));
            Faces = faces ?? throw new ArgumentNullException(nameof(faces));
        }

        /// <summary>Düz facelist: [n, v1..vn, n, v1..vn, ...] → yüz listesi.</summary>
        public static OdaMesh FromFlatFacelist(List<Vec3> vertices, IReadOnlyList<int> flat)
        {
            if (flat == null) throw new ArgumentNullException(nameof(flat));
            var faces = new List<int[]>();
            int i = 0;
            while (i < flat.Count)
            {
                int n = flat[i++];
                if (n < 3 || i + n > flat.Count)
                    throw new ArgumentException("Geçersiz facelist: yüz köşe sayısı hatalı.");
                var f = new int[n];
                for (int j = 0; j < n; j++) f[j] = flat[i + j];
                faces.Add(f);
                i += n;
            }
            return new OdaMesh(vertices, faces);
        }

        /// <summary>Jagged yüz listesi: [[v1,v2,v3], ...] → OdaMesh.</summary>
        public static OdaMesh FromJagged(List<Vec3> vertices, IEnumerable<int[]> faces)
        {
            var list = new List<int[]>();
            if (faces != null)
            {
                foreach (var f in faces)
                {
                    if (f != null && f.Length >= 3) list.Add((int[])f.Clone());
                }
            }
            return new OdaMesh(vertices, list);
        }
    }

    public struct AreaUnits
    {
        public double Mm2, Cm2, M2;
    }

    public struct VolumeUnits
    {
        public double Mm3, Cm3, M3, Liters;
    }

    public struct MassUnits
    {
        public double Grams, Kilograms;
    }

    public struct CenterOfMassResult
    {
        public Vec3 Center;
        public double VolumeMm3;
        public int VertexCount;
        public int FaceCount;
    }

    public struct ExtentsResult
    {
        public Vec3 Center;
        public Vec3 Min;
        public Vec3 Max;
        public Vec3 Size;
        public int VertexCount;
    }

    /// <summary>
    /// ODA AI PyTools C# portu:
    /// surface_area.py, shell_volume.py, center_of_mass.py,
    /// center_of_extents.py, mass.py.
    /// Saf geometri; harici bağımlılık yok (AutoCAD/Newtonsoft gerekmez).
    /// Kaynak: Desktop\ODAToolkit\AI\AISRV\PyTools\*.py
    /// </summary>
    public static class OdaGeometriMetraj
    {
        public static AreaUnits ToAreaUnits(double mm2) => new AreaUnits
        {
            Mm2 = mm2,
            Cm2 = mm2 / 100.0,
            M2 = mm2 / 1e6
        };

        public static VolumeUnits ToVolumeUnits(double mm3) => new VolumeUnits
        {
            Mm3 = mm3,
            Cm3 = mm3 / 1000.0,
            M3 = mm3 / 1e9,
            Liters = mm3 / 1e6
        };

        public static MassUnits ToMassUnits(double grams) => new MassUnits
        {
            Grams = grams,
            Kilograms = grams / 1000.0
        };

        /// <summary>
        /// Yüzey alanı (mm²). Poligonlar fan ile üçgenlenir.
        /// surface_area.py portu.
        /// </summary>
        public static double SurfaceAreaMm2(OdaMesh mesh, out int vertexCount, out int faceCount)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            vertexCount = mesh.Vertices.Count;
            faceCount = mesh.Faces.Count;

            double total = 0.0;
            foreach (var face in mesh.Faces)
            {
                if (face.Length < 3) continue;
                Vec3 v0 = mesh.Vertices[face[0]];
                for (int j = 1; j < face.Length - 1; j++)
                {
                    Vec3 v1 = mesh.Vertices[face[j]];
                    Vec3 v2 = mesh.Vertices[face[j + 1]];
                    Vec3 e1 = v1 - v0;
                    Vec3 e2 = v2 - v0;
                    total += 0.5 * e1.Cross(e2).Length;
                }
            }
            return total;
        }

        public static AreaUnits SurfaceArea(OdaMesh mesh)
        {
            int vc, fc;
            return ToAreaUnits(SurfaceAreaMm2(mesh, out vc, out fc));
        }

        /// <summary>
        /// Kapalı shell hacmi (mm³) — diverjans teoremi.
        /// shell_volume.py portu; işaret yok sayılır.
        /// </summary>
        public static double ShellVolumeMm3(OdaMesh mesh)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));

            double volume = 0.0;
            foreach (var face in mesh.Faces)
            {
                if (face.Length < 3) continue;
                Vec3 v0 = mesh.Vertices[face[0]];
                for (int i = 1; i < face.Length - 1; i++)
                {
                    Vec3 v1 = mesh.Vertices[face[i]];
                    Vec3 v2 = mesh.Vertices[face[i + 1]];

                    Vec3 normal = (v1 - v0).Cross(v2 - v0);
                    double normLen = normal.Length;
                    double area = 0.5 * normLen;
                    if (area > 1e-10)
                    {
                        Vec3 n = normal * (1.0 / normLen);
                        Vec3 center = (v0 + v1 + v2) * (1.0 / 3.0);
                        volume += center.Dot(n) * area / 3.0;
                    }
                }
            }
            return Math.Abs(volume);
        }

        public static VolumeUnits ShellVolume(OdaMesh mesh) => ToVolumeUnits(ShellVolumeMm3(mesh));

        /// <summary>
        /// Kütle merkezi (düzgün yoğunluk) — tetrahedron ayrıştırması.
        /// center_of_mass.py portu.
        /// </summary>
        public static CenterOfMassResult CenterOfMass(OdaMesh mesh)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));

            double totalVol = 0.0, wx = 0.0, wy = 0.0, wz = 0.0;
            foreach (var face in mesh.Faces)
            {
                if (face.Length < 3) continue;
                Vec3 v0 = mesh.Vertices[face[0]];
                for (int j = 1; j < face.Length - 1; j++)
                {
                    Vec3 v1 = mesh.Vertices[face[j]];
                    Vec3 v2 = mesh.Vertices[face[j + 1]];

                    double vol = (
                        v0.X * (v1.Y * v2.Z - v2.Y * v1.Z)
                        - v1.X * (v0.Y * v2.Z - v2.Y * v0.Z)
                        + v2.X * (v0.Y * v1.Z - v1.Y * v0.Z)
                    ) / 6.0;

                    double cx = (v0.X + v1.X + v2.X) / 4.0;
                    double cy = (v0.Y + v1.Y + v2.Y) / 4.0;
                    double cz = (v0.Z + v1.Z + v2.Z) / 4.0;

                    totalVol += vol;
                    wx += vol * cx;
                    wy += vol * cy;
                    wz += vol * cz;
                }
            }

            Vec3 com = Math.Abs(totalVol) < 1e-15
                ? new Vec3(0, 0, 0)
                : new Vec3(wx / totalVol, wy / totalVol, wz / totalVol);

            return new CenterOfMassResult
            {
                Center = com,
                VolumeMm3 = Math.Abs(totalVol),
                VertexCount = mesh.Vertices.Count,
                FaceCount = mesh.Faces.Count
            };
        }

        /// <summary>
        /// Eksen hizalı sınır kutusu (AABB) merkezi + min/max/boyut.
        /// center_of_extents.py portu.
        /// </summary>
        public static ExtentsResult CenterOfExtents(IReadOnlyList<Vec3> vertices)
        {
            if (vertices == null || vertices.Count == 0)
                throw new ArgumentException("Köşe yok.");

            double minX = vertices[0].X, maxX = minX;
            double minY = vertices[0].Y, maxY = minY;
            double minZ = vertices[0].Z, maxZ = minZ;

            for (int i = 1; i < vertices.Count; i++)
            {
                Vec3 v = vertices[i];
                if (v.X < minX) minX = v.X;
                if (v.X > maxX) maxX = v.X;
                if (v.Y < minY) minY = v.Y;
                if (v.Y > maxY) maxY = v.Y;
                if (v.Z < minZ) minZ = v.Z;
                if (v.Z > maxZ) maxZ = v.Z;
            }

            return new ExtentsResult
            {
                Center = new Vec3((minX + maxX) / 2, (minY + maxY) / 2, (minZ + maxZ) / 2),
                Min = new Vec3(minX, minY, minZ),
                Max = new Vec3(maxX, maxY, maxZ),
                Size = new Vec3(maxX - minX, maxY - minY, maxZ - minZ),
                VertexCount = vertices.Count
            };
        }

        /// <summary>Hacim (cm³) + yoğunluk (g/cm³) → kütle. mass.py portu.</summary>
        public static MassUnits Mass(double volumeCm3, double densityGPerCm3)
        {
            if (densityGPerCm3 < 0) throw new ArgumentOutOfRangeException(nameof(densityGPerCm3));
            return ToMassUnits(volumeCm3 * densityGPerCm3);
        }
    }
}
