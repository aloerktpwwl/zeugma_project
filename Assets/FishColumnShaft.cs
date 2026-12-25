using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class FishColumnShaft : IDisposable
{
    const float LowerSeam = .487f;
    const float UpperSeam = .555f;
    readonly MeshFilter sourceFilter;
    readonly Mesh original, courtyardMesh, fixedMesh, movingMesh;
    readonly Transform centerSection;

    FishColumnShaft(MeshFilter sourceFilter, Mesh original, Mesh courtyardMesh,
        Mesh fixedMesh, Mesh movingMesh, Transform centerSection)
    {
        this.sourceFilter = sourceFilter;
        this.original = original;
        this.courtyardMesh = courtyardMesh;
        this.fixedMesh = fixedMesh;
        this.movingMesh = movingMesh;
        this.centerSection = centerSection;
    }

    internal static FishColumnShaft Create(MeshFilter filter, Material marble, int marbleSlot,
        Transform parent, Vector3 center)
    {
        var source = filter ? filter.sharedMesh : null;
        if (!source || !source.isReadable || !marble || marbleSlot < 0 || marbleSlot >= source.subMeshCount)
            return null;

        var positions = source.vertices;
        var normals = source.normals;
        var uvs = source.uv;
        if (normals.Length != positions.Length || uvs.Length != positions.Length) return null;
        var originalIndices = source.GetTriangles(marbleSlot);
        var retained = new List<int>(originalIndices.Length);
        var fixedPieces = new List<Vertex>();
        var middlePiece = new List<Vertex>();
        int shaftTriangles = 0;
        for (int i = 0; i < originalIndices.Length; i += 3)
        {
            int a = originalIndices[i], b = originalIndices[i+1], c = originalIndices[i+2];
            var pa = filter.transform.TransformPoint(positions[a]);
            var pb = filter.transform.TransformPoint(positions[b]);
            var pc = filter.transform.TransformPoint(positions[c]);
            if (!IsShaft(pa, center) || !IsShaft(pb, center) || !IsShaft(pc, center)
                || Mathf.Max(pa.y,pb.y,pc.y) - Mathf.Min(pa.y,pb.y,pc.y) < .20f)
            {
                retained.Add(a);
                retained.Add(b);
                retained.Add(c);
                continue;
            }

            shaftTriangles++;
            var triangle = new List<Vertex>
            {
                new(pa, filter.transform.TransformDirection(normals[a]), uvs[a]),
                new(pb, filter.transform.TransformDirection(normals[b]), uvs[b]),
                new(pc, filter.transform.TransformDirection(normals[c]), uvs[c])
            };
            Triangulate(Clip(triangle, LowerSeam, above: false), fixedPieces);
            Triangulate(Clip(triangle, UpperSeam, above: true), fixedPieces);
            Triangulate(Clip(Clip(triangle, LowerSeam, above: true), UpperSeam, above: false), middlePiece);
        }
        if ((shaftTriangles != 32 && shaftTriangles != 64) || middlePiece.Count == 0)
        {
            Debug.LogWarning("The fish puzzle column shaft did not match the expected geometry. Triangle count: " + shaftTriangles + "");
            return null;
        }

        var courtyardMesh = UnityEngine.Object.Instantiate(source);
        courtyardMesh.name = "Courtyard with movable column";
        courtyardMesh.SetTriangles(retained, marbleSlot, false);
        var frame = new GameObject("Fish column shaft").transform;
        frame.SetParent(parent, false);
        frame.position = center;
        var fixedMesh = CreateMesh(frame, center, fixedPieces, marble, "Fixed shaft");
        var moving = new GameObject("Sliding middle of column").transform;
        moving.SetParent(frame, false);
        var movingMesh = CreateMesh(moving, center, middlePiece, marble, "Original middle shaft");
        filter.sharedMesh = courtyardMesh;
        return new FishColumnShaft(filter, source, courtyardMesh, fixedMesh, movingMesh, moving);
    }

    static bool IsShaft(Vector3 point, Vector3 center) =>
        Mathf.Abs(point.x - center.x) < .052f && Mathf.Abs(point.z - center.z) < .052f &&
        point.y >= .4278f && point.y <= .7002f;

    readonly struct Vertex
    {
        internal readonly Vector3 position, normal;
        internal readonly Vector2 uv;
        internal Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            this.position = position;
            this.normal = normal;
            this.uv = uv;
        }
    }

    static List<Vertex> Clip(List<Vertex> input, float plane, bool above)
    {
        var output = new List<Vertex>(4);
        if (input.Count == 0) return output;
        Vertex previous = input[^1];
        bool previousInside = above ? previous.position.y >= plane : previous.position.y <= plane;
        foreach (Vertex current in input)
        {
            bool inside = above ? current.position.y >= plane : current.position.y <= plane;
            if (inside != previousInside)
            {
                float t = (plane - previous.position.y) / (current.position.y - previous.position.y);
                output.Add(new Vertex(Vector3.Lerp(previous.position,current.position,t),
                    Vector3.Lerp(previous.normal,current.normal,t).normalized, Vector2.Lerp(previous.uv,current.uv,t)));
            }
            if (inside) output.Add(current);
            previous = current;
            previousInside = inside;
        }
        return output;
    }

    static void Triangulate(List<Vertex> polygon, List<Vertex> triangles)
    {
        for (int i = 1; i+1 < polygon.Count; i++)
        {
            triangles.Add(polygon[0]);
            triangles.Add(polygon[i]);
            triangles.Add(polygon[i+1]);
        }
    }

    static Mesh CreateMesh(Transform owner, Vector3 center, List<Vertex> triangleVertices, Material material, string name)
    {
        var positions = new Vector3[triangleVertices.Count];
        var normals = new Vector3[triangleVertices.Count];
        var uvs = new Vector2[triangleVertices.Count];
        var indices = new int[triangleVertices.Count];
        for (int i = 0; i < triangleVertices.Count; i++)
        {
            Vertex vertex = triangleVertices[i];
            positions[i] = vertex.position - center;
            normals[i] = vertex.normal;
            uvs[i] = vertex.uv;
            indices[i] = i;
        }
        var mesh = new Mesh { name = name, vertices = positions, normals = normals, uv = uvs, triangles = indices };
        owner.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        owner.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return mesh;
    }

    internal void SetOpening(Vector3 intoRoom, float openness)
    {
        Vector3 sideways = Vector3.Cross(Vector3.up, intoRoom);
        centerSection.localPosition = (intoRoom * .0235f + sideways * .0465f) * openness;
    }

    public void Dispose()
    {
        if (sourceFilter && sourceFilter.sharedMesh == courtyardMesh) sourceFilter.sharedMesh = original;
        UnityEngine.Object.Destroy(courtyardMesh);
        UnityEngine.Object.Destroy(fixedMesh);
        UnityEngine.Object.Destroy(movingMesh);
    }
}