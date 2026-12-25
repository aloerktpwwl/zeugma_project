using UnityEngine;

public static class HippodromeEntrance
{
    public static void Initialize(GameObject world)
    {
        var oldRamp = GameObject.Find("Hippodrome Entrance");
        if (oldRamp) Object.Destroy(oldRamp);
        Transform hip=null;
        foreach(var t in world.GetComponentsInChildren<Transform>())
            if(t.name=="Hippodrome") { hip=t; break; }
        var source=Resources.Load<GameObject>("Hippodrome_Open");
        var replacementMeshFilter= source ? source.GetComponentInChildren<MeshFilter>() : null;
        var currentMeshFilter=hip ? hip.GetComponent<MeshFilter>() : null;
        if(!currentMeshFilter || !currentMeshFilter.sharedMesh || !replacementMeshFilter || !replacementMeshFilter.sharedMesh)
        { Debug.LogWarning("Hippodrome entrance mesh was not found."); return; }
        var a=currentMeshFilter.sharedMesh.bounds; var b=replacementMeshFilter.sharedMesh.bounds;
        if(Vector3.Distance(a.center,b.center)>.01f || Vector3.Distance(a.size,b.size)>.01f)
        { Debug.LogWarning("Hippodrome entrance geometry does not match: " + a + " / " + b); return; }
        currentMeshFilter.sharedMesh=replacementMeshFilter.sharedMesh;
        var collider=hip.GetComponent<MeshCollider>();
        if(collider) { collider.sharedMesh=null; collider.sharedMesh=replacementMeshFilter.sharedMesh; }
        Physics.SyncTransforms();
        Debug.Log("Hippodrome entrance opened.");
    }
}
