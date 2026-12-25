using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class MapAndHorseController : MonoBehaviour
{
    enum MosaicMask { None, ClueLandmarks, All }
    public bool IsMapOpen { get; private set; }
    public bool IsMounted { get; private set; }
    Camera mapCamera;
    TravelerController movement;
    RenderTexture mapImage, miniMapImage, fishClueImage;
    bool fishClueMapOpen;
    float standardMapSize;
    Vector3 standardMapOffset;
    GUIStyle miniMapCaption, miniMapShortcut;
    float nextMiniMapRefresh, nextFullMapRefresh, renderedMapSize;
    Vector3 renderedMapCenter;
    Vector3 miniMapCenter;
    float MiniMapSize => Mathf.Clamp(maxMapSize * .08f, 1.5f, 3.2f);
    bool miniMapPointer;
    const float MiniMapRefreshInterval = .08f;
    readonly UniversalRenderPipeline.SingleCameraRequest mapRender = new();

    internal bool UsingMiniMapPointer
    {
        get
        {
            if (miniMapPointer) return true;
            var mouse = Mouse.current;
            if (mouse == null || Cursor.lockState == CursorLockMode.Locked) return false;
            Vector2 position = mouse.position.ReadValue();
            return InsideMiniMap(new Vector2(position.x, Screen.height - position.y));
        }
    }
    Transform horse, playerModel, leftThigh, rightThigh, leftKnee, rightKnee;
    Quaternion leftThighRest, rightThighRest, leftKneeRest, rightKneeRest;
    Transform leftUpperArm, rightUpperArm, leftForearm, rightForearm, leftHand, rightHand;
    LineRenderer leftRein, rightRein;
    Bounds worldBounds;
    Vector3? poseidonMapPosition;
    GUIStyle poseidonMarkerStyle;
    static readonly string[] FishClueLandmarks = { "Temple_A", "Temple_B", "Temple_C", "Small_Court", "Forum", "Baths_Court" };
    readonly List<Bounds> fishLandmarks = new();
    readonly List<(Renderer renderer, Material[] original, Material[] plain, bool clueLandmark)> mapFloors = new();
    readonly List<int> maskedFloors = new();
    InheritanceChestQuest clueQuest;
    Material plainMapFloor;
    Texture2D clueRing;
    bool FishClueReady => clueQuest && clueQuest.FishClueAvailable && fishLandmarks.Count > 0;
    float mapSize, maxMapSize, mapAspect=1f;
    Vector3 mapOffset;
    readonly Transform[] horseLegs=new Transform[4];
    readonly Transform[] horseKnees=new Transform[4];
    Texture2D directionArrow;
    Vector3 previousPosition;
    float stridePhase, movementFraction;
    AnimatedHorse animatedHorse;
    Transform saddleSocket;
    BoxCollider horseCollider;
    const float WorldScale = .12f;
    const float HorseModelScale = .85f;
    const float HorseSizeMultiplier = .75f;

    void Start()
    {
        movement=GetComponent<TravelerController>();
        playerModel=transform.Find("Traveler Model");
        if(playerModel) foreach(var bone in playerModel.GetComponentsInChildren<Transform>())
        {
            if(bone.name.EndsWith("LeftUpLeg")) { leftThigh=bone; leftThighRest=bone.localRotation; }
            if(bone.name.EndsWith("RightUpLeg")) { rightThigh=bone; rightThighRest=bone.localRotation; }
            if(bone.name.EndsWith("LeftLeg")) { leftKnee=bone; leftKneeRest=bone.localRotation; }
            if(bone.name.EndsWith("RightLeg")) { rightKnee=bone; rightKneeRest=bone.localRotation; }
            if(bone.name.EndsWith("LeftArm")) leftUpperArm=bone;
            if(bone.name.EndsWith("RightArm")) rightUpperArm=bone;
            if(bone.name.EndsWith("LeftForeArm")) leftForearm=bone;
            if(bone.name.EndsWith("RightForeArm")) rightForearm=bone;
            if(bone.name.EndsWith("LeftHand")) leftHand=bone;
            if(bone.name.EndsWith("RightHand")) rightHand=bone;
        }
        var parent=new GameObject("Horse"); horse=parent.transform;
        horse.position=transform.position+transform.right*(2f*WorldScale);
        var horsePrefab=Resources.Load<GameObject>("Warhorse_Lite");
        if(horsePrefab)
        {
            var model=Instantiate(horsePrefab,horse,false);
            animatedHorse=gameObject.AddComponent<AnimatedHorse>();
            if(!animatedHorse.Initialize(model)) { Destroy(model); Destroy(animatedHorse); animatedHorse=null; }
            else foreach(var bone in model.GetComponentsInChildren<Transform>())
                if(bone.name=="saddle_socket") { saddleSocket=bone; break; }
        }
        var brown=new Color(.32f,.16f,.08f); var darkBrown=new Color(.15f,.075f,.04f);
        if(!animatedHorse)
        {
        AddHorsePart("Body",new Vector3(0,.95f,0),new Vector3(.55f,.55f,1.2f),brown);
        AddHorsePart("Neck",new Vector3(0,1.35f,.48f),new Vector3(.34f,.65f,.35f),brown);
        AddHorsePart("Head",new Vector3(0,1.55f,.70f),new Vector3(.32f,.32f,.5f),brown);
        AddHorsePart("Muzzle",new Vector3(0,1.43f,.91f),new Vector3(.27f,.24f,.35f),brown);
        foreach(float x in new[]{-.10f,.10f}) AddHorsePart("Ear",new Vector3(x,1.78f,.65f),new Vector3(.09f,.22f,.1f),brown);
        int legIndex=0;
        foreach(float x in new[]{-.19f,.19f}) foreach(float z in new[]{-.42f,.42f})
        {
            var pivot=new GameObject("Leg Joint").transform; pivot.SetParent(horse,false);
            pivot.localPosition=new Vector3(x,.87f,z); horseLegs[legIndex]=pivot;
            AddLegPart(pivot,"Upper Leg",-.20f,.43f,brown);
            var knee=new GameObject("Knee").transform; knee.SetParent(pivot,false); knee.localPosition=new Vector3(0,-.40f,0); horseKnees[legIndex++]=knee;
            AddLegPart(knee,"Lower Leg",-.22f,.45f,brown);
        }
        AddHorsePart("Mane",new Vector3(0,1.65f,.35f),new Vector3(.12f,.18f,.5f),darkBrown);
        AddHorsePart("Tail",new Vector3(0,1.0f,-.69f),new Vector3(.14f,.48f,.14f),darkBrown);
        AddHorsePart("Saddle",new Vector3(0,1.25f,0),new Vector3(.48f,.12f,.45f),darkBrown);
        }
        leftRein=CreateRein("Left Rein",darkBrown); rightRein=CreateRein("Right Rein",darkBrown);
        horse.localScale = Vector3.one * (WorldScale * HorseSizeMultiplier * (animatedHorse ? HorseModelScale : 1f));
        horseCollider=horse.gameObject.AddComponent<BoxCollider>();
        horseCollider.center=new Vector3(0f,1.05f,0f);
        horseCollider.size=new Vector3(.8f,1.7f,2.05f);
        previousPosition=transform.position;
        var camObj=new GameObject("Map Camera"); mapCamera=camObj.AddComponent<Camera>();
        mapCamera.enabled=false; mapCamera.orthographic=true; mapCamera.nearClipPlane=.1f;
        mapCamera.farClipPlane=1000f; mapCamera.clearFlags=CameraClearFlags.SolidColor;
        mapCamera.backgroundColor=new Color(.19f,.22f,.2f); mapCamera.allowHDR=false;

        directionArrow = CreateDirectionArrow();
        var world=GameObject.Find("Zeugma_Converted");
        if (world)
        {
            var renderers = world.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0) worldBounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                worldBounds.Encapsulate(renderer.bounds);
                bool clueLandmark = System.Array.IndexOf(FishClueLandmarks, renderer.name) >= 0;
                CollectMapFloor(renderer, clueLandmark);
                if (clueLandmark)
                    fishLandmarks.Add(renderer.bounds);
                if (renderer.name == "House_of_Poseidon")
                    poseidonMapPosition = world.scene.name == "Blender_Karsilastirma"
                        ? InheritanceChestQuest.PoseidonDoor : renderer.bounds.center;
            }
        }
        mapAspect = worldBounds.size.z > .001f ? Mathf.Clamp(worldBounds.size.x / worldBounds.size.z, .2f, 5f) : 1f;
        maxMapSize = worldBounds.size.z > .001f ? worldBounds.extents.z : 15f;
        mapSize = maxMapSize;
        int renderWidth = mapAspect >= 1f ? 1200 : Mathf.Max(128, Mathf.RoundToInt(1200 * mapAspect));
        int renderHeight = mapAspect >= 1f ? Mathf.Max(128, Mathf.RoundToInt(1200 / mapAspect)) : 1200;
        mapImage = new RenderTexture(renderWidth, renderHeight, 16);
        miniMapImage = new RenderTexture(256, 256, 16) { name = "Zeugma Minimap" };
        mapCamera.targetTexture = mapImage;
        mapCamera.aspect = mapAspect;
    }
    void AddLegPart(Transform parent,string partName,float y,float length,Color color)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name=partName; o.transform.SetParent(parent,false);
        o.transform.localPosition=new Vector3(0,y,0); o.transform.localScale=new Vector3(.15f,length,.15f);
        Destroy(o.GetComponent<Collider>()); var block=new MaterialPropertyBlock(); block.SetColor("_BaseColor",color); o.GetComponent<Renderer>().SetPropertyBlock(block);
    }
    LineRenderer CreateRein(string partName,Color color)
    {
        var o=new GameObject(partName); o.transform.SetParent(horse,false);
        var line=o.AddComponent<LineRenderer>(); line.positionCount=2; line.widthMultiplier=.007f*WorldScale;
        var shader=Shader.Find("Universal Render Pipeline/Unlit"); if(shader){line.material=new Material(shader); line.material.color=color;}
        line.enabled=false; return line;
    }
    void AddHorsePart(string partName,Vector3 pos,Vector3 size,Color color)
    {
        var o=GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name=partName; o.transform.SetParent(horse,false);
        o.transform.localPosition=pos; o.transform.localScale=size; Destroy(o.GetComponent<Collider>());
        var block=new MaterialPropertyBlock(); block.SetColor("_BaseColor",color); o.GetComponent<Renderer>().SetPropertyBlock(block);
    }
    void Update()
    {
        if (movement && movement.OpeningActive) return;
        var k=Keyboard.current; if(k==null)return;
        if(k.cKey.wasPressedThisFrame)
        {
            bool closingClue = fishClueMapOpen;
            SetMapOpen(!IsMapOpen);
            if (closingClue) return;
        }
        if (!IsMapOpen && k.tabKey.wasPressedThisFrame)
        {
            ToggleMiniMapPointer();
        }
        if(IsMapOpen)
        {
            var mouse=Mouse.current;
            if(mouse!=null)
            {
                float scroll=mouse.scroll.ReadValue().y;
                if(Mathf.Abs(scroll)>.01f)
                {
                    float step=Mathf.Sign(scroll)*Mathf.Max(1f,Mathf.Abs(scroll)/120f);
                    mapSize=Mathf.Clamp(mapSize*Mathf.Pow(1.4f,-step),Mathf.Min(1.5f,maxMapSize),maxMapSize);
                }
                if(mouse.leftButton.isPressed)
                {
                    Vector2 delta=mouse.delta.ReadValue();
                    float screenHeight=Mathf.Max(1f,MapRect().height);
                    float worldUnitsPerPixel=2f*mapSize/screenHeight;
                    mapOffset+=new Vector3(-delta.x*worldUnitsPerPixel,0,-delta.y*worldUnitsPerPixel);
                    mapOffset.x=Mathf.Clamp(mapOffset.x,-maxMapSize,maxMapSize);
                    mapOffset.z=Mathf.Clamp(mapOffset.z,-maxMapSize,maxMapSize);
                }
            }
            var baseCenter=Vector3.Lerp(transform.position,worldBounds.size.sqrMagnitude>0?worldBounds.center:transform.position,mapSize/maxMapSize);
            var clampedCenter=ClampMapCenter(baseCenter+mapOffset);
            mapOffset=clampedCenter-baseCenter;
            if (Time.unscaledTime >= nextFullMapRefresh || renderedMapSize != mapSize || renderedMapCenter != clampedCenter)
            {
                RenderMap(fishClueMapOpen ? fishClueImage : mapImage, clampedCenter, mapSize, mapAspect,
                    fishClueMapOpen ? MosaicMask.All : MosaicMask.ClueLandmarks);
                renderedMapCenter = clampedCenter;
                renderedMapSize = mapSize;
                nextFullMapRefresh = Time.unscaledTime + .25f;
            }
            return;
        }
        if (Time.unscaledTime >= nextMiniMapRefresh)
        {
            nextMiniMapRefresh = Time.unscaledTime + MiniMapRefreshInterval;
            miniMapCenter = transform.position;
            RenderMap(miniMapImage, miniMapCenter, MiniMapSize, 1f);
        }
        if(k.eKey.wasPressedThisFrame && (IsMounted || !QuestInteractionNearby() && !DoorNearby()) && (IsMounted || Vector3.Distance(transform.position,horse.position)<2.2f*WorldScale))
        {
            IsMounted=!IsMounted;
            if(horseCollider) horseCollider.enabled=false;
            if(IsMounted) { horse.SetParent(transform,false); horse.localPosition=Vector3.zero; horse.localRotation=Quaternion.identity; }
            else { horse.SetParent(null,true); horse.position=transform.position+transform.right*(1.6f*WorldScale); }
            if(horseCollider && !IsMounted) horseCollider.enabled=true;
            if (playerModel && !IsMounted) playerModel.localPosition = Vector3.zero;
        }
    }
    void LateUpdate()
    {
        Vector3 planarDelta=transform.position-previousPosition; planarDelta.y=0;
        float speed=Time.deltaTime>0?planarDelta.magnitude/Time.deltaTime:0;
        previousPosition=transform.position;
        float targetMovement=IsMounted&&speed>.03f?Mathf.Clamp01(speed/(TravelerController.MountedSpeed*WorldScale)):0;
        movementFraction=Mathf.MoveTowards(movementFraction,targetMovement,Time.deltaTime*6f);
        if(animatedHorse) animatedHorse.SetSpeed(targetMovement);
        stridePhase+=Time.deltaTime*Mathf.Lerp(4.5f,8f,targetMovement);
        for(int i=0;i<horseLegs.Length;i++) if(horseLegs[i])
        {
            float direction=(i==0||i==3)?1f:-1f;
            float step=Mathf.Sin(stridePhase)*direction;
            horseLegs[i].localRotation=Quaternion.Euler(step*22f*movementFraction,0,0);
            if(horseKnees[i]) horseKnees[i].localRotation=Quaternion.Euler(Mathf.Max(0,-step)*32f*movementFraction,0,0);
        }
        if(IsMounted)
        {
            float bounce = animatedHorse ? 0f : (1f - Mathf.Cos(stridePhase * 2f)) * .035f * WorldScale * HorseSizeMultiplier * movementFraction;
            horse.localPosition=new Vector3(0,bounce,0);
            horse.localRotation=animatedHorse?Quaternion.identity:Quaternion.Euler(Mathf.Sin(stridePhase)*2f*movementFraction,0,0);
            if(playerModel)
            {
                float saddleOffset=animatedHorse&&saddleSocket ? Mathf.Clamp(horse.InverseTransformPoint(saddleSocket.position).y*HorseModelScale-.9f,.3f,.95f) : (animatedHorse ? .52f : .43f);
                // Preserve the seat alignment as horse height and rider hip height scale separately.
                const float hipHeight = .9f;
                float saddleHeight = (saddleOffset + hipHeight) * HorseSizeMultiplier;
                float riderHipHeight = hipHeight * TravelerController.CharacterSizeMultiplier;
                playerModel.localPosition = Vector3.up * ((saddleHeight - riderHipHeight) * WorldScale + bounce);
            }
        }
        if(!IsMounted){if(leftRein)leftRein.enabled=false;if(rightRein)rightRein.enabled=false;return;}
        // The animator updates first; set the riding pose after it each frame.
        if(leftThigh) leftThigh.localRotation=leftThighRest*Quaternion.Euler(-65,0,-15);
        if(rightThigh) rightThigh.localRotation=rightThighRest*Quaternion.Euler(-65,0,15);
        if(leftKnee) leftKnee.localRotation=leftKneeRest*Quaternion.Euler(70,0,0);
        if(rightKnee) rightKnee.localRotation=rightKneeRest*Quaternion.Euler(70,0,0);
        var leftTarget=horse.TransformPoint(new Vector3(-.14f,1.42f,.48f));
        var rightTarget=horse.TransformPoint(new Vector3(.14f,1.42f,.48f));
        AimArm(leftUpperArm,leftForearm,leftHand,leftTarget); AimArm(rightUpperArm,rightForearm,rightHand,rightTarget);
        if(leftRein&&leftHand){leftRein.enabled=true;leftRein.SetPosition(0,leftHand.position);leftRein.SetPosition(1,horse.TransformPoint(new Vector3(-.12f,1.48f,.88f)));}
        if(rightRein&&rightHand){rightRein.enabled=true;rightRein.SetPosition(0,rightHand.position);rightRein.SetPosition(1,horse.TransformPoint(new Vector3(.12f,1.48f,.88f)));}
    }
    void AimArm(Transform upperArm,Transform forearm,Transform hand,Vector3 target)
    {
        if(!upperArm||!forearm||!hand)return;
        var currentDirection=hand.position-upperArm.position; var targetDirection=target-upperArm.position;
        if(currentDirection.sqrMagnitude>0.000001f && targetDirection.sqrMagnitude>0.000001f)
            upperArm.rotation=Quaternion.FromToRotation(currentDirection,targetDirection)*upperArm.rotation;
        currentDirection=hand.position-forearm.position; targetDirection=target-forearm.position;
        if(currentDirection.sqrMagnitude>0.000001f && targetDirection.sqrMagnitude>0.000001f)
            forearm.rotation=Quaternion.FromToRotation(currentDirection,targetDirection)*forearm.rotation;
    }
    internal void BindClueMap(InheritanceChestQuest quest, Renderer fishInlay)
    {
        clueQuest = quest;
        if (fishInlay) CollectMapFloor(fishInlay, true);
    }

    internal void OpenFishClueMap()
    {
        if (!FishClueReady || !mapImage || IsMapOpen) return;
        fishClueImage ??= new RenderTexture(mapImage.width, mapImage.height, 16) { name = "Fish clue map" };
        standardMapSize = mapSize;
        standardMapOffset = mapOffset;
        fishClueMapOpen = true;
        Bounds area = fishLandmarks[0];
        foreach (Bounds landmark in fishLandmarks) area.Encapsulate(landmark);
        mapSize = Mathf.Min(maxMapSize, Mathf.Max(area.extents.z, area.extents.x / mapAspect) * 1.25f + 2f);
        var baseCenter = Vector3.Lerp(transform.position, worldBounds.center, mapSize / maxMapSize);
        mapOffset = ClampMapCenter(area.center) - baseCenter;
        SetMapOpen(true);
    }

    void CollectMapFloor(Renderer renderer, bool clueLandmark)
    {
        var original = renderer.sharedMaterials;
        Material[] plain = null;
        for (int slot = 0; slot < original.Length; slot++)
        {
            var material = original[slot];
            if (!material || (!material.name.StartsWith("Mosaic", System.StringComparison.OrdinalIgnoreCase) &&
                !material.name.StartsWith("CourtFloor", System.StringComparison.OrdinalIgnoreCase))) continue;
            if (!plainMapFloor)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) return;
                plainMapFloor = new Material(shader) { name = "Plain cartography floor" };
                plainMapFloor.SetColor("_BaseColor", new Color(.70f, .61f, .47f));
            }
            plain ??= (Material[])original.Clone();
            plain[slot] = plainMapFloor;
        }
        if (plain != null) mapFloors.Add((renderer, original, plain, clueLandmark));
    }

    void SetMapOpen(bool open)
    {
        if (IsMapOpen == open) return;
        IsMapOpen = open;
        if (open) nextFullMapRefresh = 0;
        miniMapPointer = false;
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = open;
        if (!open && fishClueMapOpen)
        {
            fishClueMapOpen = false;
            mapSize = standardMapSize;
            mapOffset = standardMapOffset;
            if (clueQuest) clueQuest.ReturnToClueNotes();
        }
    }

    void ToggleMiniMapPointer()
    {
        miniMapPointer = !miniMapPointer;
        Cursor.lockState = miniMapPointer ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = miniMapPointer;
    }
    void RenderMap(RenderTexture image, Vector3 center, float size, float aspect, MosaicMask mosaicMask = MosaicMask.None)
    {
        if (mapCamera.targetTexture != image) mapCamera.targetTexture = image;
        mapCamera.aspect = aspect;
        mapCamera.orthographicSize = size;
        mapCamera.farClipPlane = Mathf.Max(1000f, size * 4f + worldBounds.size.y);
        mapCamera.transform.SetPositionAndRotation(
            new Vector3(center.x, worldBounds.max.y + Mathf.Max(80f, size), center.z),
            Quaternion.Euler(90, 0, 0));
        mapRender.destination = image;
        if (mosaicMask == MosaicMask.None)
        {
            RenderPipeline.SubmitRenderRequest(mapCamera, mapRender);
            return;
        }

        var viewBounds = new Bounds(new Vector3(center.x, worldBounds.center.y, center.z),
            new Vector3(2f * size * aspect, worldBounds.size.y + 2f, 2f * size));
        try
        {
            for (int i = 0; i < mapFloors.Count; i++)
            {
                var floor = mapFloors[i];
                if (mosaicMask == MosaicMask.ClueLandmarks && !floor.clueLandmark) continue;
                if (!floor.renderer || !viewBounds.Intersects(floor.renderer.bounds)) continue;
                maskedFloors.Add(i);
                floor.renderer.sharedMaterials = floor.plain;
            }
            RenderPipeline.SubmitRenderRequest(mapCamera, mapRender);
        }
        finally
        {
            foreach (int i in maskedFloors)
            {
                var floor = mapFloors[i];
                if (floor.renderer) floor.renderer.sharedMaterials = floor.original;
            }
            maskedFloors.Clear();
        }
    }

    static Rect MiniMapRect()
    {
        float size = Mathf.Clamp(Screen.height * .18f, 84f, 144f);
        return new Rect(16, Screen.height - size - 56f, size, size);
    }

    static bool InsideMiniMap(Vector2 point)
    {
        Rect circle = MiniMapRect();
        float radius = circle.width * .5f;
        return (point - circle.center).sqrMagnitude <= radius * radius;
    }

    void DrawMiniMap()
    {
        Rect circle = MiniMapRect();
        bool over = InsideMiniMap(Event.current.mousePosition);
        Color rim = over && Cursor.lockState != CursorLockMode.Locked
            ? new Color(.96f, .78f, .46f) : new Color(.73f, .60f, .38f);
        var inset = new Rect(circle.x + 3f, circle.y + 3f, circle.width - 6f, circle.height - 6f);
        GUI.DrawTexture(circle, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
                        rim, 0f, circle.width * .5f);
        GUI.DrawTexture(inset, miniMapImage, ScaleMode.StretchToFill, true, 0f,
                        Color.white, 0f, inset.width * .5f);

        DrawDirectionArrow(circle.center, 22f);
        if (poseidonMapPosition is Vector3 destination)
        {
            const float markerRadius = 9f;
            Vector3 difference = destination - miniMapCenter;
            Vector2 offset = new Vector2(difference.x, -difference.z) * (inset.width / (2f * MiniMapSize));
            float visibleRadius = inset.width * .5f - markerRadius - 2f;
            if (offset.sqrMagnitude <= visibleRadius * visibleRadius)
            {
                if (offset.sqrMagnitude < 16f * 16f)
                    offset = new Vector2(14f, -14f);
                DrawPoseidonBadge(circle.center + offset, markerRadius);
            }
        }

        if (miniMapCaption == null)
        {
            miniMapCaption = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12
            };
            miniMapCaption.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(circle.x, circle.y + 5f, circle.width, 20f), "N", miniMapCaption);
        miniMapShortcut ??= new GUIStyle(miniMapCaption) { fontSize = 16, fontStyle = FontStyle.Bold };
        var label = new Rect(circle.x, circle.yMax + 6f, Mathf.Max(circle.width, 128f), 34f);
        DrawHudPlate(label);
        GUI.Label(label, "Map C", miniMapShortcut);

        if (Cursor.lockState != CursorLockMode.Locked &&
            GUI.Button(circle, GUIContent.none, GUIStyle.none) && over)
            SetMapOpen(true);
    }
    internal static void DrawHudPlate(Rect area)
    {
        GUI.DrawTexture(area, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f,
            new Color(.18f,.19f,.21f,.91f), 0f, 5f);
    }

    Rect MapRect()
    {
        float width=Mathf.Min(900f,Screen.width-40f);
        float height=width/mapAspect;
        float maxHeight=Mathf.Max(1f,Screen.height-100f);
        if(height>maxHeight){height=maxHeight;width=height*mapAspect;}
        return new Rect((Screen.width-width)/2f,(Screen.height-height)/2f,width,height);
    }
    Vector3 ClampMapCenter(Vector3 center)
    {
        if(worldBounds.size.sqrMagnitude<=0)return center;
        float horizontalPanLimit=Mathf.Max(0,worldBounds.extents.x-mapSize*mapAspect);
        float verticalPanLimit=Mathf.Max(0,worldBounds.extents.z-mapSize);
        center.x=Mathf.Clamp(center.x,worldBounds.center.x-horizontalPanLimit,worldBounds.center.x+horizontalPanLimit);
        center.z=Mathf.Clamp(center.z,worldBounds.center.z-verticalPanLimit,worldBounds.center.z+verticalPanLimit);
        return center;
    }
    Vector2 MapPoint(Vector3 position, Vector3 center, Rect map)
    {
        return new Vector2(
            map.center.x + (position.x - center.x) / (2f * mapSize * mapAspect) * map.width,
            map.center.y - (position.z - center.z) / (2f * mapSize) * map.height);
    }

    static Texture2D CreateDirectionArrow()
    {
        const int size = 64;
        var outline = new Vector2[]
        {
            new(32, 58), new(49, 12), new(32, 22), new(15, 12)
        };
        var pixels = new Color32[size * size];
        var dark = new Color(.075f, .072f, .062f);
        var border = new Color(1f, .97f, .85f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var point = new Vector2(x + .5f, y + .5f);
            bool inside = false;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                Vector2 edge = b - a;
                float along = Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude);
                distance = Mathf.Min(distance, Vector2.Distance(point, a + along * edge));
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < a.x + edge.x * (point.y - a.y) / edge.y)
                    inside = !inside;
            }
            float signedDistance = inside ? -distance : distance;
            Color pixel = Color.Lerp(dark, border, Mathf.Clamp01(signedDistance + .5f));
            pixel.a = Mathf.Clamp01(2.4f - signedDistance);
            pixels[y * size + x] = pixel;
        }

        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    void DrawDirectionArrow(Vector2 point, float size)
    {
        var previousMatrix = GUI.matrix;
        GUIUtility.RotateAroundPivot(transform.eulerAngles.y, point);
        float half = size * .5f;
        GUI.DrawTexture(new Rect(point.x - half, point.y - half, size, size), directionArrow);
        GUI.matrix = previousMatrix;
    }
    void DrawPoseidonMarker(Rect map, Vector3 center)
    {
        if (!poseidonMapPosition.HasValue) return;
        var point = MapPoint(poseidonMapPosition.Value, center, map);
        if (!map.Contains(point)) return;

        const float radius = 11f;
        var clampedPoint = new Vector2(Mathf.Clamp(point.x, map.xMin + radius, map.xMax - radius),
                                       Mathf.Clamp(point.y, map.yMin + radius, map.yMax - radius));
        DrawPoseidonBadge(clampedPoint, radius);
    }

    void DrawPoseidonBadge(Vector2 point, float radius)
    {
        var badge = new Rect(point.x - radius, point.y - radius, 2f * radius, 2f * radius);
        if (poseidonMarkerStyle == null)
        {
            poseidonMarkerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 14
            };
            poseidonMarkerStyle.normal.textColor = Color.white;
        }
        var previousColor = GUI.color;
        GUI.color = new Color(.43f, .17f, .07f);
        GUI.DrawTexture(badge, Texture2D.whiteTexture);
        GUI.color = previousColor;
        GUI.Label(badge, "P", poseidonMarkerStyle);
    }

    void DrawFishClueMarkers(Rect map, Vector3 center)
    {
        if (!fishClueMapOpen || Event.current.type != EventType.Repaint) return;
        if (!clueRing)
        {
            const int size = 48;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - (size - 1) * .5f, dy = y - (size - 1) * .5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                byte opacity = (byte)(255f * Mathf.Clamp01(2.5f - Mathf.Abs(distance - 20f)));
                pixels[y * size + x] = new Color32(154, 34, 24, opacity);
            }
            clueRing = new Texture2D(size, size, TextureFormat.RGBA32, false);
            clueRing.SetPixels32(pixels);
            clueRing.Apply(false, true);
        }

        GUI.BeginGroup(map);
        foreach (Bounds site in fishLandmarks)
        {
            Vector2 point = MapPoint(site.center, center, map) - map.position;
            float width = Mathf.Max(24f, site.size.x / (2f * mapSize * mapAspect) * map.width + 10f);
            float height = Mathf.Max(24f, site.size.z / (2f * mapSize) * map.height + 10f);
            GUI.DrawTexture(new Rect(point.x - width * .5f, point.y - height * .5f, width, height), clueRing);
        }
        GUI.EndGroup();
    }

    void OnGUI()
    {
        if (!mapCamera || !miniMapImage || (movement && movement.OpeningActive)) return;
        if(IsMapOpen)
        {
            var r=MapRect();
            GUI.Box(new Rect(r.x-8,r.y-30,r.width+16,r.height+65), fishClueMapOpen
                ? "Quest Map  •  " + InheritanceChestQuest.FishClue : "Map");
            if (GUI.Button(new Rect(r.xMax - 87f, r.y - 25f, 84f, 21f), "Close (C)"))
            {
                SetMapOpen(false);
                return;
            }
            GUI.DrawTexture(r,fishClueMapOpen ? fishClueImage : mapImage,ScaleMode.StretchToFill);
            var center=ClampMapCenter(Vector3.Lerp(transform.position,worldBounds.size.sqrMagnitude>0?worldBounds.center:transform.position,mapSize/maxMapSize)+mapOffset);
            var playerPoint = MapPoint(transform.position, center, r);
            const float arrowSize = 29f;
            const float inset = arrowSize * .5f;
            playerPoint.x = Mathf.Clamp(playerPoint.x, r.xMin + inset, r.xMax - inset);
            playerPoint.y = Mathf.Clamp(playerPoint.y, r.yMin + inset, r.yMax - inset);
            DrawFishClueMarkers(r, center);
            DrawDirectionArrow(playerPoint, arrowSize);
            DrawPoseidonMarker(r, center);
            GUI.Label(new Rect(r.x+8,r.y+4,100,24),"N  ↑");
            GUI.Label(new Rect(r.x+8,r.yMax+5,r.width-16,25),poseidonMapPosition.HasValue ? "Drag  •  Wheel: zoom  •  P: House of Poseidon" : "Drag: move  •  Wheel: zoom  •  Arrow: your position");
        }
        else
        {
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
            {
                ToggleMiniMapPointer();
                Event.current.Use();
            }
            DrawMiniMap();
            if(IsMounted || (!QuestInteractionNearby() && !DoorNearby() && Vector3.Distance(transform.position,horse.position)<2.2f*WorldScale))
                GUI.Box(new Rect(Screen.width/2-90,Screen.height-70,180,35),IsMounted?"Dismount: E":"Mount horse: E");
        }
    }
    bool DoorNearby()
    {
        var room = GetComponent<TravelerController>().PoseidonRoom;
        return room && room.BlocksMount;
    }
    bool QuestInteractionNearby() { var chest=FindFirstObjectByType<InheritanceChestQuest>(); return chest && chest.BlocksHorseInteraction; }
    void OnDisable()
    {
        miniMapPointer = false;
    }

    void OnDestroy()
    {
        if (mapCamera)
        {
            mapCamera.targetTexture = null;
            Destroy(mapCamera.gameObject);
        }
        if (mapImage) { mapImage.Release(); Destroy(mapImage); }
        if (miniMapImage) { miniMapImage.Release(); Destroy(miniMapImage); }
        if (fishClueImage) { fishClueImage.Release(); Destroy(fishClueImage); }
        if (directionArrow) Destroy(directionArrow);
        if (plainMapFloor) Destroy(plainMapFloor);
        if (clueRing) Destroy(clueRing);
    }
}




