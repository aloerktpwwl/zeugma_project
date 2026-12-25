using System;
using UnityEngine;

internal sealed class QuestInventoryView : IDisposable
{
    const float Width = 506f;
    const float Height = 355f;
    static readonly Color Brass = new(.72f, .54f, .31f);
    static readonly Color Text = new(.96f, .89f, .77f);
    static readonly Color Muted = new(.68f, .62f, .53f);

    GUIStyle title, label, detail;
    Texture2D lodestoneIcon;

    internal bool Draw(int ownedFragments, int fragmentCount, bool hasLodestone, bool equipped,
        out bool toggleLodestone)
    {
        toggleLodestone = false;
        title ??= Style(23, FontStyle.Bold);
        label ??= Style(12, FontStyle.Bold);
        detail ??= Style(12, FontStyle.Normal);
        lodestoneIcon ??= CreateLodestoneIcon();

        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.04f, .03f, .026f, .66f));
        float scale = Mathf.Min(1.15f, Mathf.Min((Screen.width - 24f) / Width, (Screen.height - 24f) / Height));
        if (scale <= 0f) return false;

        var previousMatrix = GUI.matrix;
        GUI.matrix = previousMatrix * Matrix4x4.TRS(
            new Vector3((Screen.width - Width * scale) * .5f, (Screen.height - Height * scale) * .5f, 0f),
            Quaternion.identity, new Vector3(scale, scale, 1f));

        Fill(new Rect(0, 0, Width, Height), new Color(.10f, .077f, .057f));
        Fill(new Rect(0, 0, Width, 3), Brass);
        Fill(new Rect(21, 60, Width - 42, 1), new Color(.35f, .27f, .19f));
        DrawLabel(new Rect(22, 15, 230, 33), "Inventory", title, Text);
        bool close = GUI.Button(new Rect(Width - 107, 19, 86, 27), "Close (I)");
        DrawLabel(new Rect(22, 68, 270, 23), $"Zeugma portrait   {fragmentCount}/8", label, Text);

        var portrait = new Rect(25,101,228,228);
        Fill(new Rect(21,97,236,236), new Color(.32f,.24f,.17f));
        Fill(portrait,new Color(.08f,.057f,.042f));
        for (int index=0;index<ZeugmaMosaic.PieceCount;index++)
        {
            bool owned=(ownedFragments & (1<<index))!=0;
            Rect slot=ZeugmaMosaic.PieceSlot(portrait,index);
            if(ownedFragments != ZeugmaMosaic.CompleteMask)
                slot=new Rect(slot.x+1,slot.y+1,slot.width-2,slot.height-2);
            if(owned) ZeugmaMosaic.DrawPiece(slot,index);
            else Fill(slot,new Color(.165f,.125f,.092f));
        }

        var stoneSlot = new Rect(275,101,210,168);
        Fill(stoneSlot, hasLodestone ? new Color(.16f, .19f, .133f) : new Color(.13f, .102f, .077f));
        if (hasLodestone) Fill(new Rect(stoneSlot.x,stoneSlot.y,2,stoneSlot.height),Brass);
        DrawTexture(new Rect(289,116,50,50),lodestoneIcon,
            hasLodestone ? new Color(.56f,.81f,.68f) : new Color(.40f,.35f,.29f,.48f));
        DrawLabel(new Rect(348,128,124,21),"Lodestone",label,Text);
        DrawLabel(new Rect(289,177,190,23),!hasLodestone ? "Not collected" :
            equipped ? "In your hand" : "Reacts when held near a fragment",detail,Muted);
        if (hasLodestone)
            toggleLodestone = GUI.Button(new Rect(289,222,181,29),equipped ? "Put away" : "Take out");

        GUI.matrix = previousMatrix;
        return close;
    }

    static GUIStyle Style(int size, FontStyle weight)
    {
        return new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = size,
            fontStyle = weight,
            padding = new RectOffset(),
            wordWrap = false,
            clipping = TextClipping.Clip
        };
    }

    static void DrawLabel(Rect area, string text, GUIStyle style, Color color)
    {
        Color previous = GUI.contentColor;
        GUI.contentColor = color;
        GUI.Label(area, text, style);
        GUI.contentColor = previous;
    }

    static void Fill(Rect area, Color color) => DrawTexture(area, Texture2D.whiteTexture, color);

    static void DrawTexture(Rect area, Texture2D texture, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(area, texture, ScaleMode.StretchToFill, true);
        GUI.color = previous;
    }

    static Texture2D CreateLodestoneIcon()
    {
        const int size = 40;
        var pixels = new Color32[size * size];

        void Face(byte shade, params Vector2[] outline)
        {
            var fill = new Color32(shade, shade, shade, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool inside = false;
                var point = new Vector2(x + .5f, y + .5f);
                for (int edge = 0, last = outline.Length - 1; edge < outline.Length; last = edge++)
                {
                    Vector2 a = outline[last];
                    Vector2 b = outline[edge];
                    if ((a.y > point.y) != (b.y > point.y) &&
                        point.x < a.x + (b.x - a.x) * (point.y - a.y) / (b.y - a.y))
                        inside = !inside;
                }
                if (inside) pixels[y * size + x] = fill;
            }
        }

        Face(69, new(4, 16), new(12, 31), new(20, 36), new(34, 29), new(37, 17), new(30, 7), new(15, 5));
        Face(179, new(4, 16), new(12, 31), new(20, 36), new(25, 25), new(17, 15));
        Face(120, new(20, 36), new(34, 29), new(37, 17), new(25, 25));
        Face(101, new(17, 15), new(25, 25), new(37, 17), new(30, 7));
        Face(218, new(12, 31), new(20, 36), new(19, 31), new(10, 25));
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    public void Dispose()
    {
        if (lodestoneIcon) UnityEngine.Object.Destroy(lodestoneIcon);
    }
}