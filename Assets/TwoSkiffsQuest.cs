using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class InheritanceChestQuest
{
    const int SkiffFragment = 2;
    const string SkiffTitle = "TWO SKIFFS, ONE CARGO";
    const string SkiffClue = "7. Find the two boats where the river splits. One carries a note. The other hides my cargo.";
    const string CargoManifest =
        "I sent this boat out as a decoy. The other boat holds one of the portrait's eyes. Take the small metal rod from this compartment.\n\n" +
        "I hid the front of the second boat in the reeds and dropped the anchor at the back. " +
        "Set the two dials, fit the rod into the slot in the middle, then hold my lodestone against it.\n\n— Father";

    enum BoatInteraction { None, Decoy, Cargo }
    enum BoatGlyph { Knot, Anchor, Reeds }

    sealed class SkiffDials
    {
        internal Transform Root, Bow, Stern;
        internal BoatGlyph BowGlyph, SternGlyph;
    }

    Transform decoyDeck, cargoDeck, manifestHinge, benchHinge, benchCompartment;
    SkiffDials decoyDials, cargoDials;
    BoatInteraction activeSkiffLock;
    SkiffDeckHatch decoyHatch, cargoHatch;
    float sealedDeckHintUntil;
    Transform bowPin, sternPin, cargoCloth;
    Transform decoyRod, cargoRod, rodSocket;
    bool rodCollected, rodInserted;
    Vector3 bowPinHome, sternPinHome;
    bool manifestRead, manifestFromGuide, showSkiffClue;
    string skiffFeedback;
    Vector2 manifestScroll;
    float skiffToastUntil;
    AudioSource skiffAudio;
    Light cargoLight;
    AudioClip skiffClick, skiffRelease;
    bool SkiffsReady => decoyDeck && cargoDeck;
    bool SkiffPanelOpen => stage == StoryStage.SkiffManifest || stage == StoryStage.SkiffLock;
    bool SkiffAnimating => stage == StoryStage.SkiffApproach || stage == StoryStage.SkiffReveal;
    Vector3 CargoTouchPoint => benchCompartment.TransformPoint(Vector3.up * .009f);

    void BuildSkiffPuzzle(Transform city)
    {
        var decoy = city.Find("Boat_87");
        var cargo = city.Find("Boat_88");
        if (!TryMeasureSkiff(decoy, out var decoyCenter, out var decoyHeading, out var decoyWidth) ||
            !TryMeasureSkiff(cargo, out var center, out var heading, out var width)) return;

        decoyDeck = CreateSkiffDeck("Decoy skiff props", decoyCenter, decoyHeading);
        cargoDeck = CreateSkiffDeck("Cargo skiff props", center, heading);
        float caseWidth = Mathf.Min(decoyWidth*.57f,.24f);
        float beam = Mathf.Min(width*.61f,.32f);
        var manifestOpening = new Rect(-caseWidth*.5f,-.126f,caseWidth,.252f);
        var cargoOpening = new Rect(-beam*.5f,-.234f,beam,.268f);
        decoyHatch = SkiffDeckHatch.Cut(decoy,decoyDeck,manifestOpening);
        cargoHatch = SkiffDeckHatch.Cut(cargo,cargoDeck,cargoOpening);
        if (decoyHatch == null || cargoHatch == null)
        {
            decoyHatch?.Dispose();
            cargoHatch?.Dispose();
            decoyHatch = cargoHatch = null;
            Destroy(decoyDeck.gameObject);
            Destroy(cargoDeck.gameObject);
            decoyDeck = cargoDeck = null;
            return;
        }
        manifestHinge = decoyHatch.Hinge;
        benchHinge = cargoHatch.Hinge;
        var plank = MakeMaterial(new Color(.29f,.153f,.076f));
        var dark = MakeMaterial(new Color(.12f,.075f,.045f));
        var brass = MakeMaterial(new Color(.51f,.354f,.17f));
        brass.SetFloat("_Metallic", .55f);
        var iron = MakeMaterial(new Color(.20f,.23f,.24f));
        iron.SetFloat("_Metallic", .66f);
        var parchment = MakeMaterial(new Color(.86f,.72f,.47f));
        var cloth = MakeMaterial(new Color(.47f,.165f,.094f));

        BuildSkiffWell(decoyDeck,manifestHinge,manifestOpening,plank,dark);
        Box(decoyDeck,"Folded cargo manifest",new Vector3(.008f,-.050f,-.015f),
            new Vector3(caseWidth*.6f,.006f,.139f),parchment).localRotation = Quaternion.Euler(0,10,0);
        MakeProp(PrimitiveType.Cylinder,decoyDeck,"Broken wax seal",new Vector3(.015f,-.045f,-.063f),
            new Vector3(.024f,.003f,.024f),cloth);

        decoyRod = BuildSkiffRod(decoyDeck,new Vector3(.016f,-.039f,.014f),brass,iron);
        decoyRod.localRotation = Quaternion.Euler(90f,26f,0f);

        BuildSkiffWell(cargoDeck,benchHinge,cargoOpening,plank,dark);
        rodSocket = CreateSkiffPivot(benchHinge,"Rod socket at the center of the deck",new Vector3(0,.006f,-cargoOpening.height*.5f));
        Box(rodSocket,"Dark socket",Vector3.zero,new Vector3(.010f,.002f,.010f),dark);
        foreach (float side in new[] { -1f,1f })
        {
            Box(rodSocket,"Socket rim",new Vector3(side*.007f,.002f,0),new Vector3(.004f,.004f,.018f),iron);
            Box(rodSocket,"Socket rim",new Vector3(0,.002f,side*.007f),new Vector3(.010f,.004f,.004f),iron);
        }
        cargoRod = BuildSkiffRod(rodSocket,Vector3.zero,brass,iron);
        cargoRod.gameObject.SetActive(false);
        benchCompartment = CreateSkiffPivot(cargoDeck,"Cargo beneath the deck",new Vector3(0,0,-.10f));
        cargoCloth = Box(benchCompartment,"Folded red cloth",new Vector3(0,-.052f,-.005f),
            new Vector3(.102f,.009f,.072f),cloth);

        cargoLight = CreateSkiffPivot(benchCompartment,"Light reflected from the mosaic",Vector3.up*.095f).gameObject.AddComponent<Light>();
        cargoLight.type = LightType.Point;
        cargoLight.color = new Color(.58f,.83f,1f);
        cargoLight.range = .27f;
        cargoLight.intensity = 0f;

        decoyDials = BuildSkiffDials(decoyDeck,.31f,-.31f,plank,brass,iron);
        cargoDials = BuildSkiffDials(cargoDeck,.28f,-.37f,plank,brass,iron);
        cargoDials.Root.gameObject.SetActive(false);
        bowPin = Box(benchCompartment,"Bow locking pin",new Vector3(.057f,-.020f,.105f),new Vector3(.025f,.028f,.061f),iron);
        sternPin = Box(benchCompartment,"Stern locking pin",new Vector3(-.057f,-.020f,-.105f),new Vector3(.025f,.028f,.061f),iron);
        bowPinHome = bowPin.localPosition;
        sternPinHome = sternPin.localPosition;

    }

    static Transform BuildSkiffRod(Transform parent,Vector3 position,Material brass,Material iron)
    {
        var rod = CreateSkiffPivot(parent,"Small metal rod",position);
        MakeProp(PrimitiveType.Cylinder,rod,"Iron stem",Vector3.up*.012f,new Vector3(.0055f,.016f,.0055f),iron);
        MakeProp(PrimitiveType.Cylinder,rod,"Brass grip",Vector3.up*.025f,new Vector3(.009f,.007f,.009f),brass);
        return rod;
    }

    void TakeSkiffRod()
    {
        if (rodCollected || manifestFromGuide) return;
        rodCollected = true;
        decoyRod.gameObject.SetActive(false);
        cargoDials.Root.gameObject.SetActive(true);
        PlaySkiffSound(false);
    }

    IEnumerator InsertSkiffRod()
    {
        stage = StoryStage.SkiffApproach;
        Camera shot = Camera.main;
        Vector3 focus = rodSocket.position;
        Vector3 side = Vector3.Dot(player.position-focus,cargoDeck.right) < 0f ? -cargoDeck.right : cargoDeck.right;
        yield return MoveSkiffCamera(shot,focus+side*.29f+Vector3.up*.22f+cargoDeck.forward*.05f,focus,.48f);
        cargoRod.localPosition = Vector3.up*.048f;
        cargoRod.gameObject.SetActive(true);
        for (float t=0f;t<.54f;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            cargoRod.localPosition = Vector3.up*Mathf.Lerp(.048f,0f,Ease(t/.54f));
            yield return null;
        }
        cargoRod.localPosition = Vector3.zero;
        rodInserted = true;
        PlaySkiffSound(false);
        skiffFeedback = null;
        stage = StoryStage.SkiffLock;
    }

    static void BuildSkiffWell(Transform deck, Transform hinge, Rect opening, Material wood, Material dark)
    {
        float w=opening.width, d=opening.height;
        Vector2 center=opening.center;
        Box(deck,"Concealed well floor",new Vector3(center.x,-.064f,center.y),new Vector3(w,.014f,d),dark);
        for (int side=-1;side<=1;side+=2)
        {
            Box(deck,"Inset hull lining",new Vector3(center.x+side*(w*.5f-.005f),-.037f,center.y),
                new Vector3(.010f,.051f,d),wood);
            Box(deck,"Inset well end",new Vector3(center.x,-.037f,center.y+side*(d*.5f-.005f)),
                new Vector3(w,.051f,.010f),wood);
        }
        Box(hinge,"Underside of original deck plank",new Vector3(0,-.016f,-d*.5f),
            new Vector3(w*.97f,.017f,d*.97f),wood);
    }

    static bool TryMeasureSkiff(Transform skiff, out Vector3 center, out Quaternion heading, out float width)
    {
        center = Vector3.zero;
        heading = Quaternion.identity;
        width = 0f;
        var meshFilter = skiff ? skiff.GetComponent<MeshFilter>() : null;
        if (!meshFilter || !meshFilter.sharedMesh || !meshFilter.sharedMesh.isReadable) return false;
        var vertices = meshFilter.sharedMesh.vertices;
        if (vertices.Length < 2) return false;

        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = meshFilter.transform.TransformPoint(vertices[i]);
            center += vertices[i];
        }
        center /= vertices.Length;
        Vector3 from = center;
        Vector3 to = center;
        float longest = 0f;
        for (int i = 0; i < vertices.Length; i++)
        for (int j = i + 1; j < vertices.Length; j++)
        {
            Vector3 span = vertices[j] - vertices[i];
            span.y = 0f;
            if (span.sqrMagnitude <= longest) continue;
            longest = span.sqrMagnitude;
            from = vertices[i];
            to = vertices[j];
        }

        Vector3 forward = to - from;
        forward.y = 0f;
        if (forward.sqrMagnitude < .10f) return false;
        if (forward.z > 0f) forward = -forward;
        heading = Quaternion.LookRotation(forward);
        Vector3 right = heading * Vector3.right;
        float leftEdge = float.MaxValue, rightEdge = float.MinValue, deckHeight = float.MinValue;
        foreach (Vector3 point in vertices)
        {
            float across = Vector3.Dot(point - center, right);
            leftEdge = Mathf.Min(leftEdge, across);
            rightEdge = Mathf.Max(rightEdge, across);
            deckHeight = Mathf.Max(deckHeight, point.y);
        }
        width = rightEdge - leftEdge;
        center += right * ((leftEdge + rightEdge) * .5f);
        center.y = deckHeight;
        return width > .14f;
    }

    Transform CreateSkiffDeck(string name, Vector3 position, Quaternion rotation)
    {
        var deck = CreateSkiffPivot(transform, name, Vector3.zero);
        deck.SetPositionAndRotation(position, rotation);
        return deck;
    }

    static Transform CreateSkiffPivot(Transform parent, string name, Vector3 offset)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent, false);
        part.localPosition = offset;
        return part;
    }

    SkiffDials BuildSkiffDials(Transform deck, float bowZ, float sternZ, Material wood, Material brass, Material iron)
    {
        var root = CreateSkiffPivot(deck,"Recessed skiff dials",Vector3.zero);
        return new SkiffDials
        {
            Root = root,
            Bow = BuildBoatDial(root,"Front of boat",bowZ,wood,brass,iron),
            Stern = BuildBoatDial(root,"Back of boat",sternZ,wood,brass,iron)
        };
    }

    Transform BuildBoatDial(Transform assembly, string name, float z, Material wood, Material brass, Material iron)
    {
        Vector3 anchor = new Vector3(0,.010f,z);
        Box(assembly,name+" socket",anchor-Vector3.up*.011f,new Vector3(.166f,.017f,.166f),wood);
        for (int i=0;i<3;i++)
        {
            Quaternion angle=Quaternion.Euler(0,i*120f,0);
            var mark=CreateSkiffPivot(assembly,((BoatGlyph)i)+" marking",anchor+angle*Vector3.forward*.067f);
            mark.localRotation=angle;
            AddSkiffDialMark(mark,(BoatGlyph)i,brass);
        }
        Transform dial = CreateSkiffPivot(assembly,name,anchor);
        MakeProp(PrimitiveType.Cylinder,dial,"Bronze dial",Vector3.zero,new Vector3(.097f,.010f,.097f),brass);
        Box(dial,"Pointer",new Vector3(0,.013f,.019f),new Vector3(.011f,.008f,.047f),iron);
        Box(dial,"Handle",Vector3.up*.021f,new Vector3(.025f,.020f,.021f),wood);
        return dial;
    }

    static void AddSkiffDialMark(Transform mark, BoatGlyph glyph, Material metal)
    {
        if (glyph == BoatGlyph.Knot)
        {
            Box(mark,"Knot",Vector3.zero,new Vector3(.011f,.002f,.011f),metal)
                .localRotation=Quaternion.Euler(0,45f,0);
            return;
        }
        if (glyph == BoatGlyph.Anchor)
        {
            Box(mark,"Anchor shaft",Vector3.zero,new Vector3(.003f,.002f,.018f),metal);
            Box(mark,"Anchor fluke",Vector3.back*.006f,new Vector3(.015f,.002f,.004f),metal);
            return;
        }
        for (int i=-1;i<=1;i++)
            Box(mark,"Reed",Vector3.right*(i*.005f),new Vector3(.0025f,.002f,.014f-Mathf.Abs(i)*.003f),metal)
                .localRotation=Quaternion.Euler(0,14f*i,0);
    }

    BoatInteraction NearbySkiff(float reach)
    {
        if (!SkiffsReady || !collected || !lodestoneTaken || stage != StoryStage.Explore || !hiddenFragments[SkiffFragment])
            return BoatInteraction.None;
        if (WithinSkiffReach(CargoTouchPoint, reach)) return BoatInteraction.Cargo;
        return WithinSkiffReach(manifestHinge.position, reach) ? BoatInteraction.Decoy : BoatInteraction.None;
    }

    bool WithinSkiffReach(Vector3 target, float reach)
    {
        Vector3 offset = target - player.position;
        return Mathf.Abs(offset.y) <= .40f && offset.x*offset.x + offset.z*offset.z <= reach*reach;
    }

    bool TryUseSkiff()
    {
        var contact = NearbySkiff(.40f);
        if (contact == BoatInteraction.None) return false;
        questInteractionFrame = Time.frameCount;
        if (contact == BoatInteraction.Cargo && !rodCollected)
        {
            sealedDeckHintUntil = Time.unscaledTime + 3.5f;
            return true;
        }
        StartCoroutine(ApproachSkiff(contact));
        return true;
    }

    IEnumerator ApproachSkiff(BoatInteraction contact)
    {
        if (contact == BoatInteraction.Cargo && !rodCollected) yield break;
        stage = StoryStage.SkiffApproach;
        SuspendControls();
        StopRumble();
        proximityRumbleEnds = 0f;
        bool decoy = contact == BoatInteraction.Decoy;
        Transform deck = decoy ? decoyDeck : cargoDeck;
        Camera shot = Camera.main;
        Vector3 lookAt = (decoy ? manifestHinge.position : CargoTouchPoint) + Vector3.up*.028f;
        Vector3 side = Vector3.Dot(player.position-lookAt, deck.right) < 0f ? -deck.right : deck.right;
        Vector3 overview = lookAt + side*.72f + Vector3.up*.46f + deck.forward*.16f;
        yield return MoveSkiffCamera(shot, overview, lookAt, .58f);
        if (decoy && manifestRead)
        {
            yield return OpenManifestHatch();
            yield break;
        }

        activeSkiffLock = contact;
        skiffFeedback = null;
        showSkiffClue = false;
        stage = StoryStage.SkiffLock;
    }

    IEnumerator OpenManifestHatch()
    {
        stage = StoryStage.SkiffApproach;
        PlaySkiffSound(false);
        yield return MoveManifestHatch(true);
        manifestRead = true;
        manifestScroll = Vector2.zero;
        stage = StoryStage.SkiffManifest;
    }

    IEnumerator MoveSkiffCamera(Camera shot, Vector3 destination, Vector3 lookAt, float duration)
    {
        if (!shot) yield break;
        Vector3 start = shot.transform.position;
        Quaternion rotation = shot.transform.rotation;
        Quaternion facing = Quaternion.LookRotation(lookAt - destination);
        for (float t=0f; t<duration; t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            float progress = Ease(t/duration);
            shot.transform.SetPositionAndRotation(Vector3.Lerp(start,destination,progress),Quaternion.Slerp(rotation,facing,progress));
            yield return null;
        }
        shot.transform.SetPositionAndRotation(destination,facing);
    }

    SkiffDials ActiveSkiffDials => activeSkiffLock == BoatInteraction.Decoy ? decoyDials : cargoDials;

    void RotateSkiffDial(bool bow)
    {
        if (stage != StoryStage.SkiffLock) return;
        SkiffDials dials = ActiveSkiffDials;
        if (bow)
        {
            dials.BowGlyph = (BoatGlyph)(((int)dials.BowGlyph+1)%3);
            dials.Bow.localRotation = Quaternion.Euler(0,120f*(int)dials.BowGlyph,0);
        }
        else
        {
            dials.SternGlyph = (BoatGlyph)(((int)dials.SternGlyph+1)%3);
            dials.Stern.localRotation = Quaternion.Euler(0,120f*(int)dials.SternGlyph,0);
        }
        skiffFeedback = null;
        PlaySkiffSound(false);
    }

    void TryOpenSkiffLock()
    {
        if (stage != StoryStage.SkiffLock || activeSkiffLock == BoatInteraction.None) return;
        bool decoy = activeSkiffLock == BoatInteraction.Decoy;
        if (!decoy && (!rodCollected || !hiddenFragments[SkiffFragment])) return;
        if (!decoy && rodInserted)
        {
            if (lodestoneEquipped) StartCoroutine(RevealSkiffCargo());
            else lodestoneEquipped = true;
            return;
        }

        SkiffDials dials = ActiveSkiffDials;
        bool bowAligned = dials.BowGlyph == (decoy ? BoatGlyph.Anchor : BoatGlyph.Reeds);
        bool sternAligned = dials.SternGlyph == (decoy ? BoatGlyph.Reeds : BoatGlyph.Anchor);
        if (bowAligned && sternAligned)
        {
            StartCoroutine(decoy ? OpenManifestHatch() : InsertSkiffRod());
            return;
        }
        skiffFeedback = bowAligned ? "The front dial is correct. Check the back."
            : sternAligned ? "The back dial is correct. Check the front."
            : "Check both symbols.";
        PlaySkiffSound(false);
    }

    IEnumerator RevealSkiffCargo()
    {
        stage = StoryStage.SkiffReveal;
        Cursor.visible = false;
        Camera shot = Camera.main;
        PositionLodestoneInPalm(showGrip:true);
        Vector3 target = rodSocket.position;
        Vector3 side = Vector3.Dot(player.position-target,cargoDeck.right) < 0f ? -cargoDeck.right : cargoDeck.right;
        bool stoneVisible = stone.gameObject.activeSelf;
        if (stoneVisible) stone.gameObject.SetActive(false);
        yield return MoveSkiffCamera(shot,target+side*.36f+Vector3.up*.25f-cargoDeck.forward*.09f,target,.45f);
        if (stoneVisible)
        {
            Vector3 contact = target+Vector3.up*.030f;
            Vector3 above = contact+Vector3.up*.060f+side*.024f;
            stone.position = above;
            stone.gameObject.SetActive(true);
            for (float t=0f;t<.48f;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
            {
                stone.position = Vector3.Lerp(above,contact,Ease(t/.48f));
                yield return null;
            }
            stone.position = contact;
            cargoLight.intensity = .13f;
            yield return new WaitForSecondsRealtime(.24f);
            stone.gameObject.SetActive(false);
        }

        PlaySkiffSound(true);
        var pad = Gamepad.current;
        rumblingGamepad = pad;
        pad?.SetMotorSpeeds(.18f,.31f);
        for (float t=0f;t<1.48f;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            bowPin.localPosition = bowPinHome + Vector3.forward*.065f*Ease(t/.49f) + Vector3.up*.048f*Ease(t/.49f);
            sternPin.localPosition = sternPinHome - Vector3.forward*.065f*Ease((t-.31f)/.48f)
                + Vector3.up*.048f*Ease((t-.31f)/.48f);
            bowPin.localPosition -= Vector3.up*.018f*Ease((t-.52f)/.29f);
            sternPin.localPosition -= Vector3.up*.018f*Ease((t-.83f)/.29f);
            float opening = Ease((t-.75f)/.73f);
            benchHinge.localRotation=Quaternion.Euler(103f*opening,0,0);
            cargoLight.intensity=.20f*opening;
            yield return null;
        }
        StopRumble();
        benchHinge.localRotation = Quaternion.Euler(103f,0,0);
        Transform fragment = hiddenFragments[SkiffFragment];
        fragment.gameObject.SetActive(true);
        Vector3 clothStart = cargoCloth.localPosition;
        for (float t=0f;t<1.05f;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            float progress=Ease(t/1.05f);
            cargoCloth.localPosition=clothStart+Vector3.left*.06f*progress;
            cargoCloth.localRotation=Quaternion.Euler(0,55f*progress,0);
            fragment.localPosition=Vector3.up*Mathf.Lerp(-.057f,.118f,progress);
            fragment.localRotation=Quaternion.Euler(13f*progress,150f*progress,0);
            yield return null;
        }
        yield return new WaitForSecondsRealtime(2.4f);
        cargoLight.intensity=0f;
        RegisterRecoveredFragment(SkiffFragment);
        Destroy(fragment.parent.gameObject);
        for (float t=0f;t<1.25f;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            benchHinge.localRotation=Quaternion.Euler(103f*(1f-Ease(t/1.25f)),0,0);
            yield return null;
        }
        benchHinge.localRotation = Quaternion.identity;
        cargoRod.gameObject.SetActive(false);
        bowPin.localPosition = bowPinHome;
        sternPin.localPosition = sternPinHome;
        skiffToastUntil = Time.unscaledTime+3.7f;
        movement.GetFollowView(out var followPosition,out var followRotation);
        yield return MoveSkiffCamera(shot,followPosition,followPosition+followRotation*Vector3.forward,.43f);
        ResumeExploring();
    }

    void PlaySkiffSound(bool release)
    {
        if (!skiffAudio)
        {
            skiffAudio = gameObject.AddComponent<AudioSource>();
            skiffAudio.playOnAwake = false;
        }
        if (release) skiffRelease ??= MakeSkiffSound(true);
        else skiffClick ??= MakeSkiffSound(false);
        skiffAudio.PlayOneShot(release ? skiffRelease : skiffClick,.45f);
    }

    static AudioClip MakeSkiffSound(bool release)
    {
        const int rate = 22050;
        var samples = new float[Mathf.RoundToInt(rate*(release ? 1.45f : .16f))];
        var noise = new System.Random(417);
        for (int i=0;i<samples.Length;i++)
        {
            float time=(float)i/rate;
            float strike=release && time>.30f ? time-.30f : time;
            float ring=Mathf.Exp(-strike*28f)*Mathf.Sin(strike*(release ? 2240f : 920f));
            float wood=release && time>.73f ? Mathf.Sin(time*388f)*Mathf.Sin(time*126f)*
                Mathf.Exp(-(time-.73f)*7f)*Mathf.Clamp01((time-.73f)*20f) : 0f;
            samples[i]=ring*.23f+wood*.18f+((float)noise.NextDouble()*2f-1f)*Mathf.Exp(-strike*53f)*.08f;
        }
        var clip=AudioClip.Create(release ? "Iron pins and lifting wood" : "Wooden latch",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }

    void ShowManifestFromGuide()
    {
        manifestFromGuide = true;
        manifestScroll = Vector2.zero;
        stage = StoryStage.SkiffManifest;
    }

    void CloseSkiffPanel()
    {
        if (manifestFromGuide)
        {
            manifestFromGuide=false;
            stage=StoryStage.Guide;
            return;
        }
        if (stage == StoryStage.SkiffManifest)
        {
            stage = StoryStage.SkiffApproach;
            StartCoroutine(FinishManifest());
        }
        else ResumeExploring();
    }

    IEnumerator FinishManifest()
    {
        yield return MoveManifestHatch(false);
        ResumeExploring();
    }

    IEnumerator MoveManifestHatch(bool open)
    {
        const float duration = .72f;
        for (float time=0;time<duration;time+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            float progress=Ease(time/duration);
            manifestHinge.localRotation=Quaternion.Euler(106f*(open ? progress : 1f-progress),0,0);
            yield return null;
        }
        manifestHinge.localRotation=Quaternion.Euler(open ? 106f : 0f,0,0);
    }

    bool DrawSkiffHUD()
    {
        if (Time.unscaledTime < skiffToastUntil)
            GUI.Box(new Rect((Screen.width-315)*.5f,94f,315f,35f),"River cargo recovered  •  Mosaic fragment 7");
        if (!travel || !travel.enabled || travel.IsMapOpen || travel.IsMounted) return false;
        var contact = NearbySkiff(.40f);
        if (contact == BoatInteraction.None) return false;
        string hint = contact == BoatInteraction.Decoy
            ? (manifestRead ? "Check the compartment: E" : "Check the first boat: E")
            : !rodCollected
                ? Time.unscaledTime < sealedDeckHintUntil ? "Find the rod in the other boat" : "Check the deck: E"
                : "Check the second boat: E";
        GUI.Box(new Rect((Screen.width-270)*.5f,Screen.height-125f,270f,35f),hint);
        return true;
    }

    void DrawSkiffPanel()
    {
        bodyStyle ??= new GUIStyle(GUI.skin.label) { fontSize=15, wordWrap=true, alignment=TextAnchor.UpperLeft };
        headingStyle ??= new GUIStyle(bodyStyle) { fontSize=20, fontStyle=FontStyle.Bold };
        bool manifest = stage == StoryStage.SkiffManifest;
        bool decoy = activeSkiffLock == BoatInteraction.Decoy;
        float width = Mathf.Min(530f,Screen.width-30f);
        float height = Mathf.Min(manifest ? 308f : 288f,Screen.height-24f);
        Rect panel = new Rect((Screen.width-width)*.5f,Screen.height-height-18f,width,height);
        Color prior = GUI.color;
        GUI.color = new Color(.13f,.091f,.063f,.98f);
        GUI.DrawTexture(panel,Texture2D.whiteTexture);
        GUI.color = prior;
        Rect area = new Rect(panel.x+18f,panel.y+13f,panel.width-36f,panel.height-26f);
        GUI.Label(new Rect(area.x,area.y,area.width,30f),manifest ? SkiffTitle : decoy ? "THE FREIGHT LOCK" : "THE HIDDEN CARGO",headingStyle);
        if (manifest)
        {
            DrawScrollText(CargoManifest,panel,ref manifestScroll);
            bool canTakeRod = !manifestFromGuide && !rodCollected;
            string action = canTakeRod ? "Take metal rod" : manifestFromGuide ? "Back" : "Check the second boat";
            if (GUI.Button(new Rect(area.xMax-165f,area.yMax-31f,165f,31f),action))
            {
                if (canTakeRod) TakeSkiffRod();
                else CloseSkiffPanel();
            }
            if (canTakeRod && GUI.Button(new Rect(area.x,area.yMax-31f,82f,31f),"Back")) CloseSkiffPanel();
            return;
        }

        if (!decoy && rodInserted)
        {
            GUI.Label(new Rect(area.x,area.y+50f,area.width,65f),
                "The rod is in place. Use the lodestone to open the deck.",bodyStyle);
            if (GUI.Button(new Rect(area.x,area.yMax-31f,82f,31f),"Back")) CloseSkiffPanel();
            if (GUI.Button(new Rect(area.xMax-166f,area.yMax-31f,166f,31f),
                lodestoneEquipped ? "Use the lodestone" : "Take out lodestone")) TryOpenSkiffLock();
            return;
        }

        float half=(area.width-10f)*.5f;
        GUI.Label(new Rect(area.x,area.y+37f,half,24f),"Front of boat",bodyStyle);
        GUI.Label(new Rect(area.x+half+10f,area.y+37f,half,24f),"Back of boat",bodyStyle);
        SkiffDials dials = ActiveSkiffDials;
        if (GUI.Button(new Rect(area.x,area.y+63f,half,35f),dials.BowGlyph+"  >")) RotateSkiffDial(true);
        if (GUI.Button(new Rect(area.x+half+10f,area.y+63f,half,35f),dials.SternGlyph+"  >")) RotateSkiffDial(false);
        string clueButton = decoy ? "Read the freight marks" : "Reread father's instructions";
        if (GUI.Button(new Rect(area.x,area.y+109f,area.width,28f),clueButton))
        {
            showSkiffClue=true;
            skiffFeedback=null;
        }
        string clue = decoy ? "Match the marks on this boat. Anchor at the front, reeds at the back."
            : "Father hid the front in the reeds and dropped the anchor at the back.";
        string hint = skiffFeedback ?? (showSkiffClue ? clue : "Turn both dials to match the clue.");
        GUI.Label(new Rect(area.x,area.y+145f,area.width,56f),hint,bodyStyle);
        if (GUI.Button(new Rect(area.x,area.yMax-31f,82f,31f),"Back")) CloseSkiffPanel();
        if (GUI.Button(new Rect(area.xMax-166f,area.yMax-31f,166f,31f),decoy ? "Test the latch" : "Insert metal rod")) TryOpenSkiffLock();
    }
}
