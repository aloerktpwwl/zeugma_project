using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PoseidonHouse : MonoBehaviour
{
    public static readonly Vector3 Doorway = new Vector3(-8.6406f, .4368f, -16.7600f);
    public static readonly Vector3 Forward = new Vector3(.0872f, 0, -.9962f).normalized;
    public static readonly Vector3 Right = Vector3.Cross(Vector3.up, Forward);
    public const float FloorLift = .048f;
    public const float ChairSeatHeight = .055f;
    public static readonly Vector3 Chest = Point(.523f, .207f, FloorLift);
    const float ChairDepth = .226f;
    public static readonly Vector3 Seat = Point(.40f, ChairDepth, FloorLift);
    internal static readonly Vector3 ChairAisle = Point(.40f,.134f,FloorLift);
    internal static readonly Vector3 LodestoneShelf = Point(.70f, .287f, .1325f);

    Transform player, hinge;
    Light workshopLamp;
    BoxCollider chairCollider;
    MapAndHorseController travel;
    Material wood, trim, fabric, brass;
    Material[] floorMaterials;
    static readonly Quaternion OpenDoorRotation = Quaternion.Euler(0,-96f,0);
    bool opening, closing, enteredDoor;
    public bool IsOpen { get; private set; }
    public bool BlocksMount => opening || closing || CanOpen;

    public bool CanOpen => !opening && !closing && !IsOpen && player && travel && travel.enabled
        && !travel.IsMapOpen && !travel.IsMounted
        && Mathf.Abs(Vector3.Dot(player.position - Doorway, Right)) < .15f
        && Mathf.Abs(Vector3.Dot(player.position - Doorway, Forward)) < .18f
        && Mathf.Abs(player.position.y - Doorway.y) < .09f;

    public bool PlayerEntered => IsOpen && player
        && Mathf.Abs(Vector3.Dot(player.position - Doorway, Right)) < .105f
        && Vector3.Dot(player.position - Doorway, Forward) > .115f
        && Vector3.Dot(player.position - Doorway, Forward) < .32f
        && Mathf.Abs(player.position.y - Doorway.y) < .07f;

    public static Vector3 Point(float side, float depth, float height = 0) =>
        Doorway + Right * side + Forward * depth + Vector3.up * height;

    internal void Build(Transform explorer, Transform city)
    {
        player = explorer;
        travel = explorer.GetComponent<MapAndHorseController>();
        transform.SetParent(city, true);
        transform.SetPositionAndRotation(Doorway, Quaternion.LookRotation(Forward));

        wood = MakeMaterial("Walnut", new Color(.24f, .105f, .042f));
        trim = MakeMaterial("Dark wood", new Color(.12f, .052f, .023f));
        fabric = MakeMaterial("Terracotta cloth", new Color(.48f, .095f, .045f));
        brass = MakeMaterial("Aged brass", new Color(.62f, .36f, .12f));

        hinge = new GameObject("Door hinge").transform;
        hinge.SetParent(transform, false);
        hinge.localPosition = new Vector3(-.10f, 0, .014f);
        Box(hinge, "Door leaf", new Vector3(.10f,.117f,0), new Vector3(.20f,.234f,.018f), wood, true);
        for (int i = 1; i < 5; i++)
            Box(hinge, "Plank seam", new Vector3(.04f*i,.117f,-.0095f), new Vector3(.002f,.227f,.001f), trim);
        foreach (float height in new[] { .053f, .182f })
            Box(hinge, "Door brace", new Vector3(.10f,height,-.013f), new Vector3(.196f,.018f,.008f), trim);
        foreach (float face in new[] { -.016f, .016f })
            Box(hinge, "Door handle", new Vector3(.172f,.111f,face), new Vector3(.018f,.013f,.012f), brass);

        foreach (float side in new[] { -.113f, .113f })
            Box(transform, "Door frame", new Vector3(side,.122f,-.008f), new Vector3(.019f,.244f,.026f), trim);
        Box(transform, "Lintel", new Vector3(0,.244f,-.008f), new Vector3(.245f,.019f,.026f), trim);

        BuildFloor();
        Box(transform, "Woven rug", new Vector3(.43f,FloorLift+.002f,.197f), new Vector3(.65f,.003f,.24f), fabric);
        foreach (float depth in new[] { .086f, .307f })
            Box(transform, "Rug border", new Vector3(.43f,FloorLift+.004f,depth), new Vector3(.64f,.001f,.005f), brass);
        Box(transform, "Chair seat", new Vector3(.40f,FloorLift+ChairSeatHeight-.006f,ChairDepth),
            new Vector3(.086f,.012f,.093f), wood);
        foreach (float x in new[] { .368f, .432f })
            foreach (float z in new[] { ChairDepth-.035f, ChairDepth+.035f })
            {
                float postHeight = x < .40f ? .120f : .049f;
                Box(transform, "Chair leg", new Vector3(x,FloorLift+postHeight*.5f,z),
                    new Vector3(.013f,postHeight,.013f), trim);
            }
        foreach (float height in new[] { .092f, .114f })
            Box(transform, "Chair back", new Vector3(.368f,FloorLift+height,ChairDepth),
                new Vector3(.015f,.017f,.083f), wood);

        var chairCollision = new GameObject("Chair collision");
        chairCollision.transform.SetParent(transform,false);
        chairCollider = chairCollision.AddComponent<BoxCollider>();
        chairCollider.center = new Vector3(.40f,FloorLift+.064f,ChairDepth);
        chairCollider.size = new Vector3(.085f,.128f,.092f);

        Box(transform, "Wall shelf", new Vector3(.77f,.126f,.295f), new Vector3(.21f,.013f,.055f), wood, true);
        BuildOilLamp();
        Box(transform, "Wall hanging", new Vector3(.88f,.198f,.317f), new Vector3(.18f,.12f,.004f), fabric);
        Box(transform, "Low bench", new Vector3(-.48f,FloorLift+.018f,.256f), new Vector3(.24f,.036f,.10f), wood, true);
        workshopLamp = AddLamp(new Vector3(.85f,.164f,.28f));
        AddLamp(new Vector3(-.43f,.18f,.26f));
    }

    void BuildOilLamp()
    {
        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        body.name = "Bronze oil lamp";
        body.SetParent(transform,false);
        body.localPosition = new Vector3(.84f,.140f,.287f);
        body.localScale = new Vector3(.039f,.017f,.027f);
        body.GetComponent<Renderer>().sharedMaterial = brass;
        Destroy(body.GetComponent<Collider>());
        Box(transform,"Oil lamp spout",new Vector3(.847f,.144f,.272f),new Vector3(.012f,.006f,.016f),brass);
        Box(transform,"Dark wick",new Vector3(.847f,.149f,.270f),new Vector3(.005f,.003f,.006f),trim);
    }

    void BuildFloor()
    {
        floorMaterials = new[]
        {
            MakeMaterial("Stone joints", new Color(.27f,.22f,.17f)),
            MakeMaterial("Honey limestone", new Color(.63f,.52f,.38f)),
            MakeMaterial("Cream limestone", new Color(.72f,.63f,.49f)),
            MakeMaterial("Pale sandstone", new Color(.66f,.57f,.44f)),
            MakeMaterial("Warm limestone", new Color(.59f,.50f,.39f))
        };
        const float width = 2.324f;
        const float floorStart = .103f;
        const float length = .222f;
        Box(transform, "Interior floor", new Vector3(0, FloorLift-.007f, floorStart+length*.5f),
            new Vector3(width, .014f, length), floorMaterials[0], true);

        foreach (int side in new[] { -1, 1 })
        {
            const float sideWidth = width*.5f-.117f;
            Box(transform, "Stone edge by doorway", new Vector3(side*(.117f+sideWidth*.5f),FloorLift-.007f,.069f),
                new Vector3(sideWidth,.014f,.068f),floorMaterials[2],true);
        }
        BuildThreshold();

        const float tileWidth = .18f;
        const int rows = 4;
        float rowDepth = length / rows;
        for (int row = 0; row < rows; row++)
        {
            float start = -width * .5f - (row % 2) * tileWidth * .5f;
            for (int column = 0; start + column * tileWidth < width * .5f; column++)
            {
                float left = Mathf.Max(-width * .5f, start + column * tileWidth);
                float right = Mathf.Min(width * .5f, start + (column + 1) * tileWidth);
                if (right - left < .004f) continue;
                float depth = floorStart + (row + .5f) * rowDepth;
                var stone = floorMaterials[1 + (row * 13 + column * 7) % 4];
                Box(transform, "Limestone flagstone", new Vector3((left+right)*.5f, FloorLift-.0007f, depth),
                    new Vector3(right-left-.002f, .003f, rowDepth-.002f), stone);
            }
        }
    }

    Mesh thresholdMesh;

    void BuildThreshold()
    {
        var threshold = new GameObject("Stone entry slope");
        threshold.transform.SetParent(transform, false);
        const float halfWidth = .117f;
        const float front = -.035f;
        const float back = .104f;
        thresholdMesh = new Mesh { name = "Poseidon entry slope" };
        thresholdMesh.vertices = new[]
        {
            new Vector3(-halfWidth,.001f,front), new Vector3(halfWidth,.001f,front),
            new Vector3(-halfWidth,FloorLift+.001f,back), new Vector3(halfWidth,FloorLift+.001f,back)
        };
        thresholdMesh.triangles = new[] { 0,2,1, 1,2,3 };
        thresholdMesh.RecalculateNormals();
        threshold.AddComponent<MeshFilter>().sharedMesh = thresholdMesh;
        threshold.AddComponent<MeshRenderer>().sharedMaterial = floorMaterials[2];
        threshold.AddComponent<MeshCollider>().sharedMesh = thresholdMesh;
    }

    internal void ExtinguishWorkshopLamp()
    {
        if (workshopLamp) workshopLamp.enabled=false;
    }

    Light AddLamp(Vector3 position)
    {
        var lamp = new GameObject("Warm room light").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = position;
        lamp.type = LightType.Point;
        lamp.color = new Color(1f,.68f,.40f);
        lamp.range = .58f;
        lamp.intensity = .11f;
        lamp.shadows = LightShadows.None;
        return lamp;
    }

    static Material MakeMaterial(string label, Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = label, color = color };
        material.SetFloat("_Smoothness", .12f);
        return material;
    }

    static void Box(Transform parent, string label, Vector3 position, Vector3 size, Material material, bool solid = false)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = label;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        box.GetComponent<Renderer>().sharedMaterial = material;
        if (!solid) Destroy(box.GetComponent<Collider>());
    }

    internal void SetChairCollidable(bool solid)
    {
        if (chairCollider) chairCollider.enabled = solid;
    }

    internal void TurnOnWorkshopLamp()
    {
        if (workshopLamp) workshopLamp.enabled = true;
    }

    bool ClearOfDoor()
    {
        if (!player) return false;
        Vector3 offset = player.position-Doorway;
        float depth = Vector3.Dot(offset,Forward);
        float side = Mathf.Abs(Vector3.Dot(offset,Right));
        return depth < -.055f || depth > .47f || side > 1.24f || Mathf.Abs(offset.y) > .28f;
    }

    internal void CloseForReturn()
    {
        if (!ClearOfDoor()) return;
        opening = closing = IsOpen = enteredDoor = false;
        hinge.localRotation = Quaternion.identity;
    }

    void Update()
    {
        if (IsOpen && PlayerEntered) enteredDoor = true;
        if (CanOpen && Keyboard.current?.eKey.wasPressedThisFrame == true)
        {
            opening = true;
        }
        else if (IsOpen && travel && travel.enabled && !travel.IsMapOpen && ClearOfDoor() &&
            (enteredDoor || Vector3.Distance(player.position,Doorway) > .26f))
        {
            closing = true;
            IsOpen = enteredDoor = false;
        }

        if (!opening && !closing) return;
        Quaternion target = opening ? OpenDoorRotation : Quaternion.identity;
        hinge.localRotation = Quaternion.RotateTowards(hinge.localRotation,target,155f*Time.deltaTime);
        if (Quaternion.Angle(hinge.localRotation,target) > .1f) return;
        IsOpen = opening;
        opening = closing = false;
    }

    void OnGUI()
    {
        if (CanOpen) GUI.Box(new Rect(Screen.width / 2f - 105, Screen.height - 70, 210, 35), "Open door: E");
    }

    void OnDestroy()
    {
        if (wood) Destroy(wood);
        if (trim) Destroy(trim);
        if (fabric) Destroy(fabric);
        if (brass) Destroy(brass);
        if (thresholdMesh) Destroy(thresholdMesh);
        if (floorMaterials != null)
            foreach (var material in floorMaterials) Destroy(material);
    }
}






