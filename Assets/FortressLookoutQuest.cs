using System.Collections;
using UnityEngine;

public sealed partial class InheritanceChestQuest
{
    const int FortressFragment = 3;
    // The raised stone immediately beside the city-facing embrasure.
    static readonly Vector2 LookoutStone = new(-52.049f,-14.8295f);
    Transform lookoutCover;
    MeshFilter lookoutWall;
    Mesh originalLookoutMesh, lookoutWallMesh, lookoutStoneMesh;
    Vector3 lookoutStoneCenter;
    Vector3 lookoutCoverRest, lookoutFloor, lookoutBridge;
    bool lookoutSurveyed;
    float lookoutConfirmationEnds;
    Vector3 LookoutTouchPoint => LookoutRewardPoint + Vector3.left*.08f;
    Vector3 LookoutRewardPoint => new(lookoutStoneCenter.x,lookoutFloor.y+.098f,lookoutStoneCenter.z);

    void BuildFortressLookout(Transform city)
    {
        var fortress = city.Find("Fortress");
        var bridge = city.Find("StoneBridge");
        if (!fortress || !bridge || !bridge.TryGetComponent<Renderer>(out var bridgeRenderer)) return;
        var stone = new Vector3(LookoutStone.x,0f,LookoutStone.y);
        var landing = new Vector3(-52.30f,0f,LookoutStone.y);
        if (!FindLookoutSurface(fortress,stone,out var stoneTop) ||
            !FindLookoutSurface(fortress,landing,out lookoutFloor)) return;
        float rise = stoneTop.y-lookoutFloor.y;
        if (rise < .145f || rise > .178f || !SeparateLookoutStone(fortress,stoneTop)) return;

        lookoutBridge = bridgeRenderer.bounds.center;
        var recess = MakeMaterial(new Color(.18f,.145f,.105f));
        var cache = new GameObject("Recess beneath the parapet stone").transform;
        cache.SetParent(transform,false);
        cache.position = LookoutRewardPoint;
        Box(cache,"Recess shadow",Vector3.down*.004f,new Vector3(.049f,.002f,.060f),recess);
    }

    bool SeparateLookoutStone(Transform fortress,Vector3 top)
    {
        if (!fortress.TryGetComponent<MeshFilter>(out var filter) ||
            !fortress.TryGetComponent<MeshRenderer>(out var renderer) ||
            !filter.sharedMesh || !filter.sharedMesh.isReadable) return false;

        var source = filter.sharedMesh;
        var vertices = source.vertices;
        var inside = new bool[vertices.Length];
        var selection = new Bounds(top-Vector3.up*.035f,new Vector3(.080f,.076f,.095f));
        for (int i=0;i<vertices.Length;i++)
            inside[i]=selection.Contains(fortress.TransformPoint(vertices[i]));

        var wall = new System.Collections.Generic.List<int>[source.subMeshCount];
        var stone = new System.Collections.Generic.List<int>[source.subMeshCount];
        int selected = 0;
        for (int slot=0;slot<source.subMeshCount;slot++)
        {
            wall[slot]=new();
            stone[slot]=new();
            var triangles=source.GetTriangles(slot);
            for (int i=0;i<triangles.Length;i+=3)
            {
                int a=triangles[i], b=triangles[i+1], c=triangles[i+2];
                bool moves=inside[a] && inside[b] && inside[c];
                var destination=moves ? stone[slot] : wall[slot];
                destination.Add(a);
                destination.Add(b);
                destination.Add(c);
                if (moves) selected++;
            }
        }
        if (selected != 12) return false;

        lookoutWall=filter;
        originalLookoutMesh=source;
        lookoutWallMesh=Instantiate(source);
        lookoutStoneMesh=Instantiate(source);
        for (int slot=0;slot<source.subMeshCount;slot++)
        {
            lookoutWallMesh.SetTriangles(wall[slot],slot,false);
            lookoutStoneMesh.SetTriangles(stone[slot],slot,false);
        }

        lookoutCover=new GameObject("Sliding parapet stone",typeof(MeshFilter),typeof(MeshRenderer)).transform;
        lookoutCover.SetParent(fortress,false);
        lookoutCover.GetComponent<MeshFilter>().sharedMesh=lookoutStoneMesh;
        lookoutCover.GetComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
        lookoutWall.sharedMesh=lookoutWallMesh;
        lookoutCoverRest=lookoutCover.position;
        lookoutStoneCenter=selection.center;
        return true;
    }

