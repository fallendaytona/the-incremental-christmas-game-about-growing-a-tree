using NUnit.Framework;
using UnityEngine;
using Snowstar;

public class ShapeTests
{
    [Test]
    public void SolidsAreClosedAndFaceOutwards()
    {
        Paint p = Paint.Snow();
        Quaternion q = Quaternion.Euler(20, 50, 70);
        Check(new MeshBuilder().Box(Vector3.one, new Vector3(1, 2, 3), p, 0.2f, q), 5.2f, 6);
        Check(new MeshBuilder().Box(Vector3.one, new Vector3(1, 2, 3), p, 0), 6, 6);
        Check(new MeshBuilder().Cylinder(Vector3.one, 1, 1, 2, p, 32, q), 5.7f, 6.3f);
        Check(new MeshBuilder().Ball(Vector3.one, new Vector3(1, 2, 1), p), 8.1f, 8.4f);
        Check(new MeshBuilder().Ball(Vector3.one, 1, p, 4, 0.05f), 3.9f, 4.5f);
        Check(new MeshBuilder().Tube(new[] { Vector3.zero, Vector3.up, new Vector3(1, 2, 0) }, 0.2f, 0.2f, p, 16), 0.28f, 0.36f);
        Check(new MeshBuilder().Cylinder(Vector3.zero, 0.004f, 0.004f, 0.002f, p, 32), 0, 1);
        Check(new MeshBuilder().Slab(Vector3.one, Models.Star5(1, 0.5f), 1, p, 0.1f, q), 1, 1.5f);
        Check(new MeshBuilder().Slab(Vector3.one, Models.Star5(1, 0.5f), 1, p), 1.4f, 1.5f);
    }

    static void Check(MeshBuilder m, float least, float most)
    {
        Mesh mesh = m.Build("Shape");
        Vector3[] v = mesh.vertices, n = mesh.normals;
        int[] t = mesh.triangles;
        float volume = 0;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], face = Vector3.Cross(b - a, c - a);
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6;
            if (face.magnitude > 1e-12f)
                for (int k = 0; k < 3; k++) Assert.Greater(Vector3.Dot(n[t[i + k]], face / face.magnitude), 0.1f, "normal and winding agree");
        }
        Assert.That(volume, Is.InRange(least, most));
    }
}
