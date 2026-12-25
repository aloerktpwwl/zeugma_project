using System.Collections.Generic;
using UnityEngine;

internal sealed class ZeugmaMosaic : MonoBehaviour
{
    internal const int PieceCount = 8;
    internal const int CompleteMask = (1 << PieceCount) - 1;
    // The two eye sections are recovered at the river and at the fortress.
    static readonly int[] AtlasCells = { 0, 3, 4, 7, 5, 6, 1, 2 };
    static readonly Vector2[] Outline =
    {
        new(-.44f,-.50f), new(.40f,-.50f), new(.50f,-.39f), new(.50f,.39f),
        new(.43f,.50f), new(-.34f,.50f), new(-.50f,.38f), new(-.50f,-.39f)
    };
    static Texture2D portrait;
    Mesh ownedMesh;

    internal static Texture2D Portrait
    {
        get
        {
            if (!portrait) portrait = Resources.Load<Texture2D>("ZeugmaPortrait");
            return portrait;
        }
    }

    internal static Rect PieceUV(int index)
    {
        int cell = AtlasCells[index];
        return new Rect(cell % 4 * .25f, cell < 4 ? .5f : 0f, .25f, .5f);
    }

    internal static Rect PieceSlot(Rect board, int index)
    {
        int cell = AtlasCells[index];
        return new Rect(board.x + cell%4*board.width/4,board.y+cell/4*board.height/2,board.width/4,board.height/2);
    }

    internal static Material FaceMaterial()
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Portrait tesserae", mainTexture = Portrait };
        material.SetFloat("_Smoothness", .21f);
        return material;
    }

    internal static void DrawPiece(Rect rect, int index)
    {
        if (Portrait) GUI.DrawTextureWithTexCoords(rect, Portrait, PieceUV(index));
    }

    internal static Transform MakePiece(Transform parent, string name, Vector3 position, Vector3 size,
        int index, Material surface, Material stone)
    {
        var piece = new GameObject(name);
        piece.transform.SetParent(parent,false);
        piece.transform.localPosition = position;
        var owner = piece.AddComponent<ZeugmaMosaic>();
        owner.ownedMesh = BuildSlab(size,index);
        piece.AddComponent<MeshFilter>().sharedMesh = owner.ownedMesh;
        piece.AddComponent<MeshRenderer>().sharedMaterials = new[] { surface, stone };
        return piece.transform;
    }

    static Mesh BuildSlab(Vector3 size,int index)
    {
        var uvRect = PieceUV(index);
        var points = new List<Vector3>();
        var uvs = new List<Vector2>();
        var top = new List<int>();
        var shell = new List<int>();
        var rim = new Vector2[Outline.Length];
        for (int i=0;i<rim.Length;i++)
        {
            rim[i] = Outline[i];
            float chip = ((index*17+i*7)%11-5)*.004f;
            if (Mathf.Abs(rim[i].x)<.49f) rim[i].x += chip;
            if (Mathf.Abs(rim[i].y)<.49f) rim[i].y -= chip;
            Add(rim[i],1f,size,uvRect,points,uvs);
        }
        for (int i=1;i+1<rim.Length;i++)
        {
            top.Add(0); top.Add(i+1); top.Add(i);
        }

        for (int i=0;i<rim.Length;i++)
        {
            Vector2 a = rim[i], b = rim[(i+1)%rim.Length];
            int start = points.Count;
            Add(a,1f,size,uvRect,points,uvs);
            Add(b,1f,size,uvRect,points,uvs);
            Add(b*.95f,-1f,size,uvRect,points,uvs);
            Add(a*.95f,-1f,size,uvRect,points,uvs);
            shell.Add(start); shell.Add(start+1); shell.Add(start+2);
            shell.Add(start); shell.Add(start+2); shell.Add(start+3);
        }

        int underside = points.Count;
        for (int i=0;i<rim.Length;i++) Add(rim[i]*.95f,-1f,size,uvRect,points,uvs);
        for (int i=1;i+1<rim.Length;i++)
        {
            shell.Add(underside); shell.Add(underside+i); shell.Add(underside+i+1);
        }
        var mesh = new Mesh { name="Chipped mosaic slab", subMeshCount=2 };
        mesh.SetVertices(points);
        mesh.SetUVs(0,uvs);
        mesh.SetTriangles(top,0);
        mesh.SetTriangles(shell,1);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        return mesh;
    }

    static void Add(Vector2 point,float side,Vector3 size,Rect atlas,List<Vector3> points,List<Vector2> uvs)
    {
        points.Add(new Vector3(point.x*size.x, side*size.y*.5f, point.y*size.z));
        uvs.Add(new Vector2(atlas.x+(point.x+.5f)*atlas.width, atlas.y+(point.y+.5f)*atlas.height));
    }

    void OnDestroy()
    {
        if (ownedMesh) Destroy(ownedMesh);
    }
}
