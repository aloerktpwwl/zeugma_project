using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Animations;

public sealed class TravelerController : MonoBehaviour
{
    const float ScaleFactor = 0.12f;
    public const float CharacterSizeMultiplier = 0.8f;
    const float CharacterScale = ScaleFactor * CharacterSizeMultiplier;
    internal const float LodestonePulseDuration = .46f;
    float lodestonePulseRemaining, lodestonePulseStrength;
    CharacterController controller;
    internal const float MountedSpeed = 6.8f;
    const float MountedSprintMultiplier = 1.75f;
    MapAndHorseController mapAndHorse;
    internal PoseidonHouse PoseidonRoom { get; private set; }
    internal bool OpeningActive { get; private set; }
    Transform visual, cameraTransform, worldTransform;
    MeshRenderer riverRenderer;
    Material riverMaterial, originalRiverMaterial;
    static readonly int WaderProperty = Shader.PropertyToID("_Wader");
    float verticalSpeed, yaw, pitch = 18f;
    Vector3 planarVelocity;
    PlayableGraph graph;
    AnimationPlayableOutput animationOutput;
    AnimationClipPlayable activePlayable, previousPlayable;
    AnimationMixerPlayable mixer;
    float fadeTime;
    AnimationClip idle, walk, run, crouchWalk, playing;
    AnimationClip jump;
    Transform animationRoot;
    Vector3 animationRootRest;
    bool jumping;
    bool fadingFromJump;
    float jumpElapsed;
    bool mixamoReady;

    void OnEnable()
    {
        if (!Application.isPlaying) return;
        var world=GameObject.Find("Zeugma_Converted");
        if (world)
        {
            HippodromeEntrance.Initialize(world);
            SetupRiver(world);
        }
    }