    void DisposeLookoutStone()
    {
        if (lookoutWall && lookoutWall.sharedMesh==lookoutWallMesh)
            lookoutWall.sharedMesh=originalLookoutMesh;
        if (lookoutCover) Destroy(lookoutCover.gameObject);
        if (lookoutWallMesh) Destroy(lookoutWallMesh);
        if (lookoutStoneMesh) Destroy(lookoutStoneMesh);
    }
    static bool FindLookoutSurface(Transform fortress,Vector3 point,out Vector3 surface)
    {
        // Scan between the courtyard and tower caps, following the lowered fortress geometry.
        surface = Vector3.zero;
        bool found = false;
        foreach (var hit in Physics.RaycastAll(point+Vector3.up*9f,Vector3.down,7f,~0,QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(fortress) || hit.normal.y<.55f || (found && hit.point.y<=surface.y))
                continue;
            surface=hit.point;
            found=true;
        }
        return found;
    }

    bool OnFortressLookout()
    {
        Vector3 local = player.position-lookoutFloor;
        return Mathf.Abs(local.x)<.53f && Mathf.Abs(local.z)<.53f && Mathf.Abs(local.y)<.18f;
    }

    void UpdateLookoutSurvey()
    {
        if (!lookoutCover || lookoutSurveyed || !collected || !lodestoneTaken || stage!=StoryStage.Explore ||
            !travel || !travel.enabled || travel.IsMapOpen || travel.IsMounted || !OnFortressLookout()) return;
        var camera=Camera.main;
        if (!camera) return;
        Vector3 view=Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized;
        Vector3 bridge=Vector3.ProjectOnPlane(lookoutBridge-player.position,Vector3.up).normalized;
        Vector3 track=Vector3.ProjectOnPlane(ObeliskBase-player.position,Vector3.up).normalized;
        if (Vector3.Dot(view,bridge)<.91f || Vector3.Dot(view,track)<.91f) return;
        lookoutSurveyed=true;
        lookoutConfirmationEnds=Time.unscaledTime+4.5f;
    }

    bool DrawLookoutHint()
    {
        if (!lookoutCover || !collected || !lodestoneTaken || !hiddenFragments[FortressFragment] ||
            stage!=StoryStage.Explore || !OnFortressLookout()) return false;
        string hint;
        if (!lookoutSurveyed) hint="Look out toward the bridge and the racecourse.";
        else if (NearbyFragment(InteractDistance)==FortressFragment) hint="Use lodestone: E";
        else if (!lodestoneEquipped) hint="Take out the lodestone: I";
        else if (Time.unscaledTime<lookoutConfirmationEnds) hint="Both landmarks are in sight. Check the raised stone on the parapet.";
        else return false;
        GUI.Box(new Rect((Screen.width-405f)*.5f,Screen.height-125f,405f,35f),hint);
        return true;
    }

    IEnumerator OpenLookoutStone()
    {
        stage=StoryStage.FortressReveal;
        SuspendControls();
        Camera shot=Camera.main;
        Vector3 target=LookoutRewardPoint;
        Vector3 city=Vector3.ProjectOnPlane(lookoutBridge-target,Vector3.up).normalized;
        Vector3 side=Vector3.Cross(Vector3.up,city);
        yield return MoveSkiffCamera(shot,target-city*.35f+side*.21f+Vector3.up*.18f,target+city*.10f,.66f);
        yield return MoveLookoutCover(true);
    }

    IEnumerator MoveLookoutCover(bool open)
    {
        float duration=open ? .95f : 1.15f;
        for (float t=0;t<duration;t+=Mathf.Min(Time.unscaledDeltaTime,.055f))
        {
            float progress=Ease(t/duration);
            SetLookoutCover(open ? progress : 1f-progress);
            yield return null;
        }
        SetLookoutCover(open ? 1f : 0f);
        if (!open)
        {
            movement.GetFollowView(out var position,out var rotation);
            yield return MoveSkiffCamera(Camera.main,position,position+rotation*Vector3.forward,.48f);
        }
    }

    void SetLookoutCover(float progress)
    {
        lookoutCover.position=lookoutCoverRest+Vector3.back*.112f*progress;
    }
}
