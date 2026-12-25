using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class InheritanceChestQuest : MonoBehaviour
{
    enum StoryStage { Search, Scene, Letter, Fragments, StonePickup, StoneNote, Guide, Explore, Inventory, Obelisk, FishColumn,
        SkiffApproach, SkiffManifest, SkiffLock, SkiffReveal, Portrait, FortressReveal }

    const float WorldScale = .12f;
    const float StoryWalkSpeed = .165f;
    static readonly Vector3 ObeliskBase = new Vector3(-15.6f, .69f, 0f);
    const int ObeliskFragment = 0;
    const int FishFragment = 1;
    internal const string FishClue = "The fish keep watch between the columns. Follow the one that looks away.";
    static readonly Vector3 FishColumnInward = new Vector3(-.9945f, 0f, .1045f);
    static readonly Vector3 FishColumnCenter = new Vector3(34.568756f, .521f, -13.49529f);
    static readonly Vector3 FishColumnFace = FishColumnCenter + FishColumnInward * .038f;
    static readonly string[] Clues =
    {
        "5. The horses keep running, but it stands in the middle.",
        "6. " + FishClue,
        "7. Stone Bridge — Search the riverbank at the Zeugma end of the bridge.",
        "8. Find the lookout facing the bridge and the racecourse. Check the raised stones on the wall facing the city."
    };
    // Walkable hiding places next to the four landmarks in the textured Zeugma scene.
    static readonly Vector3[] HiddenSites =
    {
        ObeliskBase,
        FishColumnFace + FishColumnInward * .016f,
        new Vector3(-5.40f, .283f, -10.20f),
        new Vector3(-54.70f, 4.017f, -16.48f)
    };
    const float RevealDistance = .55f;
    const float InteractDistance = .18f;
    static readonly string[] BodySides = { "Left", "Right" };
    readonly Transform[] fragments = new Transform[4];
    readonly Dictionary<Transform, Quaternion> standingBones = new();
    readonly List<Material> chestMaterials = new();

    StoryStage stage, stageBeforeInventory;
    QuestInventoryView inventory;
    Texture2D boxArrow;
    readonly Transform[] hiddenFragments = new Transform[4];
    readonly Transform[] hiddenMarks = new Transform[4];
    Transform stone, boxLid, boxMark;
    Mesh stoneMesh, obeliskMesh, trackMesh;
    Transform obeliskPivot, lodestoneArm, lodestoneForearm, lodestoneHand, palmIndex, palmMiddle, palmPinky;
    FishColumnShaft fishShaft;
    bool lodestoneEquipped;
    int lastNearbyFragment = -1;
    float proximityRumbleEnds;
    Mesh fishTesseraMesh;
    Material fishTesseraMaterial;
    MeshFilter trackFilter;
    MeshCollider trackCollider;
    Mesh originalTrack;
    Gamepad rumblingGamepad;
    int questInteractionFrame = -1;
    int extractingFragment = -1;
    int recoveredFragments;
    bool lodestoneTaken;
    Transform player, lid, letter, visual, hips;
    Transform[] bones;
    Vector3 visualRest, chestPosition;
    Quaternion seatRotation;
    MapAndHorseController travel;
    TravelerController movement;
    PoseidonHouse room;
    BoxCollider shelfBoxCollider;
    bool collected, skipScene, controlsSuspended, poseFrozen;
    float storyDistance;

    internal static Vector3 PoseidonDoor => PoseidonHouse.Doorway;
    public bool NoteOpen => stage == StoryStage.Letter;
    internal bool FishClueAvailable => room && lodestoneTaken && !hiddenFragments[ObeliskFragment] && hiddenFragments[FishFragment];

    public bool NearChest => player && (!room || collected)
        && Vector3.Distance(player.position, chestPosition) < 2.5f * WorldScale
        && (!room || Vector3.Dot(player.position - PoseidonDoor, PoseidonHouse.Forward) > .075f);

    internal bool BlocksHorseInteraction => NearChest || NearStoneTarget
        || questInteractionFrame == Time.frameCount || NearbyFragment(InteractDistance) >= 0
        || NearbySkiff(.40f) != BoatInteraction.None;

    bool NearStoneTarget
    {
        get
        {
            return collected && stone && !lodestoneTaken && CanReach(stone.position, InteractDistance, shelfBoxCollider);
        }
    }

    public static void Create() => new GameObject("Inheritance Chest Quest").AddComponent<InheritanceChestQuest>();

    IEnumerator Start()
    {
        yield return null;
        movement = FindAnyObjectByType<TravelerController>();
        var city = GameObject.Find("Zeugma_Converted");
        if (!movement || !city) { enabled = false; yield break; }

        player = movement.transform;
        travel = player.GetComponent<MapAndHorseController>();
        room = movement.PoseidonRoom;

        Vector3 facing;
        if (room)
        {
            room.ExtinguishWorkshopLamp();
            chestPosition = PoseidonHouse.Chest;
            facing = PoseidonHouse.Right;
        }
        else
        {
            if (!TryPlaceOutdoorChest(city, out facing)) { enabled = false; yield break; }
        }
        BuildChest(facing);
        if (room)
        {
            BuildStoneBox();
            BuildSkiffPuzzle(city.transform);
            BuildFortressLookout(city.transform);
            BuildHiddenFragments();
            Renderer reversedFish = BuildFishPuzzle(city.transform.Find("Baths_Court"));
            if (travel) travel.BindClueMap(this, reversedFish);
        }
    }

    bool TryPlaceOutdoorChest(GameObject city, out Vector3 facing)
    {
        Renderer house = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var renderer in city.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.name.StartsWith("House_of_")) continue;
            float distance = (renderer.bounds.center - player.position).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            house = renderer;
        }
        facing = Vector3.forward;
        if (!house) return false;

        Bounds bounds = house.bounds;
        var towardPlayer = Vector3.ProjectOnPlane(player.position - bounds.center, Vector3.up);
        towardPlayer = towardPlayer.sqrMagnitude > .0001f ? towardPlayer.normalized : Vector3.back;
        float radius = Mathf.Abs(towardPlayer.x) * bounds.extents.x + Mathf.Abs(towardPlayer.z) * bounds.extents.z;
        var candidate = bounds.center + towardPlayer * (radius + .9f * WorldScale);
        candidate.y = bounds.max.y + 2f;
        if (!Physics.Raycast(candidate, Vector3.down, out var hit, bounds.size.y + 10f, ~0, QueryTriggerInteraction.Ignore))
            return false;
        chestPosition = hit.point;
        facing = -towardPlayer;
        return true;
    }

    void BuildChest(Vector3 facing)
    {
        var root = new GameObject("Father's inheritance chest").transform;
        root.SetParent(transform);
        root.SetPositionAndRotation(chestPosition, Quaternion.LookRotation(facing));
        root.localScale = Vector3.one * WorldScale;

        portraitSurface=ZeugmaMosaic.FaceMaterial();
        portraitStone=MakeMaterial(new Color(.29f,.195f,.125f));
        var wood = MakeMaterial(new Color(.28f,.12f,.05f));
        var brass = MakeMaterial(new Color(.48f,.32f,.13f));
        var paper = MakeMaterial(new Color(.91f,.78f,.52f));
        var ink = MakeMaterial(new Color(.23f,.14f,.08f));

        var chestCollider = root.gameObject.AddComponent<BoxCollider>();
        chestCollider.center = new Vector3(0,.22f,0);
        chestCollider.size = new Vector3(.80f,.44f,.46f);

        Box(root, "Chest bottom", new Vector3(0,.04f,0), new Vector3(.8f,.08f,.46f), wood);
        foreach (float x in new[] { -.365f, .365f })
            Box(root, "Chest side", new Vector3(x,.22f,0), new Vector3(.07f,.44f,.46f), wood);
        foreach (float z in new[] { -.195f, .195f })
            Box(root, "Chest wall", new Vector3(0,.22f,z), new Vector3(.7f,.44f,.07f), wood);

        lid = new GameObject("Lid").transform;
        lid.SetParent(root, false);
        lid.localPosition = new Vector3(0,.44f,.23f);
        Box(lid, "Chest lid", new Vector3(0,.058f,-.23f), new Vector3(.82f,.116f,.48f), wood);
        foreach (float x in new[] { -.27f, .27f })
        {
            Box(root, "Brass band", new Vector3(x,.23f,-.235f), new Vector3(.06f,.44f,.016f), brass);
            Box(lid, "Lid strap", new Vector3(x,.117f,-.23f), new Vector3(.06f,.012f,.48f), brass);
        }
        Box(root, "Latch", new Vector3(0,.38f,-.243f), new Vector3(.115f,.095f,.027f), brass);

        letter = Box(root, "Father's folded letter", new Vector3(0,.095f,-.02f), new Vector3(.35f,.013f,.22f), paper);
        for (int line = 0; line < 3; line++)
        {
            // The letter is scaled, so these coordinates are relative to its paper surface.
            Box(letter, "Ink line", new Vector3(0,.56f,-.23f+line*.19f), new Vector3(.66f,.06f,.028f), ink);
        }

        for (int i = 0; i < fragments.Length; i++)
        {
            var piece = ZeugmaMosaic.MakePiece(root,"Mosaic fragment "+(i+1), FragmentPosition(i,0),
                new Vector3(.114f,.033f,.169f),i,portraitSurface,portraitStone);
            piece.gameObject.SetActive(false);
            fragments[i] = piece;
        }
    }

    void BuildStoneBox()
    {
        var box = new GameObject("Father's lodestone box").transform;
        box.SetParent(transform, false);
        box.SetPositionAndRotation(PoseidonHouse.LodestoneShelf, Quaternion.LookRotation(PoseidonHouse.Forward));
        var wood = MakeMaterial(new Color(.27f, .13f, .06f));
        var darkWood = MakeMaterial(new Color(.14f, .06f, .027f));
        var bronze = MakeMaterial(new Color(.58f, .36f, .15f));
        shelfBoxCollider = box.gameObject.AddComponent<BoxCollider>();
        shelfBoxCollider.center = new Vector3(0,.014f,0);
        shelfBoxCollider.size = new Vector3(.074f,.030f,.060f);
        Box(box, "Box base", new Vector3(0, .003f, 0), new Vector3(.074f, .006f, .060f), darkWood);
        foreach (float x in new[] { -.034f, .034f })
            Box(box, "Wooden side", new Vector3(x, .013f, 0), new Vector3(.006f, .022f, .060f), wood);
        foreach (float z in new[] { -.027f, .027f })
            Box(box, "Wooden end", new Vector3(0, .013f, z), new Vector3(.062f, .022f, .006f), wood);

        boxLid = new GameObject("Lodestone box lid").transform;
        boxLid.SetParent(box, false);
        boxLid.localPosition = new Vector3(0, .026f, .030f);
        Box(boxLid, "Lid panel", new Vector3(0, .003f, -.030f), new Vector3(.075f, .008f, .061f), wood);
        Box(boxLid, "Bronze clasp", new Vector3(0, -.002f, -.061f), new Vector3(.015f, .016f, .003f), bronze);
        boxMark = Box(boxLid, "Inlaid lodestone mark", new Vector3(0, .008f, -.030f),
            new Vector3(.025f, .003f, .025f), MakeMaterial(new Color(.24f, .64f, .53f)));
        boxMark.localRotation = Quaternion.Euler(0, 45f, 0);
        boxMark.gameObject.SetActive(false);

        stone = BuildLodestone(box);
        stone.localPosition = new Vector3(0, .016f, 0);
        stone.localScale = Vector3.one * .55f;
    }

    void BuildHiddenFragments()
    {
        var markMaterial = MakeMaterial(new Color(.19f, .55f, .42f));
        markMaterial.EnableKeyword("_EMISSION");
        markMaterial.SetColor("_EmissionColor", new Color(.08f, .27f, .17f));
        for (int i = 0; i < HiddenSites.Length; i++)
        {
            bool boatCargo = i == SkiffFragment && SkiffsReady;
            bool lookoutCargo = i == FortressFragment && lookoutCover;
            Vector3 site = boatCargo ? CargoTouchPoint : lookoutCargo ? LookoutRewardPoint : HiddenSites[i];
            if (!boatCargo && !lookoutCargo && i != ObeliskFragment && i != FishFragment && Physics.Raycast(site + Vector3.up * .16f, Vector3.down, out var hit, .36f,
                    ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .65f)
                site = hit.point;

            var root = new GameObject("Hidden mosaic fragment " + (i + 5)).transform;
            root.SetParent(transform, false);
            root.position = site;
            var mark = Box(root, "Lodestone's mark", Vector3.up * .004f, new Vector3(.049f, .004f, .049f), markMaterial);
            if (i == FishFragment)
            {
                mark.SetPositionAndRotation(site + Vector3.up * .039f, Quaternion.LookRotation(FishColumnInward));
                mark.localScale = new Vector3(.015f, .018f, .002f);
            }
            else mark.localRotation = Quaternion.Euler(0, 45f, 0);
            mark.gameObject.SetActive(false);
            hiddenMarks[i] = mark;
            var fragment = ZeugmaMosaic.MakePiece(root,"Buried mosaic fragment "+(i+5),Vector3.up*-.018f,
                new Vector3(.044f,.011f,.067f),i+fragments.Length,portraitSurface,portraitStone);
            fragment.gameObject.SetActive(false);
            hiddenFragments[i] = fragment;
        }
    }

    Transform BuildLodestone(Transform parent)
    {
        var rock = new GameObject("Lodestone");
        rock.transform.SetParent(parent, false);
        var tips = new[] { new Vector3(.006f, .029f, -.002f), new Vector3(-.003f, -.020f, .003f) };
        var rim = new[]
        {
            new Vector3(-.006f, .001f, .025f), new Vector3(.021f, -.004f, .008f),
            new Vector3(.014f, .002f, -.020f), new Vector3(-.018f, -.005f, -.016f),
            new Vector3(-.027f, .006f, .004f)
        };
        var faces = new List<Vector3>(rim.Length * 6);
        for (int i = 0; i < rim.Length; i++)
        {
            Vector3 next = rim[(i + 1) % rim.Length];
            faces.Add(tips[0]);
            faces.Add(rim[i]);
            faces.Add(next);
            faces.Add(tips[1]);
            faces.Add(next);
            faces.Add(rim[i]);
        }
        var triangles = new int[faces.Count];
        for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
        stoneMesh = new Mesh { name = "Faceted lodestone" };
        stoneMesh.SetVertices(faces);
        stoneMesh.triangles = triangles;
        stoneMesh.RecalculateNormals();
        rock.AddComponent<MeshFilter>().sharedMesh = stoneMesh;
        var material = MakeMaterial(Color.white);
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", .28f);
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", Color.white * .12f);
        rock.AddComponent<MeshRenderer>().sharedMaterial = material;
        return rock.transform;
    }

    Material MakeMaterial(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        material.SetFloat("_Smoothness", .16f);
        chestMaterials.Add(material);
        return material;
    }

    static Transform Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        return MakeProp(PrimitiveType.Cube, parent, name, position, scale, material);
    }

    static Transform MakeProp(PrimitiveType shape, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var prop = GameObject.CreatePrimitive(shape);
        prop.name = name;
        prop.transform.SetParent(parent, false);
        prop.transform.localPosition = position;
        prop.transform.localScale = scale;
        prop.GetComponent<Renderer>().sharedMaterial = material;
        Destroy(prop.GetComponent<Collider>());
        return prop.transform;
    }

    void Update()
    {
        if (!player || !lid) return;
        UpdateHeldLodestone();
        var keyboard = Keyboard.current;
        bool confirm = keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame);
        bool inventoryPressed = keyboard?.iKey.wasPressedThisFrame == true;
        if (SkiffPanelOpen)
        {
            if (keyboard?.escapeKey.wasPressedThisFrame == true ||
                stage == StoryStage.SkiffManifest && confirm) CloseSkiffPanel();
            return;
        }
        if (SkiffAnimating || stage == StoryStage.FortressReveal) return;
        if (stage == StoryStage.Portrait)
        {
            if (portraitAnimating) return;
            if (PortraitRestored && confirm) ContinueFromFinalLetter();
            else if ((!PortraitRestored || finalLetterRead) &&
                keyboard?.escapeKey.wasPressedThisFrame == true) ResumeExploring();
            return;
        }
        if (stage == StoryStage.Inventory)
        {
            if (inventoryPressed) CloseInventory();
            return;
        }
        if (stage == StoryStage.Letter)
        {
            if (confirm) ContinueStory();
            return;
        }
        if (stage == StoryStage.StoneNote)
        {
            if (confirm) stage = StoryStage.Guide;
            return;
        }
        if (stage == StoryStage.Guide)
        {
            if (confirm || keyboard?.jKey.wasPressedThisFrame == true) ResumeExploring();
            return;
        }
        if (stage == StoryStage.Scene || stage == StoryStage.Fragments || stage == StoryStage.StonePickup ||
            stage == StoryStage.Obelisk || stage == StoryStage.FishColumn) return;
        UpdateLookoutSurvey();
        RefreshFragmentMarks();
        if (!travel || travel.IsMapOpen || !travel.enabled || keyboard?.cKey.wasPressedThisFrame == true) return;
        if (inventoryPressed)
        {
            stageBeforeInventory = stage;
            stage = StoryStage.Inventory;
            SuspendControls();
            RefreshFragmentMarks();
            return;
        }
        if (collected && keyboard?.jKey.wasPressedThisFrame == true)
        {
            SuspendControls();
            stage = StoryStage.Guide;
            return;
        }
        if (travel.IsMounted) return;

        if (stage == StoryStage.Search && room && room.PlayerEntered)
        {
            StartCoroutine(PlayChestScene());
            return;
        }
        if (keyboard?.eKey.wasPressedThisFrame != true) return;
        if (TryUseSkiff()) return;
        if (NearStoneTarget)
        {
            StartCoroutine(TakeLodestone());
            return;
        }
        int fragment = NearbyFragment(InteractDistance);
        if (fragment >= 0 && (fragment != SkiffFragment || !SkiffsReady))
        {
            questInteractionFrame = Time.frameCount;
            StartCoroutine(ExtractFragment(fragment));
            return;
        }
        if (NearChest)
        {
            if (CanRestorePortrait) { OpenPortraitRestoration(); return; }
            SuspendControls();
            if (!collected)
            {
                lid.localRotation = Quaternion.Euler(85f, 0, 0);
                LiftLetter(1);
            }
            stage = StoryStage.Letter;
        }
    }

    IEnumerator TakeLodestone()
    {
        questInteractionFrame = Time.frameCount;
        lodestoneTaken = true;
        boxMark.gameObject.SetActive(false);
        SuspendControls();
        stage = StoryStage.StonePickup;

        const float openDuration = .46f;
        for (float elapsed = 0; elapsed < openDuration; elapsed += Time.unscaledDeltaTime)
        {
            boxLid.localRotation = Quaternion.Euler(83f * Ease(elapsed / openDuration), 0, 0);
            yield return null;
        }
        boxLid.localRotation = Quaternion.Euler(83f, 0, 0);
        stone.gameObject.SetActive(false);
        stage = StoryStage.StoneNote;
    }

    void UpdateHeldLodestone()
    {
        if (!lodestoneTaken || !stone || stage == StoryStage.StonePickup || stage == StoryStage.SkiffReveal || stage == StoryStage.FortressReveal ||
            stage == StoryStage.Obelisk || stage == StoryStage.FishColumn) return;

        bool holding = lodestoneEquipped && stage == StoryStage.Explore && extractingFragment < 0 &&
            travel && travel.enabled && !travel.IsMapOpen && !travel.IsMounted;
        if (holding) PositionLodestoneInPalm();
        else if (stone.gameObject.activeSelf) stone.gameObject.SetActive(false);

        if (proximityRumbleEnds > 0f && (!holding || Time.unscaledTime >= proximityRumbleEnds))
        {
            StopRumble();
            proximityRumbleEnds = 0f;
        }
        int near = holding ? NearbyFragment(.40f) : -1;
        if (near >= 0 && near != lastNearbyFragment)
        {
            movement.PlayLodestonePulse(.28f);
            rumblingGamepad = Gamepad.current;
            rumblingGamepad?.SetMotorSpeeds(.09f, .14f);
            proximityRumbleEnds = Time.unscaledTime + .25f;
        }
        lastNearbyFragment = near;
    }

    void LateUpdate()
    {
        if (stage == StoryStage.Explore && stone && stone.gameObject.activeSelf && lodestoneEquipped)
            PositionLodestoneInPalm(showGrip: true);
    }

    void PositionLodestoneInPalm(bool showGrip = false)
    {
        if (!lodestoneHand)
        {
            var model = player.Find("Traveler Model");
            if (!model) return;
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
            {
                string name = bone.name;
                if (name.EndsWith("RightHand", System.StringComparison.OrdinalIgnoreCase)) lodestoneHand = bone;
                else if (name.EndsWith("RightForeArm", System.StringComparison.OrdinalIgnoreCase)) lodestoneForearm = bone;
                else if (name.EndsWith("RightArm", System.StringComparison.OrdinalIgnoreCase)) lodestoneArm = bone;
                else if (name.EndsWith("RightHandIndex1", System.StringComparison.OrdinalIgnoreCase)) palmIndex = bone;
                else if (name.EndsWith("RightHandMiddle1", System.StringComparison.OrdinalIgnoreCase)) palmMiddle = bone;
                else if (name.EndsWith("RightHandPinky1", System.StringComparison.OrdinalIgnoreCase)) palmPinky = bone;
            }
            if (!lodestoneHand) return;
        }

        if (showGrip && lodestoneArm && lodestoneForearm)
        {
            // Carry the stone beside the body so the follow camera can see it.
            Vector3 upperArmDirection = Vector3.down + player.right * .52f + player.forward * .18f;
            Vector3 forearmDirection = player.forward + player.right * .34f + Vector3.up * .24f;
            AimBone(lodestoneArm, lodestoneForearm, upperArmDirection, 1f);
            AimBone(lodestoneForearm, lodestoneHand, forearmDirection, 1f);
        }

        if (stone.parent != lodestoneHand) stone.SetParent(lodestoneHand, true);
        Vector3 wrist = lodestoneHand.position;
        Vector3 along = lodestoneForearm ? (wrist - lodestoneForearm.position).normalized : lodestoneHand.up;
        Vector3 palmNormal = Vector3.zero;
        Vector3 center = wrist + along * .005f;
        float width = .0075f;
        if (palmIndex && palmMiddle && palmPinky)
        {
            Vector3 knuckles = (palmIndex.position + palmMiddle.position + palmPinky.position) / 3f;
            Vector3 across = palmIndex.position - palmPinky.position;
            Vector3 fingers = knuckles - wrist;
            if (fingers.sqrMagnitude > .00000001f && across.sqrMagnitude > .00000001f)
            {
                along = fingers.normalized;
                palmNormal = Vector3.Cross(along, across).normalized;
                if (showGrip)
                {
                    Vector3 openPalm = Vector3.ProjectOnPlane(Vector3.up - player.forward * .6f + player.right * .2f, along);
                    float roll = Vector3.SignedAngle(palmNormal, openPalm, along);
                    Quaternion wristRoll = Quaternion.AngleAxis(roll, along);
                    lodestoneHand.rotation = wristRoll * lodestoneHand.rotation;
                    palmNormal = wristRoll * palmNormal;
                }
                width = Mathf.Clamp(across.magnitude, .0035f, .011f);
                center = Vector3.Lerp(wrist, knuckles, .69f) + palmNormal * (width * .52f);
            }
        }

        Quaternion rotation = palmNormal.sqrMagnitude > .1f
            ? Quaternion.LookRotation(along, palmNormal) : lodestoneHand.rotation;
        stone.SetPositionAndRotation(center, rotation);
        // The character's armature scale can differ from the scene scale.
        Quaternion localRotation = stone.localRotation;
        float gripScale = width * 1.42f / .049f;
        stone.localScale = new Vector3(
            gripScale / Mathf.Max(.0001f, lodestoneHand.TransformVector(localRotation * Vector3.right).magnitude),
            gripScale / Mathf.Max(.0001f, lodestoneHand.TransformVector(localRotation * Vector3.up).magnitude),
            gripScale / Mathf.Max(.0001f, lodestoneHand.TransformVector(localRotation * Vector3.forward).magnitude));
        if (!stone.gameObject.activeSelf) stone.gameObject.SetActive(true);
    }

    bool CanReach(Vector3 target, float distance, Collider targetCollider = null)
    {
        if (!player) return false;
        Vector3 offset = target - player.position;
        if (Mathf.Abs(offset.y) > .20f || new Vector2(offset.x, offset.z).sqrMagnitude > distance * distance)
            return false;
        return !Physics.Linecast(player.position + Vector3.up * .10f, target, out var hit, ~0, QueryTriggerInteraction.Ignore)
            || hit.collider == targetCollider;
    }

    int NearbyFragment(float distance)
    {
        if (!lodestoneEquipped || extractingFragment >= 0 || stage != StoryStage.Explore) return -1;
        for (int i = 0; i < hiddenMarks.Length; i++)
        {
            if (!hiddenMarks[i] || (i == FishFragment && !FishClueAvailable)) continue;
            if (i == SkiffFragment && SkiffsReady)
            {
                if (manifestRead && WithinSkiffReach(CargoTouchPoint, distance)) return i;
                continue;
            }
            if (i == FortressFragment && lookoutCover)
            {
                if (lookoutSurveyed && OnFortressLookout() && CanReach(LookoutTouchPoint,distance)) return i;
                continue;
            }
            Vector3 target = i == ObeliskFragment ? ObeliskApproachMark()
                : i == FishFragment ? HiddenSites[FishFragment] - Vector3.up * .04f : hiddenMarks[i].position;
            if (CanReach(target, distance)) return i;
        }
        return -1;
    }

    void RefreshFragmentMarks()
    {
        if (!lodestoneTaken) return;
        int revealed = travel && travel.enabled && !travel.IsMapOpen && !travel.IsMounted
            ? NearbyFragment(RevealDistance) : -1;
        if ((revealed == SkiffFragment && SkiffsReady) || (revealed == FortressFragment && lookoutCover)) revealed = -1;
        if (revealed == ObeliskFragment) hiddenMarks[revealed].position = ObeliskApproachMark();
        for (int i = 0; i < hiddenMarks.Length; i++)
        {
            var mark = hiddenMarks[i];
            if (mark && mark.gameObject.activeSelf != (i == revealed))
                mark.gameObject.SetActive(i == revealed);
        }
    }

    IEnumerator ExtractFragment(int index)
    {
        extractingFragment = index;
        Transform fragment = hiddenFragments[index];
        hiddenMarks[index].gameObject.SetActive(false);
        bool obeliskScene = index == ObeliskFragment && TrySeparateObelisk();
        bool fortressScene = index == FortressFragment && lookoutCover;
        bool fishScene = index == FishFragment && fishShaft != null;
        if (proximityRumbleEnds > 0f)
        {
            StopRumble();
            proximityRumbleEnds = 0f;
        }
        if (obeliskScene) yield return OpenObelisk(fragment.parent);
        else if (fishScene) yield return OpenFishHatch();
        else if (fortressScene) yield return OpenLookoutStone();
        fragment.gameObject.SetActive(true);
        movement.PlayLodestonePulse();
        rumblingGamepad = Gamepad.current;
        rumblingGamepad?.SetMotorSpeeds(.36f, .65f);
        try
        {
            const float riseDuration = .46f;
            for (float elapsed = 0; elapsed < riseDuration; elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f))
            {
                float rise = Ease(elapsed / riseDuration);
                fragment.localPosition = fishScene
                    ? FishColumnInward * Mathf.Lerp(-.006f, .068f, rise) + Vector3.up * .022f * rise
                    : Vector3.up * Mathf.Lerp(-.018f, .085f, rise);
                fragment.localRotation = Quaternion.Euler(15f * rise, 120f * rise, 0);
                yield return null;
            }
        }
        finally
        {
            StopRumble();
        }
        if (fishScene) yield return new WaitForSecondsRealtime(.45f);
        if (fortressScene) yield return new WaitForSecondsRealtime(2.25f);
        RegisterRecoveredFragment(index);
        if (obeliskScene) yield return CloseObelisk();
        else if (fishScene) yield return MoveFishHatch(false);
        else if (fortressScene) yield return MoveLookoutCover(false);
        Destroy(fragment.parent.gameObject);
        extractingFragment = -1;
        if (obeliskScene || fishScene || fortressScene) ResumeExploring();
    }



    void RegisterRecoveredFragment(int index)
    {
        hiddenFragments[index].gameObject.SetActive(false);
        hiddenMarks[index] = null;
        hiddenFragments[index] = null;
        recoveredFragments++;
        if (CanRestorePortrait) room.CloseForReturn();
    }

    Renderer BuildFishPuzzle(Transform baths)
    {
        var renderer = baths ? baths.GetComponent<Renderer>() : null;
        if (!renderer) return null;
        Material marble = null, mosaic = null;
        int marbleSlot = -1;
        var materials = renderer.sharedMaterials;
        for (int slot = 0; slot < materials.Length; slot++)
        {
            var material = materials[slot];
            if (!material) continue;
            if (material.name.StartsWith("Marble", System.StringComparison.OrdinalIgnoreCase))
            {
                marble = material;
                marbleSlot = slot;
            }
            if (material.name.StartsWith("MosaicSea", System.StringComparison.OrdinalIgnoreCase)) mosaic = material;
        }

        fishShaft = FishColumnShaft.Create(baths.GetComponent<MeshFilter>(), marble, marbleSlot, transform, FishColumnCenter);

        var texture = Resources.Load<Texture2D>("ReversedFishTesserae");
        if (!texture || !mosaic) return null;
        fishTesseraMaterial = new Material(mosaic) { name = "MosaicSea Reversed Fish" };
        fishTesseraMaterial.SetTexture("_BaseMap", texture);
        fishTesseraMaterial.SetTextureScale("_BaseMap", Vector2.one);
        fishTesseraMaterial.SetTextureOffset("_BaseMap", Vector2.zero);

        // The patch uses the UV axes of one existing tile, with the height offset kept below a tessera.
        Vector3 origin = new Vector3(34.581444f, .346f, -12.781368f);
        Vector3 u = new Vector3(-.778375f, 0f, .081808f);
        Vector3 v = new Vector3(-.074848f, 0f, -.712070f);
        Vector3 start = origin + u * (343f / 512f) + v * (328f / 512f);
        Vector3 width = u * (136f / 512f);
        Vector3 height = v * (72f / 512f);
        fishTesseraMesh = new Mesh
        {
            name = "Single reversed fish inlay",
            vertices = new[] { start, start + width, start + width + height, start + height },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
            triangles = new[] { 0, 2, 1, 0, 3, 2 }
        };
        fishTesseraMesh.RecalculateNormals();
        var inlay = new GameObject("Reversed fish mosaic inlay");
        inlay.transform.SetParent(transform, false);
        inlay.AddComponent<MeshFilter>().sharedMesh = fishTesseraMesh;
        var inlayRenderer = inlay.AddComponent<MeshRenderer>();
        inlayRenderer.sharedMaterial = fishTesseraMaterial;
        return inlayRenderer;
    }

    IEnumerator OpenFishHatch()
    {
        stage = StoryStage.FishColumn;
        SuspendControls();

        Vector3 forward = -FishColumnInward;
        Quaternion facing = Quaternion.LookRotation(forward);
        Vector3 approach = FishColumnFace + FishColumnInward * .102f;
        Camera shot = Camera.main;
        Vector3 cameraStart = shot ? shot.transform.position : Vector3.zero;
        Quaternion viewStart = shot ? shot.transform.rotation : Quaternion.identity;
        Vector3 closeView = FishColumnFace + FishColumnInward * .32f + facing * Vector3.right * .19f + Vector3.up * .077f;
        Quaternion closeLook = Quaternion.LookRotation(FishColumnFace - closeView);
        movement.SetStoryLocomotion(true);
        float walked = 0f;
        for (float elapsed = 0f; elapsed < .82f; elapsed += Time.unscaledDeltaTime)
        {
            player.rotation = Quaternion.RotateTowards(player.rotation, facing, 560f * Time.unscaledDeltaTime);
            float step = movement.MoveStoryStep(approach, .24f * Time.unscaledDeltaTime);
            if (step > 0f)
            {
                walked += step;
                movement.SampleStoryWalk(walked);
            }
            if (shot)
            {
                float blend = Ease(elapsed / .8f);
                shot.transform.SetPositionAndRotation(Vector3.Lerp(cameraStart, closeView, blend), Quaternion.Slerp(viewStart, closeLook, blend));
            }
            yield return null;
        }
        movement.SetStoryLocomotion(false);
        yield return null;
        movement.FreezeStoryPose(true);
        poseFrozen = true;
        visual = player.Find("Traveler Model");
        if (visual)
        {
            visualRest = visual.localPosition;
            bones = visual.GetComponentsInChildren<Transform>();
        }

        var arm = FindBone("RightArm");
        var elbow = FindBone("RightForeArm");
        var hand = FindBone("RightHand");
        Vector3 pouch = player.position + player.right * .045f + Vector3.up * .079f;
        Vector3 brushPoint = FishColumnFace + FishColumnInward * .015f;
        for (float elapsed = 0f; elapsed < 1.58f; elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f))
        {
            foreach (var pair in standingBones) pair.Key.localRotation = pair.Value;
            float rub = Mathf.Clamp01((elapsed - .55f) / .79f);
            Vector3 target = Vector3.Lerp(pouch, brushPoint, Ease(elapsed / .52f));
            target.y += Mathf.Sin(rub * Mathf.PI * 4f) * Mathf.Sin(rub * Mathf.PI) * .012f;
            if (hand && arm && elbow)
            {
                AimBone(arm, elbow, target - arm.position - Vector3.up * .009f, 1f);
                AimBone(elbow, hand, target - elbow.position, 1f);
            }
            if (elapsed >= .21f)
            {
                PositionLodestoneInPalm();
            }
            yield return null;
        }
        stone.gameObject.SetActive(false);
        yield return MoveFishHatch(true);
    }

    IEnumerator MoveFishHatch(bool open)
    {
        float duration = open ? .76f : 1.18f;
        for (float elapsed = 0f; elapsed < duration; elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f))
        {
            float progress = Ease(elapsed / duration);
            fishShaft.SetOpening(FishColumnInward, open ? progress : 1f - progress);
            yield return null;
        }
        fishShaft.SetOpening(FishColumnInward, open ? 1f : 0f);
    }

    Vector3 ObeliskApproachMark()
    {
        float side = player.position.z >= ObeliskBase.z ? 1f : -1f;
        return ObeliskBase + new Vector3(0f, .004f, side * .075f);
    }

    bool TrySeparateObelisk()
    {
        var world = GameObject.Find("Zeugma_Converted");
        var track = world ? world.transform.Find("Hippodrome") : null;
        if (!track || !track.TryGetComponent(out trackFilter)) return false;

        originalTrack = trackFilter.sharedMesh;
        if (!originalTrack || !originalTrack.isReadable) return false;
        var vertices = originalTrack.vertices;
        var obeliskVertex = new bool[vertices.Length];
        var silhouette = new Bounds(ObeliskBase + Vector3.up * .17f, new Vector3(.074f, .343f, .074f));
        for (int i = 0; i < vertices.Length; i++)
            obeliskVertex[i] = silhouette.Contains(track.TransformPoint(vertices[i]));

        var trackTriangles = new List<int>[originalTrack.subMeshCount];
        var pillarTriangles = new List<int>[originalTrack.subMeshCount];
        int triangleCount = 0;
        for (int slot = 0; slot < originalTrack.subMeshCount; slot++)
        {
            if (originalTrack.GetTopology(slot) != MeshTopology.Triangles) return false;
            var triangles = originalTrack.GetTriangles(slot);
            trackTriangles[slot] = new List<int>(triangles.Length);
            pillarTriangles[slot] = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                bool pillar = obeliskVertex[a] && obeliskVertex[b] && obeliskVertex[c];
                var destination = pillar ? pillarTriangles[slot] : trackTriangles[slot];
                destination.Add(a);
                destination.Add(b);
                destination.Add(c);
                if (pillar) triangleCount++;
            }
        }
        if (triangleCount < 8 || triangleCount > 32)
        {
            Debug.LogWarning("The Hippodrome obelisk did not match the expected mesh.");
            return false;
        }

        trackMesh = Instantiate(originalTrack);
        obeliskMesh = Instantiate(originalTrack);
        for (int slot = 0; slot < originalTrack.subMeshCount; slot++)
        {
            trackMesh.SetTriangles(trackTriangles[slot], slot, false);
            obeliskMesh.SetTriangles(pillarTriangles[slot], slot, false);
        }

        obeliskPivot = new GameObject("Hippodrome obelisk pivot").transform;
        obeliskPivot.SetParent(transform, false);
        obeliskPivot.position = ObeliskBase;
        var pillarObject = new GameObject("Hippodrome obelisk");
        pillarObject.transform.SetParent(track, false);
        pillarObject.transform.SetParent(obeliskPivot, true);
        pillarObject.AddComponent<MeshFilter>().sharedMesh = obeliskMesh;
        pillarObject.AddComponent<MeshRenderer>().sharedMaterials = track.GetComponent<Renderer>().sharedMaterials;
        var pillarCollider = obeliskPivot.gameObject.AddComponent<BoxCollider>();
        pillarCollider.center = Vector3.up * .17f;
        pillarCollider.size = new Vector3(.07f, .34f, .07f);
        trackFilter.sharedMesh = trackMesh;
        if (track.TryGetComponent(out trackCollider)) trackCollider.sharedMesh = trackMesh;
        Physics.SyncTransforms();
        return true;
    }

    IEnumerator OpenObelisk(Transform fragmentRoot)
    {
        stage = StoryStage.Obelisk;
        SuspendControls();

        float side = player.position.z >= ObeliskBase.z ? 1f : -1f;
        Vector3 stand = ObeliskBase + new Vector3(0f, 0f, side * .142f);
        Vector3 forward = Vector3.forward * -side;
        Quaternion facePillar = Quaternion.LookRotation(forward);
        var shot = Camera.main;
        Vector3 cameraStart = shot ? shot.transform.position : Vector3.zero;
        Quaternion viewStart = shot ? shot.transform.rotation : Quaternion.identity;
        Vector3 closeView = ObeliskBase + new Vector3(.29f, .165f, side * .34f);
        Quaternion closeLook = Quaternion.LookRotation(ObeliskBase + Vector3.up * .045f - closeView);
        movement.SetStoryLocomotion(true);
        float walked = 0f;
        for (float elapsed = 0f; elapsed < .95f; elapsed += Time.unscaledDeltaTime)
        {
            player.rotation = Quaternion.RotateTowards(player.rotation, facePillar, 540f * Time.unscaledDeltaTime);
            walked += movement.MoveStoryStep(stand, .26f * Time.unscaledDeltaTime);
            if (walked > .001f) movement.SampleStoryWalk(walked);
            if (shot)
            {
                float blend = Ease(elapsed / .90f);
                shot.transform.SetPositionAndRotation(Vector3.Lerp(cameraStart, closeView, blend),
                    Quaternion.Slerp(viewStart, closeLook, blend));
            }
            yield return null;
        }
        movement.SetStoryLocomotion(false);
        yield return null;
        movement.FreezeStoryPose(true);
        poseFrozen = true;
        visual = player.Find("Traveler Model");
        if (visual)
        {
            visualRest = visual.localPosition;
            bones = visual.GetComponentsInChildren<Transform>();
        }

        var arm = FindBone("RightArm");
        var elbow = FindBone("RightForeArm");
        var hand = FindBone("RightHand");
        Vector3 brushPoint = ObeliskBase + new Vector3(0f, .047f, side * .036f);
        Vector3 pouch = player.position + player.right * .047f + Vector3.up * .077f;
        const float actionDuration = 2.8f;
        for (float elapsed = 0; elapsed < actionDuration; elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f))
        {
            foreach (var pair in standingBones) pair.Key.localRotation = pair.Value;
            float reach = Ease(elapsed / .55f);
            Vector3 target = Vector3.Lerp(pouch, brushPoint, reach);
            float rub = Mathf.Clamp01((elapsed - .55f) / .9f);
            target.x += Mathf.Sin(rub * Mathf.PI * 4f) * .015f * Mathf.Sin(rub * Mathf.PI);
            if (hand && arm && elbow)
            {
                AimBone(arm, elbow, target - arm.position - Vector3.up * .013f, 1f);
                AimBone(elbow, hand, target - elbow.position, 1f);
            }
            if (elapsed > .24f)
            {
                PositionLodestoneInPalm();
            }
            float open = Ease((elapsed - 1.45f) / 1.25f);
            SetObeliskOpening(open);
            yield return null;
        }
        stone.gameObject.SetActive(false);
        SetObeliskOpening(1f);
        fragmentRoot.position = ObeliskBase;
        Box(fragmentRoot, "Opened mosaic recess", Vector3.up * .002f, new Vector3(.064f, .002f, .059f),
            MakeMaterial(new Color(.09f, .065f, .045f)));
        Physics.SyncTransforms();
    }

    IEnumerator CloseObelisk()
    {
        const float closeDuration = 2.5f;
        for (float elapsed = 0f; elapsed < closeDuration; elapsed += Mathf.Min(Time.unscaledDeltaTime, .05f))
        {
            SetObeliskOpening(1f - Ease(elapsed / closeDuration));
            yield return null;
        }
        SetObeliskOpening(0f);
        Physics.SyncTransforms();
    }

    void SetObeliskOpening(float open)
    {
        obeliskPivot.SetPositionAndRotation(ObeliskBase + new Vector3(-.14f * open, .026f * open, 0f),
            Quaternion.AngleAxis(105f * open, Vector3.up));
    }

    void StopRumble()
    {
        if (rumblingGamepad != null && rumblingGamepad.added) rumblingGamepad.SetMotorSpeeds(0, 0);
        rumblingGamepad = null;
    }

    void SuspendControls()
    {
        controlsSuspended = true;
        movement.enabled = false;
        travel.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    IEnumerator PlayChestScene()
    {
        stage = StoryStage.Scene;
        SuspendControls();
        visual = player.Find("Traveler Model");
        if (visual)
        {
            visualRest = visual.localPosition;
            bones = visual.GetComponentsInChildren<Transform>();
            hips = FindBone("Hips");
        }

        storyDistance = 0;
        movement.SetStoryLocomotion(true);
        yield return WalkTo(PoseidonHouse.Point(0,.126f,PoseidonHouse.FloorLift));
        yield return WalkTo(PoseidonHouse.ChairAisle);
        room.SetChairCollidable(false);
        yield return WalkTo(PoseidonHouse.Seat);
        movement.SetStoryLocomotion(false);
        seatRotation = Quaternion.LookRotation(PoseidonHouse.Right);
        Quaternion startFacing = player.rotation;
        for (float elapsed = 0; elapsed < .22f && !skipScene; elapsed += Time.unscaledDeltaTime)
        {
            player.rotation = Quaternion.Slerp(startFacing, seatRotation, elapsed / .22f);
            yield return null;
        }
        player.rotation = seatRotation;
        yield return null;
        movement.FreezeStoryPose(true);
        poseFrozen = true;
        SetSeatedCamera();

        for (float elapsed = 0; elapsed < 2.35f && !skipScene; elapsed += Time.unscaledDeltaTime)
        {
            float sit = Ease(elapsed / .70f);
            float open = Ease((elapsed - .8f) / .60f);
            float lift = Ease((elapsed - 1.46f) / .63f);
            lid.localRotation = Quaternion.Euler(open * 85f, 0, 0);
            Vector3 paperTarget = LiftLetter(lift);
            float reach = Ease((elapsed - .72f) / .28f);
            PoseSeated(sit, Vector3.Lerp(lid.parent.TransformPoint(new Vector3(0,.48f,-.24f)), paperTarget, lift), reach);
            yield return null;
        }

        lid.localRotation = Quaternion.Euler(85f, 0, 0);
        PoseSeated(1f, LiftLetter(1f), 1f);
        stage = StoryStage.Letter;
    }

    IEnumerator WalkTo(Vector3 target, bool followWithCamera = true)
    {
        float remaining = Vector3.ProjectOnPlane(target-player.position, Vector3.up).magnitude;
        float timeout = remaining / StoryWalkSpeed + .75f;
        for (float elapsed = 0; elapsed < timeout && !skipScene; elapsed += Time.unscaledDeltaTime)
        {
            var direction = Vector3.ProjectOnPlane(target-player.position, Vector3.up);
            if (direction.sqrMagnitude < .000004f) yield break;
            player.rotation = Quaternion.RotateTowards(player.rotation, Quaternion.LookRotation(direction), 720f * Time.unscaledDeltaTime);
            storyDistance += movement.MoveStoryStep(target, StoryWalkSpeed * Time.unscaledDeltaTime);
            movement.SampleStoryWalk(storyDistance);
            if (followWithCamera) SetWalkingCamera();
            yield return null;
        }

        // A skipped scene jumps directly to the next shot. The regular walk always uses collision.
        if (skipScene) player.position = target;
    }

    void SetWalkingCamera()
    {
        if (!Camera.main) return;
        float side = Vector3.Dot(player.position - PoseidonDoor, PoseidonHouse.Right);
        Vector3 position = PoseidonHouse.Point(Mathf.Max(.16f, side-.165f), .279f, .176f);
        Vector3 target = player.position + PoseidonHouse.Right * .08f + Vector3.up * .08f;
        Camera.main.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target-position));
    }

    void SetSeatedCamera()
    {
        if (!Camera.main) return;
        Vector3 position = PoseidonHouse.Point(.30f,.063f,.173f);
        Vector3 target = PoseidonHouse.Point(.458f,.211f,.109f);
        Camera.main.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target-position));
    }

    Transform FindBone(string suffix)
    {
        if (bones == null) return null;
        foreach (var bone in bones)
            if (bone.name.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase)) return bone;
        return null;
    }

    void AimBone(Transform bone, Transform tip, Vector3 direction, float weight)
    {
        if (!bone || !tip || direction.sqrMagnitude < .0000001f) return;
        if (!standingBones.ContainsKey(bone)) standingBones.Add(bone, bone.localRotation);
        Vector3 original = tip.position - bone.position;
        if (original.sqrMagnitude < .0000001f) return;
        var target = Quaternion.FromToRotation(original, direction) * bone.rotation;
        bone.rotation = Quaternion.Slerp(bone.rotation, target, weight);
    }

    Vector3 LiftLetter(float lift)
    {
        Vector3 start = lid.parent.TransformPoint(new Vector3(0,.095f,-.02f));
        Vector3 end = room ? PoseidonHouse.Point(.467f,.207f,PoseidonHouse.FloorLift+.108f)
            : lid.parent.TransformPoint(new Vector3(0,.60f,-.34f));
        letter.position = Vector3.Lerp(start, end, lift) + Vector3.up * (.045f * Mathf.Sin(lift*Mathf.PI));
        letter.localRotation = Quaternion.Euler(-38f * lift, 0, 0);
        return letter.position;
    }

    void PoseSeated(float sit, Vector3 paperTarget, float reach)
    {
        if (!visual) return;
        foreach (var pair in standingBones) pair.Key.localRotation = pair.Value;
        visual.localPosition = visualRest;
        if (hips)
        {
            var chairHip = PoseidonHouse.Seat + Vector3.up * (PoseidonHouse.ChairSeatHeight + .010f);
            visual.position += (chairHip - hips.position) * sit;
        }
        else visual.localPosition -= Vector3.up * (.031f * sit);

        foreach (string side in BodySides)
        {
            var thigh = FindBone(side + "UpLeg");
            var shin = FindBone(side + "Leg");
            var foot = FindBone(side + "Foot");
            var toe = FindBone(side + "ToeBase");
            AimBone(thigh, shin, player.forward - Vector3.up * .07f, sit);
            AimBone(shin, foot, -Vector3.up - player.forward * .25f, sit);
            AimBone(foot, toe, player.forward, sit);

            var arm = FindBone(side + "Arm");
            var elbow = FindBone(side + "ForeArm");
            var hand = FindBone(side + "Hand");
            if (!arm || !elbow || !hand) continue;
            Vector3 handTarget = paperTarget + player.right * (side == "Left" ? -.014f : .014f);
            AimBone(arm, elbow, handTarget-arm.position-Vector3.up*.024f, reach*.85f);
            AimBone(elbow, hand, handTarget-elbow.position, reach);
        }
    }

    void ContinueStory()
    {
        if (stage != StoryStage.Letter) return;
        if (collected) { ResumeExploring(); return; }
        stage = StoryStage.Fragments;
        letter.gameObject.SetActive(false);
        StartCoroutine(RevealFragments());
    }

    static Vector3 FragmentPosition(int index, float rise)
    {
        Vector3 bottom = new Vector3((index%2-.5f)*.26f,.12f,(index/2-.5f)*.15f);
        Vector3 above = new Vector3((index-1.5f)*.20f,.95f,-.25f);
        return Vector3.Lerp(bottom, above, rise);
    }

    IEnumerator RevealFragments()
    {
        foreach (var piece in fragments) piece.gameObject.SetActive(true);
        const float revealDuration = 1.2f;
        const float displayDuration = 3.5f;
        for (float elapsed = 0; elapsed < revealDuration + displayDuration; elapsed += Time.unscaledDeltaTime)
        {
            for (int i=0; i<fragments.Length; i++)
            {
                float rise = Ease((elapsed-i*.075f)/.55f);
                fragments[i].localPosition = FragmentPosition(i,rise);
                fragments[i].localRotation = Quaternion.Euler(22f*rise, elapsed*53f, 7f*rise);
            }
            yield return null;
        }
        foreach (var piece in fragments) piece.gameObject.SetActive(false);
        if (room)
        {
            foreach (var pair in standingBones)
                if (pair.Key) pair.Key.localRotation = pair.Value;
            standingBones.Clear();
            if (visual) visual.localPosition = visualRest;
            movement.FreezeStoryPose(false);
            poseFrozen = false;
            skipScene = false;
            movement.SetStoryLocomotion(true);
            yield return WalkTo(PoseidonHouse.ChairAisle,false);
            movement.SetStoryLocomotion(false);
            room.SetChairCollidable(true);
        }

        collected = true;
        if (stone)
        {
            boxMark.gameObject.SetActive(true);
            ResumeExploring();
        }
        else stage = StoryStage.Guide;
    }

    static float Ease(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));

    void ResumeExploring()
    {
        stage = StoryStage.Explore;
        RestoreControls();
    }

    void CloseInventory()
    {
        if (stage != StoryStage.Inventory) return;
        stage = stageBeforeInventory;
        RestoreControls();
    }

    int OwnedFragments()
    {
        if (!collected) return 0;

        int owned = (1 << fragments.Length) - 1;
        if (lodestoneTaken)
            for (int i = 0; i < hiddenFragments.Length; i++)
                if (!hiddenFragments[i]) owned |= 1 << (fragments.Length + i);
        return owned;
    }

    void RestoreControls()
    {
        if (!controlsSuspended) return;
        controlsSuspended = false;
        foreach (var pair in standingBones)
            if (pair.Key) pair.Key.localRotation = pair.Value;
        standingBones.Clear();
        if (visual) visual.localPosition = visualRest;
        if (movement)
        {
            if (poseFrozen) movement.FreezeStoryPose(false);
            movement.enabled = true;
        }
        poseFrozen = false;
        if (travel) travel.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    GUIStyle bodyStyle, headingStyle, objectiveStyle, shortcutStyle;

    void OnGUI()
    {
        if (!player || !lid) return;
        if (SkiffPanelOpen) { DrawSkiffPanel(); return; }
        if (stage == StoryStage.Portrait) { DrawPortraitRestoration(); return; }
        if (SkiffAnimating || stage == StoryStage.FortressReveal) return;
        if (stage == StoryStage.Inventory)
        {
            inventory ??= new QuestInventoryView();
            bool close = inventory.Draw(OwnedFragments(), (collected ? fragments.Length : 0) + recoveredFragments,
                lodestoneTaken, lodestoneEquipped, out bool toggleLodestone);
            if (toggleLodestone)
            {
                lodestoneEquipped = !lodestoneEquipped;
                CloseInventory();
            }
            else if (close) CloseInventory();
            return;
        }
        if (stage == StoryStage.Scene)
        {
            if (GUI.Button(new Rect(Screen.width-155,Screen.height-52,135,34), "Skip scene")) skipScene = true;
            return;
        }
        if (stage == StoryStage.Letter || stage == StoryStage.StoneNote || stage == StoryStage.Guide)
        {
            DrawStoryPanel(stage == StoryStage.Guide);
            return;
        }
        if (stage == StoryStage.Fragments || stage == StoryStage.StonePickup ||
            stage == StoryStage.Obelisk || stage == StoryStage.FishColumn) return;
        if (travel && travel.IsMapOpen) return;

        string objective = room ? room.IsOpen ? "Objective: Find your father's chest"
            : "Objective: Find the House of Poseidon (P on the map)"
            : "Objective: Find your father's inheritance chest";
        if (collected)
        {
            string mosaic = $"Mosaic: {4 + recoveredFragments}/8";
            objective = !stone ? mosaic + "  •  Search notes: J"
                : !lodestoneTaken ? "Objective: Find the marked box  •  Search notes: J"
                : PortraitRestored ? "The Zeugma portrait is restored"
                : CanRestorePortrait ? "Objective: Return to the House of Poseidon (P) and restore the portrait"
                : mosaic + "  •  Find the missing fragments  •  Search notes: J";
        }

        DrawQuestHud(objective);

        if (!travel || travel.IsMounted) return;
        DrawBoxArrow();
        if (DrawSkiffHUD() || DrawLookoutHint()) return;
        if (NearStoneTarget)
            GUI.Box(new Rect(Screen.width/2-115,Screen.height-125,230,35), "Take lodestone: E");
        else if (NearbyFragment(InteractDistance) >= 0)
            GUI.Box(new Rect(Screen.width/2-115,Screen.height-125,230,35), "Use lodestone: E");
        else if (NearbyFragment(RevealDistance) >= 0)
            GUI.Box(new Rect(Screen.width/2-115,Screen.height-125,230,35), "The lodestone is reacting");
        else if (NearChest)
            GUI.Box(new Rect(Screen.width/2-115,Screen.height-125,230,35),
                CanRestorePortrait ? (PortraitRestored ? "Read father's final letter: E" : "Restore the portrait: E")
                    : collected ? "Read father's letter: E" : "Open chest: E");
    }

    void DrawQuestHud(string objective)
    {
        if (objectiveStyle == null)
        {
            objectiveStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0,0,0,0)
            };
            objectiveStyle.normal.textColor = Color.white;
            shortcutStyle = new GUIStyle(objectiveStyle) { alignment = TextAnchor.MiddleCenter };
        }

        var inventoryRect = new Rect(Screen.width-164f,16f,148f,35f);
        MapAndHorseController.DrawHudPlate(inventoryRect);
        GUI.Label(inventoryRect,"Inventory I",shortcutStyle);

        const float padding = 11f;
        float maxTextWidth = Mathf.Max(1f,inventoryRect.x-28f-padding*2f);
        float textWidth = Mathf.Min(objectiveStyle.CalcSize(new GUIContent(objective)).x,maxTextWidth);
        float objectiveHeight = objectiveStyle.CalcHeight(new GUIContent(objective),textWidth+1f);
        bool showLodestone = lodestoneTaken && recoveredFragments < hiddenFragments.Length;
        var plate = new Rect(16f,16f,textWidth+padding*2f+1f,objectiveHeight+(showLodestone ? 22f : 0f)+padding*2f);
        MapAndHorseController.DrawHudPlate(plate);
        GUI.Label(new Rect(plate.x+padding,plate.y+padding,textWidth+1f,objectiveHeight),objective,objectiveStyle);
        if (showLodestone)
            GUI.Label(new Rect(plate.x+padding,plate.y+padding+objectiveHeight,textWidth+1f,22f),
                lodestoneEquipped ? "Lodestone: held" : "Take out lodestone: I",objectiveStyle);
    }

    bool TryGetBoxArrowPosition(Camera camera, out Vector3 screen)
    {
        screen = Vector3.zero;
        if (!camera || !collected || lodestoneTaken || !boxMark || !boxMark.gameObject.activeInHierarchy)
            return false;
        if (Vector3.Dot(player.position - PoseidonDoor, PoseidonHouse.Forward) <= .075f ||
            !CanReach(boxMark.position, .95f)) return false;

        screen = camera.WorldToScreenPoint(boxMark.position + Vector3.up * .008f);
        return screen.z > camera.nearClipPlane && screen.x > 16f && screen.x < Screen.width - 16f
            && screen.y > 16f && screen.y < Screen.height - 16f;
    }

    void DrawBoxArrow()
    {
        if (Event.current.type != EventType.Repaint || !TryGetBoxArrowPosition(Camera.main, out var screen)) return;
        boxArrow ??= CreateBoxArrow();

        float pulse = .5f + .5f * Mathf.Cos(Time.unscaledTime * 5.4f);
        float height = Mathf.Clamp(Screen.height * .063f, 34f, 64f);
        float width = height * .57f;
        float bottom = Screen.height - screen.y - 3f - 4f * pulse;
        var position = new Rect(screen.x - width * .5f, bottom - height, width, height);
        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(.16f, 1f, pulse));
        GUI.DrawTexture(position, boxArrow);
        GUI.color = previous;
    }

    static Texture2D CreateBoxArrow()
    {
        const int width = 32;
        const int height = 56;
        var pixels = new Color32[width * height];
        bool Inside(int x, int y)
        {
            if (y < 3 || y >= height - 3) return false;
            float offset = Mathf.Abs(x - (width - 1) * .5f);
            return y < 23 ? offset < (y - 2) * .63f : offset < 3.6f;
        }

        var fill = new Color32(255, 205, 88, 255);
        var outline = new Color32(45, 25, 14, 255);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (Inside(x, y)) pixels[y * width + x] = fill;
            else if (Inside(x - 2, y) || Inside(x + 2, y) || Inside(x, y - 2) || Inside(x, y + 2))
                pixels[y * width + x] = outline;
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    internal void ReturnToClueNotes()
    {
        if (stage != StoryStage.Explore) return;
        SuspendControls();
        stage = StoryStage.Guide;
    }

    void DrawStoryPanel(bool guide)
    {
        bodyStyle ??= new GUIStyle(GUI.skin.label) { fontSize=15, wordWrap=true, alignment=TextAnchor.UpperLeft };
        headingStyle ??= new GUIStyle(bodyStyle) { fontSize=20, fontStyle=FontStyle.Bold };
        bool stoneNote = stage == StoryStage.StoneNote;
        bool stoneGuide = guide && stone && !lodestoneTaken;
        float width = Mathf.Min(600f, Screen.width-30f);
        float height = Mathf.Min(guide && !stoneGuide ? 363f : 295f, Screen.height-24f);
        var panel = new Rect((Screen.width-width)*.5f,(Screen.height-height)*.5f,width,height);
        Color previous = GUI.color;
        GUI.color = new Color(.13f,.091f,.063f,.98f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = previous;

        float x = panel.x+20;
        float bodyWidth = panel.width-40;
        string title = stoneGuide || stoneNote ? "THE LODESTONE"
            : guide ? "THE FOUR MISSING FRAGMENTS" : "A LETTER FROM YOUR FATHER";
        GUI.Label(new Rect(x,panel.y+15,bodyWidth,32),title,headingStyle);
        if (stoneNote)
        {
            const string instructions = "My child,\n\nThe lodestone reacts to all four missing mosaic fragments. Take it out of your inventory (I) and carry it in your hand. It will tremble near a hidden piece. Press E at the mark to draw the fragment out.\n\n— Father";
            DrawScrollText(instructions, panel, ref stoneNoteScroll);
        }
        else if (stoneGuide)
        {
            const string clue = "Look for the marked wooden box on the shelf beside my chest. The lodestone is inside.";
            DrawScrollText(clue, panel, ref guideScroll);
        }


        else if (guide)
        {
            for (int i = 0; i < fragments.Length; i++)
            {
                ZeugmaMosaic.DrawPiece(new Rect(x+i*28,panel.y+49,19,30),i);
            }
            GUI.color = previous;
            GUI.Label(new Rect(x+124,panel.y+56,bodyWidth-124,25), $"{4 + recoveredFragments} collected  •  {4 - recoveredFragments} missing",bodyStyle);
            float clueAreaHeight = Mathf.Max(30f, panel.height-142f);
            var clueArea = new Rect(x,panel.y+93,bodyWidth,clueAreaHeight);
            bool openClueMap = false, openManifest = false;
            guideScroll = GUI.BeginScrollView(clueArea,guideScroll,new Rect(0,0,bodyWidth-20,4*48));
            for (int i=0;i<Clues.Length;i++)
            {
                string clue = i == SkiffFragment && SkiffsReady ? SkiffClue : Clues[i];
                if (i == FortressFragment && !lookoutCover)
                    clue = "8. Hilltop Fortress — Search the courtyard at the end of the uphill path.";
                if (room && lodestoneTaken && !hiddenFragments[i]) clue += "  [Recovered]";
                else if (room && i == FishFragment && !FishClueAvailable) clue = "6. Recover the first fragment to read this clue.";
                bool hasMap = i == FishFragment && FishClueAvailable && travel;
                bool hasManifest = i == SkiffFragment && manifestRead;
                float lineWidth = bodyWidth - 23;
                GUI.Label(new Rect(0,i*48,hasMap || hasManifest ? lineWidth - 106f : lineWidth,44), clue, bodyStyle);
                var button = new Rect(lineWidth - 96f,i*48-3f,94f,28f);
                if (hasMap && GUI.Button(button, "Quest Map")) openClueMap = true;
                if (hasManifest && GUI.Button(button, "Boat note")) openManifest = true;
            }
            GUI.EndScrollView();
            if (openManifest) { ShowManifestFromGuide(); return; }
            if (openClueMap)
            {
                ResumeExploring();
                travel.OpenFishClueMap();
                return;
            }
        }
        else
        {
            string text = "My child,\n\nThe men who wanted the Gypsy Girl shipped away have called me a thief. They came to my door before dawn. " +
                "I have hidden the portrait in eight pieces so they cannot take it. Four are in this chest. My notes will help you find the rest.";
            text += stone ? " Take my lodestone from the marked box. A note there explains what it can do."
                : " My search notes will show you where to look.";
            text += "\n\nBring them back here and restore her face. I hid the original shipping record in the frame. The clerk's seal will tell you who ordered it.\n\n— Father";
            DrawScrollText(text, panel, ref letterScroll);
        }

        if (GUI.Button(new Rect(panel.xMax-156,panel.yMax-42,136,30), guide ? "Start the search" : "Continue"))
        {
            if (stoneNote) stage = StoryStage.Guide;
            else if (guide) ResumeExploring();
            else ContinueStory();
        }
    }

    void DrawScrollText(string text, Rect panel, ref Vector2 scroll)
    {
        var area = new Rect(panel.x+20,panel.y+54,panel.width-40,Mathf.Max(30f,panel.height-105f));
        float textWidth = area.width-20;
        float textHeight = bodyStyle.CalcHeight(new GUIContent(text),textWidth);
        scroll = GUI.BeginScrollView(area,scroll,new Rect(0,0,textWidth,textHeight));
        GUI.Label(new Rect(0,0,textWidth,textHeight),text,bodyStyle);
        GUI.EndScrollView();
    }

    Vector2 letterScroll, guideScroll, stoneNoteScroll;

    void OnDisable() => StopRumble();

    void OnDestroy()
    {
        RestoreControls();
        if (trackFilter && trackMesh && trackFilter.sharedMesh == trackMesh) trackFilter.sharedMesh = originalTrack;
        if (trackCollider && trackMesh && trackCollider.sharedMesh == trackMesh) trackCollider.sharedMesh = originalTrack;
        if (trackMesh) Destroy(trackMesh);
        if (obeliskMesh) Destroy(obeliskMesh);
        inventory?.Dispose();
        if (boxArrow) Destroy(boxArrow);
        if (stone) Destroy(stone.gameObject);
        if (stoneMesh) Destroy(stoneMesh);
        if (portraitSurface) Destroy(portraitSurface);
        DisposeLookoutStone();
        fishShaft?.Dispose();
        if (fishTesseraMesh) Destroy(fishTesseraMesh);
        if (fishTesseraMaterial) Destroy(fishTesseraMaterial);
        decoyHatch?.Dispose();
        cargoHatch?.Dispose();
        if (skiffClick) Destroy(skiffClick);
        if (skiffRelease) Destroy(skiffRelease);
        foreach (var material in chestMaterials) Destroy(material);
    }
}