    internal static TravelerController CreatePlayer(bool opening = false)
    {
        if (FindFirstObjectByType<TravelerController>() is { } existing) return existing;
        var world = GameObject.Find("Zeugma_Converted");
        var prefab = Resources.Load<GameObject>("ErkekGezgin");
        if (world == null || prefab == null || Camera.main == null)
        { Debug.LogWarning("The traveler prefab, Zeugma world, or main camera was not found."); return null; }
        Transform river = RiverSurface(world);
        foreach (var mf in world.GetComponentsInChildren<MeshFilter>())
            if (mf.transform != river && mf.sharedMesh && !mf.GetComponent<Collider>())
                mf.gameObject.AddComponent<MeshCollider>();
        Physics.SyncTransforms();
        HippodromeEntrance.Initialize(world);
        var bounds = new Bounds(world.transform.position, Vector3.zero);
        foreach (var r in world.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
        var start = bounds.center + Vector3.up * (bounds.extents.y + 10f);
        if (Physics.Raycast(start, Vector3.down, out var hit, bounds.size.y + 100f)) start = hit.point + Vector3.up * .01f;
        var player = new GameObject("Traveler Player");
        player.transform.position = start;
        if (opening && world.scene.name == "Blender_Karsilastirma")
        {
            // Inside the Zeugma end of the Stone Bridge, facing the street into the city.
            var entrance = new Vector3(-6.64f, 2.5f, -12f);
            if (Physics.Raycast(entrance, Vector3.down, out var ground, 4f))
            {
                player.transform.position = ground.point + Vector3.up * .003f;
                player.transform.rotation = Quaternion.LookRotation(Vector3.left);
            }
        }
        var movement = player.AddComponent<TravelerController>();
        movement.OpeningActive = opening;
        movement.yaw = player.transform.eulerAngles.y;
        return movement;
    }
    static Transform RiverSurface(GameObject world)
    {
        return world.scene.name == "Blender_Karsilastirma" ? world.transform.Find("Water") : null;
    }

    void SetupRiver(GameObject world)
    {
        Transform surface = RiverSurface(world);
        if (!surface) return;
        if (surface.TryGetComponent<MeshCollider>(out var surfaceCollider))
            surfaceCollider.enabled = false; // The terrain under the water supports the character.

        if (riverMaterial || !surface.TryGetComponent(out riverRenderer)) return;
        Shader shader = Resources.Load<Shader>("ZeugmaRiverWater");
        if (!shader) return;
        originalRiverMaterial = riverRenderer.sharedMaterial;
        riverMaterial = new Material(shader) { name = "Euphrates Shallow Water" };
        riverRenderer.sharedMaterial = riverMaterial;
    }

    void Start()
    {
        controller = gameObject.AddComponent<CharacterController>();
        controller.height = 1.75f * CharacterScale; controller.radius = .3f * CharacterScale;
        controller.center = Vector3.up * controller.height * .5f; controller.stepOffset = .25f * CharacterScale;
        controller.skinWidth = .03f * CharacterScale; controller.minMoveDistance = 0;
        visual = Instantiate(Resources.Load<GameObject>("ErkekGezgin"), transform).transform;
        visual.name = "Traveler Model"; visual.localScale = Vector3.one * CharacterScale;
        foreach (var bone in visual.GetComponentsInChildren<Transform>())
            if (bone.name == "mixamorig:Root") { animationRoot=bone; animationRootRest=bone.localPosition; break; }
        foreach (var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
        ApplyMaterials();
        var animator = visual.GetComponent<Animator>();
        if (!animator) animator = visual.gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        foreach (var clip in Resources.LoadAll<AnimationClip>("ErkekGezgin"))
        {
            Debug.Log("Traveler animation: " + clip.name);
            if (clip.name.Contains("CrouchWalk")) crouchWalk = clip;
            else if (clip.name.Contains("Idle")) idle = clip;
            else if (clip.name.Contains("Walk")) walk = clip;
            else if (clip.name.Contains("Run")) run = clip;
        }
        var mi=MixamoClip("Neutral Idle"); var mw=MixamoClip("Walking");
        var mr=MixamoClip("Running"); var mc=MixamoClip("Crouched Walking");
        jump=MixamoClip("Unarmed Jump");
        mixamoReady=mi && mw && mr && mc;
        // The neutral Mixamo idle shifts the weight sideways. Keep the original
        // upright idle while using Mixamo for movement and crouching.
        if (mixamoReady) { if (!idle) idle=mi; walk=mw; run=mr; crouchWalk=mc; Debug.Log("Mixamo movement animations loaded; upright idle selected."); }
        else Debug.LogWarning("Mixamo animations missing; using previous character animations.");
        if (!idle || !walk || !run) Debug.LogWarning("Some traveler animations could not be loaded.");
        graph = PlayableGraph.Create("Traveler Animations");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        animationOutput = AnimationPlayableOutput.Create(graph, "Animation", animator);
        mixer = AnimationMixerPlayable.Create(graph, 2);
        animationOutput.SetSourcePlayable(mixer); graph.Play();
        Play(idle);
        mapAndHorse = gameObject.AddComponent<MapAndHorseController>();
        cameraTransform = Camera.main.transform;
        Camera.main.nearClipPlane = 0.01f;
        var world = GameObject.Find("Zeugma_Converted");
        worldTransform = world ? world.transform : null;
        if (world && world.scene.name == "Blender_Karsilastirma")
        {
            PoseidonRoom = new GameObject("Poseidon House Interior").AddComponent<PoseidonHouse>();
            PoseidonRoom.Build(transform, world.transform);
        }
        if (!OpeningActive) CompleteOpening();
    }
    internal void CompleteOpening()
    {
        OpeningActive = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    AnimationClip MixamoClip(string name)
    {
        foreach (var clip in Resources.LoadAll<AnimationClip>("Mixamo/"+name))
        {
            Debug.Log("Mixamo clip " + name + ": " + clip.name);
            if (clip.name.ToLowerInvariant().Contains("mixamo.com")) return clip;
        }
        return null;
    }
    void ApplyMaterials()
    {
        var shader=Shader.Find("Universal Render Pipeline/Lit"); if (!shader) return;
        var skin=Resources.Load<Texture2D>("GezginTen"); var eyes=Resources.Load<Texture2D>("GezginGoz");
        foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
        {
            var name=renderer.gameObject.name;
            var mat=new Material(shader);
            if (name.Contains("low-poly")) { if (eyes) mat.SetTexture("_BaseMap",eyes); }
            else if (name=="Human") { if (skin) mat.SetTexture("_BaseMap",skin); }
            else if (name.Contains("Pantolon")) mat.SetColor("_BaseColor",new Color(.105f,.085f,.065f));
            else if (name.Contains("Kemer") || name.Contains("Cizme")) mat.SetColor("_BaseColor",new Color(.16f,.075f,.035f));
            else mat.SetColor("_BaseColor",new Color(.23f,.19f,.14f));
            var materials=renderer.sharedMaterials;
            for (int i=0;i<materials.Length;i++) materials[i]=mat;
            renderer.materials=materials;
        }
    }
    void Play(AnimationClip clip)
    {
        if (!clip || clip == playing || !graph.IsValid()) return;
        fadingFromJump = playing == jump && jump != null;
        if (previousPlayable.IsValid()) previousPlayable.Destroy();
        mixer.DisconnectInput(0); mixer.DisconnectInput(1);
        previousPlayable = activePlayable;
        activePlayable = AnimationClipPlayable.Create(graph, clip);
        activePlayable.SetDuration(double.PositiveInfinity);
        if (previousPlayable.IsValid()) graph.Connect(previousPlayable, 0, mixer, 0);
        graph.Connect(activePlayable, 0, mixer, 1);
        fadeTime = previousPlayable.IsValid() ? 0 : 1;
        mixer.SetInputWeight(0, 1-fadeTime); mixer.SetInputWeight(1, fadeTime);
        playing = clip;
    }
    void Update()
    {
        if (OpeningActive) return;
        var kb = Keyboard.current; var mouse = Mouse.current; if (kb == null) return;
        if (mapAndHorse != null && (mapAndHorse.IsMapOpen || kb.cKey.wasPressedThisFrame)) return;
        bool canUseMouseLook = mouse != null && (!mapAndHorse || !mapAndHorse.UsingMiniMapPointer);
        if (canUseMouseLook && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (canUseMouseLook && Cursor.lockState == CursorLockMode.Locked)
        { var d=mouse.delta.ReadValue(); yaw += d.x*.12f; pitch=Mathf.Clamp(pitch-d.y*.12f,-25f,65f); }
        bool crouch=kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        bool sprint=!crouch && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        var input=Vector2.ClampMagnitude(new Vector2((kb.dKey.isPressed?1:0)-(kb.aKey.isPressed?1:0), (kb.wKey.isPressed?1:0)-(kb.sKey.isPressed?1:0)),1);
        var direction=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y);
        if (direction.sqrMagnitude>.001f) transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(direction),Time.deltaTime*12);
        float height=(crouch?1.1f:1.75f)*CharacterScale;
        controller.height=Mathf.MoveTowards(controller.height,height,Time.deltaTime*3*CharacterScale);
        controller.center=Vector3.up*controller.height*.5f;
        visual.localScale = mixamoReady ? Vector3.one * CharacterScale : new Vector3(CharacterScale, controller.height / 1.75f, CharacterScale);
        bool mounted=mapAndHorse != null && mapAndHorse.IsMounted;
        if (controller.isGrounded && verticalSpeed<0) verticalSpeed=-2*ScaleFactor;
        // A jump starts only on the ground, while the character is on foot.
        bool jumpStart=controller.isGrounded && !mounted && !crouch && kb.spaceKey.wasPressedThisFrame;
        if (jumpStart)
        {
            verticalSpeed=Mathf.Sqrt(2f * -Physics.gravity.y * ScaleFactor * (1.0f * ScaleFactor));
            jumping=true; jumpElapsed=0f;
        }
        verticalSpeed+=Physics.gravity.y*ScaleFactor*Time.deltaTime;
        float speed = mounted ? MountedSpeed * (sprint ? MountedSprintMultiplier : 1f)
            : crouch ? 1.3f : sprint ? 4.7f : 2.2f;
        planarVelocity=Vector3.MoveTowards(planarVelocity,direction*speed*ScaleFactor,(mounted?12f:8f)*ScaleFactor*Time.deltaTime);
        var move=planarVelocity; move.y=verticalSpeed;
        var collision=controller.Move(move*Time.deltaTime);
        if (jumping && !jumpStart && verticalSpeed<=0 && (collision & CollisionFlags.Below)!=0)
            jumping=false;
        Play(mounted ? idle : jumping && jump ? jump : crouch && crouchWalk ? crouchWalk : input.sqrMagnitude<.01f?idle:sprint?run:walk);
        if(activePlayable.IsValid())
        {
            bool crouchStill=!mounted && crouch && input.sqrMagnitude<.01f && playing==crouchWalk;
            if (jumping && playing==jump)
            {
                jumpElapsed+=Time.deltaTime;
                float airTime=2f*Mathf.Sqrt(2f*(1.0f*ScaleFactor)/(-Physics.gravity.y*ScaleFactor));
                activePlayable.SetSpeed(0);
                // Only play the clip's takeoff-to-landing segment in the air.
                // The full clip also contains a long crouch before takeoff and
                // a recovery after landing, which looked like a second jump.
                float flightProgress=Mathf.Clamp01(jumpElapsed/airTime);
                activePlayable.SetTime(Mathf.Lerp(24f/70f,45f/70f,flightProgress)*Mathf.Max(0f,jump.length-.001f));
            }
            else activePlayable.SetSpeed(crouchStill ? 0 : 1);
        }
        if (fadeTime < 1)
        {
            fadeTime=Mathf.MoveTowards(fadeTime,1,Time.deltaTime/0.18f);
            mixer.SetInputWeight(0,1-fadeTime); mixer.SetInputWeight(1,fadeTime);
            if (fadeTime>=1 && previousPlayable.IsValid()) { mixer.DisconnectInput(0); previousPlayable.Destroy(); }
        }
        if (playing && playing!=jump && activePlayable.IsValid() && playing.length > 0 && activePlayable.GetTime() >= playing.length)
            activePlayable.SetTime(activePlayable.GetTime() % playing.length);
    }
    internal void SetStoryLocomotion(bool walking)
    {
        planarVelocity = Vector3.zero;
        verticalSpeed = 0;
        jumping = false;
        fadingFromJump = false;
        Play(walking ? walk : idle);
        if (activePlayable.IsValid()) activePlayable.SetSpeed(1);
        if (graph.IsValid())
        {
            mixer.SetInputWeight(0,0);
            mixer.SetInputWeight(1,1);
            fadeTime = 1;
        }
    }

    internal float MoveStoryStep(Vector3 target, float maxStep)
    {
        Vector3 offset = Vector3.ProjectOnPlane(target - transform.position, Vector3.up);
        Vector3 horizontal = Vector3.ClampMagnitude(offset, maxStep);
        Vector3 before = transform.position;
        controller.Move(horizontal - Vector3.up * .003f);
        return Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude;
    }

    internal void SampleStoryWalk(float distance)
    {
        if (!walk || !activePlayable.IsValid() || !graph.IsValid()) return;
        // Advance the two-step cycle by distance actually walked.
        const float strideLength = .156f;
        activePlayable.SetSpeed(0);
        activePlayable.SetTime((distance / strideLength % 1f) * walk.length);
        graph.Evaluate(0);
        if (animationRoot) animationRoot.localPosition = animationRootRest;
    }

    internal void FreezeStoryPose(bool freeze)
    {
        if (!graph.IsValid()) return;
        if (freeze) graph.Stop();
        else graph.Play();
    }

    void UpdateRiverRipples()
    {
        if (!riverMaterial || !riverRenderer) return;
        Vector3 position = transform.position;
        float immersion = riverRenderer.bounds.center.y - position.y;
        float strength = Mathf.InverseLerp(.008f, .065f, immersion)
                       * Mathf.InverseLerp(.018f, .215f, planarVelocity.magnitude);
        riverMaterial.SetVector(WaderProperty, new Vector4(position.x, position.y, position.z, strength));
    }

    void LateUpdate()
    {
        // Keep the outgoing jump clip from moving the model a second time
        // during the landing blend. The controller owns vertical movement.
        if ((jumping || (fadingFromJump && fadeTime < 1f)) && animationRoot)
            animationRoot.localPosition=animationRootRest;
        UpdateRiverRipples();
        if (OpeningActive || !cameraTransform) return;
        GetFollowView(out var position, out var rotation);
        if (lodestonePulseRemaining > 0f)
        {
            // Keep the brief shake visible even if its first frame stalls during rendering.
            lodestonePulseRemaining = Mathf.Max(0f, lodestonePulseRemaining - Mathf.Min(Time.unscaledDeltaTime, .05f));
            float elapsed = LodestonePulseDuration - lodestonePulseRemaining;
            float amount = .006f * lodestonePulseStrength * (lodestonePulseRemaining / LodestonePulseDuration);
            position += rotation * new Vector3(Mathf.Sin(elapsed * 86f), Mathf.Sin(elapsed * 63f) * .6f, 0f) * amount;
        }
        cameraTransform.SetPositionAndRotation(position, rotation);
    }

    internal void PlayLodestonePulse(float strength = 1f)
    {
        lodestonePulseStrength = strength;
        lodestonePulseRemaining = LodestonePulseDuration;
    }

    internal void GetFollowView(out Vector3 position, out Quaternion rotation)
    {
        rotation=Quaternion.Euler(pitch,yaw,0);
        var target=transform.position+Vector3.up*(controller ? controller.height : 1.75f * CharacterScale)*.8f;
        // Keep the camera in front of city walls, even in narrow streets.
        var backwards = -(rotation * Vector3.forward);
        float desiredDistance = 4f * ScaleFactor;
        float cameraDistance = desiredDistance;
        foreach (var hit in Physics.SphereCastAll(target, .12f * ScaleFactor, backwards, desiredDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider && worldTransform && hit.collider.transform.IsChildOf(worldTransform))
                cameraDistance = Mathf.Min(cameraDistance, Mathf.Max(.05f * ScaleFactor, hit.distance - .08f * ScaleFactor));
        }
        position = target + backwards * cameraDistance;

    }
    void OnDestroy()
    {
        if (riverMaterial)
        {
            if (riverRenderer && riverRenderer.sharedMaterial == riverMaterial)
                riverRenderer.sharedMaterial = originalRiverMaterial;
            Destroy(riverMaterial);
        }
        if (graph.IsValid()) graph.Destroy();
        Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
    }
}





