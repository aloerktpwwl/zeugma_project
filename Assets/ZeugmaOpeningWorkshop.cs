using UnityEngine;

internal sealed class ZeugmaOpeningWorkshop : MonoBehaviour
{
    Material wood, brass, paper, flameMaterial, faceMaterial, stone;
    Transform flame, letter, chestLid, doorLeaf;
    Light lamp;
    Vector3 stillDoor;
    Vector3 eyeFocus, chestFocus, lampFocus;

    internal static ZeugmaOpeningWorkshop Create(PoseidonHouse room)
    {
        var set = new GameObject("Opening memory in the workshop");
        set.transform.SetParent(room.transform,false);
        var workshop=set.AddComponent<ZeugmaOpeningWorkshop>();
        workshop.Build();
        return workshop;
    }

    void Build()
    {
        wood=MaterialFor(new Color(.24f,.102f,.040f));
        brass=MaterialFor(new Color(.52f,.30f,.115f));
        paper=MaterialFor(new Color(.83f,.67f,.40f));
        stone=MaterialFor(new Color(.24f,.17f,.10f));
        faceMaterial=ZeugmaMosaic.FaceMaterial();
        flameMaterial=MaterialFor(new Color(1f,.48f,.105f));
        flameMaterial.EnableKeyword("_EMISSION");
        flameMaterial.SetColor("_EmissionColor",new Color(1.7f,.68f,.14f));
        Box(transform,"Work board",new Vector3(.68f,.091f,.189f),new Vector3(.232f,.012f,.161f),wood);
        Box(transform,"Stone tray",new Vector3(.68f,.100f,.189f),new Vector3(.089f,.006f,.126f),stone);
        var eyeShard=ZeugmaMosaic.MakePiece(transform,"The portrait's missing eye",new Vector3(.68f,.108f,.189f),
            new Vector3(.056f,.013f,.104f),6,faceMaterial,stone);
        eyeShard.localRotation=Quaternion.Euler(0,12f,0);
        eyeFocus=transform.TransformPoint(new Vector3(.68f,.108f,.189f));

        var chest=new GameObject("Inheritance chest in the opening").transform;
        chest.SetParent(transform,false);
        chest.localPosition=new Vector3(.523f,PoseidonHouse.FloorLift,.207f);
        chest.localRotation=Quaternion.Euler(0,90f,0);
        Box(chest,"Chest base",Vector3.up*.009f,new Vector3(.095f,.017f,.057f),wood);
        foreach (float side in new[] { -1f,1f })
        {
            Box(chest,"Chest side",new Vector3(side*.043f,.030f,0),new Vector3(.009f,.043f,.057f),wood);
            Box(chest,"Chest wall",new Vector3(0,.03f,side*.026f),new Vector3(.089f,.043f,.008f),wood);
        }
        chestLid=new GameObject("Chest hinge").transform;
        chestLid.SetParent(chest,false);
        chestLid.localPosition=new Vector3(0,.052f,.029f);
        Box(chestLid,"Walnut lid",new Vector3(0,.006f,-.029f),new Vector3(.099f,.013f,.060f),wood);
        foreach (float x in new[] { -.032f,.032f })
            Box(chestLid,"Brass strap",new Vector3(x,.014f,-.029f),new Vector3(.007f,.004f,.061f),brass);
        letter=Box(chest,"Sealed letter",new Vector3(0,.085f,-.088f),new Vector3(.037f,.004f,.028f),paper);
        chestFocus=chest.TransformPoint(new Vector3(0,.034f,0));

        flame=GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        flame.name="Oil lamp flame";
        flame.SetParent(transform,false);
        flame.localPosition=new Vector3(.847f,.157f,.270f);
        flame.GetComponent<Renderer>().sharedMaterial=flameMaterial;
        Destroy(flame.GetComponent<Collider>());
        lamp=flame.gameObject.AddComponent<Light>();
        lamp.type=LightType.Point;
        lamp.color=new Color(1f,.64f,.34f);
        lamp.range=.57f;
        lamp.intensity=.26f;
        lamp.shadows=LightShadows.None;
        lampFocus=flame.position;
        doorLeaf=transform.parent.Find("Door hinge/Door leaf");
        if (doorLeaf) stillDoor=doorLeaf.localPosition;
    }

    internal void SetView(Camera camera,float elapsed)
    {
        float dying = 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(10.85f,12.1f,elapsed));
        float tremble = .96f+.043f*Mathf.Sin(elapsed*19f)+.031f*Mathf.Sin(elapsed*29f);
        flame.localScale=new Vector3(.006f,.017f,.006f)*dying*tremble;
        float exposure=Mathf.Lerp(.17f,.047f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(8.3f,9.6f,elapsed)));
        lamp.intensity=exposure*dying*tremble;
        float filling=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(4.7f,7.15f,elapsed));
        letter.localPosition=Vector3.Lerp(new Vector3(0,.085f,-.088f),new Vector3(0,.023f,-.004f),filling);
        chestLid.localRotation=Quaternion.Euler(76f*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(7.2f,8.25f,elapsed))),0,0);
        float knock=elapsed>8.3f && elapsed<9.25f ? Mathf.Abs(Mathf.Sin((elapsed-8.3f)*16f))*.003f : 0;
        if (doorLeaf) doorLeaf.localPosition=stillDoor+Vector3.forward*knock;

        Vector3 position, focus;
        if (elapsed<4.5f)
        {
            float t=Mathf.Clamp01(elapsed/4.5f);
            position=transform.TransformPoint(Vector3.Lerp(new Vector3(.605f,.241f,.112f),new Vector3(.635f,.215f,.119f),t));
            focus=eyeFocus;
        }
        else if (elapsed<8.3f)
        {
            position=transform.TransformPoint(new Vector3(.433f,.223f,.143f));
            focus=chestFocus+Vector3.up*.021f;
        }
        else if (elapsed<9.6f)
        {
            position=transform.TransformPoint(new Vector3(.183f,.200f,.197f));
            focus=transform.TransformPoint(new Vector3(.036f,.133f,.016f));
            position += transform.right*knock*.5f;
        }
        else
        {
            position=transform.TransformPoint(new Vector3(.740f,.205f,.180f));
            focus=lampFocus;
        }
        camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(focus-position,Vector3.up));
    }

    internal void End()
    {
        if (doorLeaf) doorLeaf.localPosition=stillDoor;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    static Material MaterialFor(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) {color=color};
        material.SetFloat("_Smoothness",.13f);
        return material;
    }

    static Transform Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
    {
        var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name=name;
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition=position;
        obj.transform.localScale=size;
        obj.GetComponent<Renderer>().sharedMaterial=material;
        Destroy(obj.GetComponent<Collider>());
        return obj.transform;
    }

    void OnDestroy()
    {
        foreach (var material in new[] { wood, brass, paper, flameMaterial, faceMaterial, stone })
            if (material) Destroy(material);
    }
}
