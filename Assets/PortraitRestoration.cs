using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed partial class InheritanceChestQuest
{
    int placedPortrait = (1 << 4) - 1, selectedPortraitPiece = -1;
    bool incorrectPortraitSlot, portraitAnimating, finalLetterRead;
    Transform restoredPortrait, finalLetterCover, finaleHammer, finaleMiddleFinger, finaleIndexFinger, finalePinkyFinger;
    const float HammerHeadHeight = .019f;
    const float HammerFaceDepth = .012f;
    const float NailHeadThickness = .0014f;
    string finaleCaption;
    GUIStyle portraitCaption, portraitRecordHeading;
    Material portraitSurface, portraitStone;

    const string FinalLetter = "When they came to tear out the mosaic, I had already hidden four pieces. " +
        "I left my cloak on a boat so they would search the river. I walked out of the city that night.\n\n" +
        "When you finish the mosaic, use the hammer in the chest to drive a nail into the doorframe. " +
        "If I make it back, I'll see the nail and know you finished what we started.\n\n— Father";

    bool CanRestorePortrait => room && recoveredFragments == hiddenFragments.Length;
    bool PortraitRestored => placedPortrait == ZeugmaMosaic.CompleteMask;

    void OpenPortraitRestoration()
    {
        SuspendControls();
        stage = StoryStage.Portrait;
    }

    void SelectPortraitPiece(int index)
    {
        if ((placedPortrait & 1 << index) != 0) return;
        selectedPortraitPiece = index;
        incorrectPortraitSlot = false;
    }

    void PlacePortraitPiece(int slot)
    {
        if (selectedPortraitPiece < 0) return;
        incorrectPortraitSlot = slot != selectedPortraitPiece;
        if (incorrectPortraitSlot) return;
        placedPortrait |= 1 << slot;
        selectedPortraitPiece = -1;
        if (PortraitRestored) StartCoroutine(RevealFinalLetter());
        else movement.PlayLodestonePulse(.28f);
    }

    void DisplayRestoredPortrait()
    {
        var frame = new GameObject("Restored portrait in the House of Poseidon").transform;
        restoredPortrait = frame;
        frame.SetParent(transform,false);
        frame.SetPositionAndRotation(PoseidonHouse.Point(.242f,.304f,.176f),
            Quaternion.LookRotation(PoseidonHouse.Forward)*Quaternion.Euler(-90f,0f,0f));
        var wood=MakeMaterial(new Color(.205f,.101f,.043f));
        var rim=MakeMaterial(new Color(.56f,.32f,.12f));
        Box(frame,"Portrait frame",new Vector3(0,-.010f,0),new Vector3(.184f,.018f,.184f),wood);
        foreach (float side in new[] { -1f,1f })
        {
            Box(frame,"Frame border",new Vector3(side*.088f,0,0),new Vector3(.008f,.009f,.185f),rim);
            Box(frame,"Frame border",new Vector3(0,0,side*.088f),new Vector3(.169f,.009f,.008f),rim);
        }
        var parchment = MakeMaterial(new Color(.89f,.76f,.51f));
        Box(frame,"Father's final letter",new Vector3(0,.001f,-.111f),new Vector3(.058f,.003f,.028f),parchment);
        finalLetterCover = Box(frame,"Sliding letter compartment",new Vector3(0,.005f,-.111f),
            new Vector3(.071f,.008f,.035f),wood);
        for (int i=0;i<ZeugmaMosaic.PieceCount;i++)
        {
            Vector2 center=ZeugmaMosaic.PieceUV(i).center-new Vector2(.5f,.5f);
            ZeugmaMosaic.MakePiece(frame,"Restored mosaic fragment "+(i+1),
                new Vector3(center.x*.166f,0f,center.y*.166f),new Vector3(.0415f,.006f,.083f),i,portraitSurface,portraitStone);
        }
    }

    IEnumerator RevealFinalLetter()
    {
        portraitAnimating = true;
        DisplayRestoredPortrait();
        BuildFinaleHammer();
        Camera shot = Camera.main;
        yield return MoveSkiffCamera(shot,PoseidonHouse.Point(.24f,.129f,.179f),restoredPortrait.position,.9f);
        Vector3 closed = finalLetterCover.localPosition;
        Vector3 open = closed + Vector3.right*.076f;
        const float duration = 1.2f;
        for (float elapsed=0f;elapsed<duration;elapsed+=Time.unscaledDeltaTime)
        {
            finalLetterCover.localPosition = Vector3.Lerp(closed,open,Ease(elapsed/duration));
            yield return null;
        }
        finalLetterCover.localPosition = open;
        yield return new WaitForSecondsRealtime(.35f);
        portraitAnimating = false;
    }

    void ContinueFromFinalLetter()
    {
        if (portraitAnimating) return;
        if (finalLetterRead) ResumeExploring();
        else StartCoroutine(PlayPortraitFinale());
    }

    void BuildFinaleHammer()
    {
        var wood = MakeMaterial(new Color(.43f,.245f,.12f));
        var iron = MakeMaterial(new Color(.20f,.21f,.22f));
        var face = MakeMaterial(new Color(.44f,.45f,.46f));
        finaleHammer = new GameObject("Father's hammer").transform;
        finaleHammer.SetParent(transform,false);
        finaleHammer.SetPositionAndRotation(lid.parent.TransformPoint(new Vector3(.21f,.18f,.045f)),
            lid.parent.rotation * Quaternion.Euler(90f,0f,0f));
        MakeProp(PrimitiveType.Cylinder,finaleHammer,"Wooden grip",new Vector3(0,.003f,0),
            new Vector3(.0042f,.016f,.0049f),wood);
        Box(finaleHammer,"Forged iron head",new Vector3(0,HammerHeadHeight,-.002f),
            new Vector3(.010f,.010f,.016f),iron);
        Box(finaleHammer,"Hammer face",new Vector3(0,HammerHeadHeight,HammerFaceDepth-.0015f),
            new Vector3(.011f,.011f,.003f),face);
        var peen = Box(finaleHammer,"Cross peen",new Vector3(0,HammerHeadHeight,-.013f),
            new Vector3(.011f,.0045f,.008f),iron);
        peen.localRotation = Quaternion.Euler(12f,0,0);
    }

    IEnumerator PlayPortraitFinale()
    {
        portraitAnimating = true;
        Camera shot = Camera.main;
        room.TurnOnWorkshopLamp();
        skipScene = false;
        storyDistance = 0f;
        var chestApproach = PoseidonHouse.Point(.501f,.121f,PoseidonHouse.FloorLift);
        if (shot)
        {
            Vector3 overview = PoseidonHouse.Point(.288f,.146f,.212f);
            shot.transform.SetPositionAndRotation(overview,Quaternion.LookRotation(finaleHammer.position-overview));
        }
        movement.SetStoryLocomotion(true);
        yield return WalkTo(chestApproach,false);
        movement.SetStoryLocomotion(false);
        player.rotation = Quaternion.LookRotation(PoseidonHouse.Forward);

        if (bones == null) bones = player.GetComponentsInChildren<Transform>();
        Transform arm = FindBone("RightArm");
        Transform elbow = FindBone("RightForeArm");
        Transform hand = FindBone("RightHand");
        finaleMiddleFinger = FindBone("RightHandMiddle1");
        finaleIndexFinger = FindBone("RightHandIndex1");
        finalePinkyFinger = FindBone("RightHandPinky1");
        yield return PickUpFinaleHammer(arm,elbow,hand);
        if (hand)
        {
            finaleHammer.SetPositionAndRotation(FinaleGrip(hand),
                Quaternion.LookRotation(PoseidonHouse.Forward,Vector3.up));
            finaleHammer.SetParent(hand,true);
        }

        Vector3 nailPoint = PoseidonHouse.Point(.113f,-.021f,.128f);
        SetFinaleShot(shot,PoseidonHouse.Point(.30f,-.137f,.178f),PoseidonHouse.Point(.06f,-.05f,.095f));
        movement.SetStoryLocomotion(true);
        yield return WalkTo(PoseidonHouse.Point(.02f,.126f,PoseidonHouse.FloorLift),false);
        yield return WalkTo(PoseidonHouse.Point(.02f,-.095f),false);
        yield return WalkTo(PoseidonHouse.Point(.071f,-.095f),false);
        movement.SetStoryLocomotion(false);
        player.rotation = Quaternion.LookRotation(PoseidonHouse.Forward);
        room.CloseForReturn();

        Transform nail = BuildFinaleNail(nailPoint);
        SetFinaleShot(shot,PoseidonHouse.Point(.213f,-.142f,.159f),nail.position);
        yield return null;
        movement.FreezeStoryPose(true);
        poseFrozen = true;
        yield return DriveFinaleNail(nail,nailPoint,arm,elbow,hand);
        finaleHammer.gameObject.SetActive(false);
        SetFinaleShot(shot,PoseidonHouse.Point(.164f,-.093f,.144f),nail.position);
        finaleCaption = "When he comes back, he'll know.";
        yield return new WaitForSecondsRealtime(2f);
        finaleCaption = null;
        movement.GetFollowView(out var position,out var rotation);
        if (shot) shot.transform.SetPositionAndRotation(position,rotation);
        finalLetterRead = true;
        portraitAnimating = false;
        ResumeExploring();
    }

    static void SetFinaleShot(Camera shot,Vector3 position,Vector3 target)
    {
        if (shot) shot.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));
    }

    Transform BuildFinaleNail(Vector3 point)
    {
        var iron = MakeMaterial(new Color(.15f,.16f,.17f));
        var hammeredSteel = MakeMaterial(new Color(.52f,.54f,.55f));
        var nail = new GameObject("Mosaic completed signal nail").transform;
        nail.SetParent(transform,false);
        nail.SetPositionAndRotation(point-PoseidonHouse.Forward*.012f,Quaternion.LookRotation(-PoseidonHouse.Forward));
        var shaft = MakeProp(PrimitiveType.Cylinder,nail,"Nail shank",new Vector3(0,0,-.009f),
            new Vector3(.0021f,.009f,.0021f),iron);
        shaft.localRotation = Quaternion.Euler(90f,0f,0f);
        var head = MakeProp(PrimitiveType.Cylinder,nail,"Hammered nail head",Vector3.zero,
            new Vector3(.0064f,NailHeadThickness*.5f,.0064f),hammeredSteel);
        head.localRotation = Quaternion.Euler(90f,0f,0f);
        return nail;
    }

    IEnumerator PickUpFinaleHammer(Transform arm,Transform elbow,Transform hand)
    {
        if (!arm || !elbow || !hand) yield break;
        Quaternion upperRest = arm.localRotation;
        Quaternion elbowRest = elbow.localRotation;
        Vector3 start = FinaleGrip(hand);
        for (float elapsed=0f;elapsed<.42f;elapsed+=Time.unscaledDeltaTime)
        {
            Vector3 grip = Vector3.Lerp(start,finaleHammer.position,Ease(elapsed/.42f));
            PoseFinaleArm(arm,elbow,hand,upperRest,elbowRest,grip);
            yield return null;
        }
        PoseFinaleArm(arm,elbow,hand,upperRest,elbowRest,finaleHammer.position);
    }

    IEnumerator DriveFinaleNail(Transform nail,Vector3 nailPoint,Transform arm,Transform elbow,Transform hand)
    {
        Quaternion upperRest = arm ? arm.localRotation : Quaternion.identity;
        Quaternion elbowRest = elbow ? elbow.localRotation : Quaternion.identity;
        Quaternion handRest = hand ? hand.localRotation : Quaternion.identity;
        Quaternion square = Quaternion.LookRotation(PoseidonHouse.Forward);
        Vector3 outward = -PoseidonHouse.Forward;

        for (int strike=0;strike<3;strike++)
        {
            Vector3 contact = nail.position + outward*(NailHeadThickness*.5f);
            const float windup = .31f, impact = .43f;
            for (float elapsed=0f;elapsed<impact;elapsed+=Time.unscaledDeltaTime)
            {
                float pull = elapsed<windup ? Ease(elapsed/windup) : 1f-Ease((elapsed-windup)/(impact-windup));
                SetFinaleStrikePose(contact,pull,square,arm,elbow,hand,upperRest,elbowRest);
                yield return null;
            }
            SetFinaleStrikePose(contact,0f,square,arm,elbow,hand,upperRest,elbowRest);
            nail.position = nailPoint + outward*Mathf.Lerp(.012f,.0012f,(strike+1)/3f);
            yield return new WaitForSecondsRealtime(.12f);
        }
        if (arm) arm.localRotation = upperRest;
        if (elbow) elbow.localRotation = elbowRest;
        if (hand) hand.localRotation = handRest;
    }

    void SetFinaleStrikePose(Vector3 contact,float pull,Quaternion square,Transform arm,Transform elbow,
        Transform hand,Quaternion upperRest,Quaternion elbowRest)
    {
        Quaternion rotation = square*Quaternion.Euler(-35f*pull,0f,0f);
        Vector3 tip = contact-PoseidonHouse.Forward*(.026f*pull)+Vector3.up*(.011f*pull);
        Vector3 grip = tip-rotation*new Vector3(0,HammerHeadHeight,HammerFaceDepth);
        if (arm && elbow && hand)
        {
            Vector3 palmAcross = finaleIndexFinger && finalePinkyFinger
                ? finaleIndexFinger.position-finalePinkyFinger.position : hand.up;
            Quaternion gripRotation = Quaternion.FromToRotation(palmAcross,rotation*Vector3.up)*hand.rotation;
            PoseFinaleArm(arm,elbow,hand,upperRest,elbowRest,grip,gripRotation);
            grip = FinaleGrip(hand);
        }
        finaleHammer.SetPositionAndRotation(grip,rotation);
    }

    Vector3 FinaleGrip(Transform hand)
    {
        return finaleMiddleFinger ? Vector3.Lerp(hand.position,finaleMiddleFinger.position,.62f) : hand.position;
    }

    void PoseFinaleArm(Transform arm,Transform elbow,Transform hand,Quaternion upperRest,Quaternion elbowRest,Vector3 grip,Quaternion? handRotation = null)
    {
        arm.localRotation = upperRest;
        elbow.localRotation = elbowRest;
        Vector3 palmOffset = FinaleGrip(hand)-hand.position;
        if (handRotation.HasValue)
            palmOffset = (handRotation.Value*Quaternion.Inverse(hand.rotation))*palmOffset;
        Vector3 wristTarget = grip-palmOffset;
        Vector3 direction = wristTarget-arm.position;
        if (direction.sqrMagnitude < .000001f) return;
        float upperLength = Vector3.Distance(arm.position,elbow.position);
        float lowerLength = Vector3.Distance(elbow.position,hand.position);
        float reach = Mathf.Clamp(direction.magnitude,Mathf.Abs(upperLength-lowerLength)+.0001f,
            upperLength+lowerLength-.0001f);
        Vector3 axis = direction.normalized;
        Vector3 bend = Vector3.ProjectOnPlane(player.right*.55f-Vector3.up,axis).normalized;
        float along = (upperLength*upperLength-lowerLength*lowerLength+reach*reach)/(2f*reach);
        float offset = Mathf.Sqrt(Mathf.Max(0f,upperLength*upperLength-along*along));
        AimBone(arm,elbow,axis*along+bend*offset,1f);
        AimBone(elbow,hand,wristTarget-elbow.position,1f);
        if (handRotation.HasValue) hand.rotation = handRotation.Value;
    }

    void DrawFinale()
    {
        var color = GUI.color;
        GUI.color = Color.black;
        float bar = Screen.height*.09f;
        GUI.DrawTexture(new Rect(0,0,Screen.width,bar),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0,Screen.height-bar,Screen.width,bar),Texture2D.whiteTexture);
        GUI.color = color;
        if (string.IsNullOrEmpty(finaleCaption)) return;
        var subtitle = new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter,fontSize=18 };
        GUI.Label(new Rect(0,Screen.height-bar,Screen.width,bar),finaleCaption,subtitle);
    }

    void DrawPortraitRestoration()
    {
        portraitCaption ??= new GUIStyle(GUI.skin.label) { fontSize=15, wordWrap=true };
        portraitRecordHeading ??= new GUIStyle(GUI.skin.label) { fontSize=17, fontStyle=FontStyle.Bold };
        if (portraitAnimating) { DrawFinale(); return; }
        headingStyle ??= new GUIStyle(GUI.skin.label) { fontSize=23, fontStyle=FontStyle.Bold };
        const float width=644f, height=417f;
        float scale=Mathf.Min(1.15f, (Screen.width-22f)/width, (Screen.height-22f)/height);
        if (scale<=0) return;
        var originalMatrix=GUI.matrix;
        var originalColor=GUI.color;
        GUI.color=new Color(.03f,.022f,.017f,.73f);
        GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
        GUI.matrix=originalMatrix*Matrix4x4.TRS(new Vector3((Screen.width-width*scale)/2,(Screen.height-height*scale)/2),
            Quaternion.identity, new Vector3(scale,scale,1f));
        GUI.color=new Color(.13f,.092f,.066f);
        GUI.DrawTexture(new Rect(0,0,width,height),Texture2D.whiteTexture);
        GUI.color=new Color(.72f,.53f,.31f);
        GUI.DrawTexture(new Rect(0,0,width,3),Texture2D.whiteTexture);
        GUI.color=originalColor;
        GUI.Label(new Rect(22,16,595,34),PortraitRestored ? "THE PORTRAIT RESTORED" : "RESTORE THE ZEUGMA PORTRAIT",headingStyle);
        var board=new Rect(28,65,318,318);
        GUI.Box(new Rect(board.x-5,board.y-5,board.width+10,board.height+10),GUIContent.none);

        if (PortraitRestored)
        {
            GUI.DrawTexture(board,ZeugmaMosaic.Portrait,ScaleMode.StretchToFill);
            GUI.Label(new Rect(373,69,241,29),"Father's final letter",portraitRecordHeading);
            GUI.Label(new Rect(373,105,243,250),FinalLetter,portraitCaption);
        }
        else
        {
            for (int i=0;i<ZeugmaMosaic.PieceCount;i++)
            {
                Rect slot=ZeugmaMosaic.PieceSlot(board,i);
                slot=new Rect(slot.x+2,slot.y+2,slot.width-4,slot.height-4);
                if ((placedPortrait & 1 << i)!=0) ZeugmaMosaic.DrawPiece(slot,i);
                else if(GUI.Button(slot,GUIContent.none)) PlacePortraitPiece(i);
            }
            GUI.Label(new Rect(373,66,241,50),incorrectPortraitSlot
                ? "That piece belongs in a different space."
                : "Choose a piece and match its pattern to an empty space.",portraitCaption);
            for (int i=0;i<ZeugmaMosaic.PieceCount;i++)
            {
                if ((placedPortrait & 1 << i)!=0) continue;
                var tile=new Rect(374+(i%4)*58,130,51,101);
                if (selectedPortraitPiece==i)
                {
                    GUI.color=new Color(.74f,.57f,.30f);
                    GUI.DrawTexture(new Rect(tile.x-2,tile.y-2,tile.width+4,tile.height+4),Texture2D.whiteTexture);
                    GUI.color=originalColor;
                }
                ZeugmaMosaic.DrawPiece(tile,i);
                if(GUI.Button(tile,GUIContent.none,GUIStyle.none)) SelectPortraitPiece(i);
            }
        }
        if (GUI.Button(new Rect(502,365,112,27),PortraitRestored ? "Continue" : "Back"))
        {
            if (PortraitRestored) ContinueFromFinalLetter();
            else ResumeExploring();
        }
        GUI.matrix=originalMatrix;
        GUI.color=originalColor;
    }
}
