using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

internal sealed class SkiffDeckHatch : IDisposable
{
    readonly MeshFilter hull;
    readonly Mesh original, cutDeck, lidMesh;
    internal Transform Hinge { get; }

    SkiffDeckHatch(MeshFilter hull, Mesh original, Mesh cutDeck, Mesh lidMesh, Transform hinge)
    {
        this.hull = hull;
        this.original = original;
        this.cutDeck = cutDeck;
        this.lidMesh = lidMesh;
        Hinge = hinge;
    }

    internal static SkiffDeckHatch Cut(Transform boat, Transform deck, Rect opening)
    {
        var filter = boat.GetComponent<MeshFilter>();
        var surface = boat.GetComponent<MeshRenderer>();
        Mesh source = filter.sharedMesh;
        if (!surface || !source || source.subMeshCount != 1) return null;
        var positions = source.vertices;
        var normals = source.normals;
        var uvs = source.uv;
        if (normals.Length != positions.Length || uvs.Length != positions.Length) return null;

        var outside = new MeshPieces();
        var door = new MeshPieces();
        Vector3 hingePosition = new Vector3(opening.center.x, 0f, opening.yMax);
        var indices = source.GetTriangles(0);
        for (int i = 0; i < indices.Length; i += 3)
        {
            var polygon = new List<Vertex>(3);
            for (int corner = 0; corner < 3; corner++)
            {
                int j = indices[i+corner];
                Vector3 local = deck.InverseTransformPoint(boat.TransformPoint(positions[j]));
                Vector3 normal = deck.InverseTransformDirection(boat.TransformDirection(normals[j]));
                polygon.Add(new Vertex(local,normal,uvs[j]));
            }
            // Cut the deck and its thin trim. The hull and bottom boards stay intact.
            if (polygon.Exists(v => v.Position.y < -.042f))
            {
                outside.AddPolygon(polygon);
                continue;
            }
            for (int edge=0;edge<4 && polygon.Count>=3;edge++)
            {
                outside.AddPolygon(Clip(polygon,opening,edge,inside:false));
                polygon = Clip(polygon,opening,edge,inside:true);
            }
            door.AddPolygon(polygon);
        }
        if (door.Count == 0) return null;

        Mesh cut = outside.ToMesh("Skiff with a recessed deck hatch",p=>boat.InverseTransformPoint(deck.TransformPoint(p)),
            n=>boat.InverseTransformDirection(deck.TransformDirection(n)));
        Mesh lid = door.ToMesh("Hatch cut from the original deck",p=>
        {
            var delta = p-hingePosition;
            delta.x *= .985f;
            delta.z = (delta.z+opening.height*.5f)*.985f-opening.height*.5f;
            return delta;
        },n=>n);

        var hinge = new GameObject("Concealed skiff deck hatch").transform;
        hinge.SetParent(deck,false);
        hinge.localPosition = hingePosition;
        hinge.gameObject.AddComponent<MeshFilter>().sharedMesh = lid;
        hinge.gameObject.AddComponent<MeshRenderer>().sharedMaterial = surface.sharedMaterial;
        filter.sharedMesh = cut;
        return new SkiffDeckHatch(filter,source,cut,lid,hinge);
    }

    readonly struct Vertex
    {
        internal readonly Vector3 Position, Normal;
        internal readonly Vector2 Uv;
        internal Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            Position=position;
            Normal=normal;
            Uv=uv;
        }
    }

    static float Side(Vector3 point,Rect opening,int edge) => edge switch
    {
        0=>point.x-opening.xMin,
        1=>opening.xMax-point.x,
        2=>point.z-opening.yMin,
        _=>opening.yMax-point.z
    };

    static List<Vertex> Clip(List<Vertex> polygon, Rect opening, int edge, bool inside)
    {
        var result = new List<Vertex>(polygon.Count+1);
        Vertex previous = polygon[^1];
        float sign = inside ? 1f : -1f;
        float last = Side(previous.Position,opening,edge)*sign;
        foreach (Vertex current in polygon)
        {
            float side = Side(current.Position,opening,edge)*sign;
            if ((last>=0f)!=(side>=0f))
            {
                float t = last/(last-side);
                result.Add(new Vertex(Vector3.Lerp(previous.Position,current.Position,t),
                    Vector3.Lerp(previous.Normal,current.Normal,t).normalized,Vector2.Lerp(previous.Uv,current.Uv,t)));
            }
            if (side>=0f) result.Add(current);
            previous=current;
            last=side;
        }
        return result;
    }

    sealed class MeshPieces
    {
        readonly List<Vertex> vertices = new();
        internal int Count => vertices.Count;

        internal void AddPolygon(List<Vertex> polygon)
        {
            for (int i=1;i+1<polygon.Count;i++)
            {
                Vector3 a=polygon[i].Position-polygon[0].Position;
                Vector3 b=polygon[i+1].Position-polygon[0].Position;
                if (Vector3.Cross(a,b).sqrMagnitude<1e-13f) continue;
                vertices.Add(polygon[0]);
                vertices.Add(polygon[i]);
                vertices.Add(polygon[i+1]);
            }
        }

        internal Mesh ToMesh(string name, Func<Vector3,Vector3> position, Func<Vector3,Vector3> normal)
        {
            var positions=new Vector3[Count];
            var normals=new Vector3[Count];
            var uv=new Vector2[Count];
            var indices=new int[Count];
            for (int i=0;i<Count;i++)
            {
                positions[i]=position(vertices[i].Position);
                normals[i]=normal(vertices[i].Normal);
                uv[i]=vertices[i].Uv;
                indices[i]=i;
            }
            var mesh = new Mesh {name=name,vertices=positions,normals=normals,uv=uv,triangles=indices};
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    public void Dispose()
    {
        if (hull && hull.sharedMesh==cutDeck) hull.sharedMesh=original;
        Object.Destroy(cutDeck);
        Object.Destroy(lidMesh);
    }
}
