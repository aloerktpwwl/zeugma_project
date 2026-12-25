using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Animations;

public sealed class AnimatedHorse : MonoBehaviour
{
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable current, previous;
    AnimationClip idle, walk, canter, playing;
    float fade;

    public bool Initialize(GameObject model)
    {
        var animator=model.GetComponentInChildren<Animator>();
        if (!animator) animator=model.AddComponent<Animator>();
        animator.applyRootMotion=false;
        foreach(var clip in Resources.LoadAll<AnimationClip>("Warhorse_Lite"))
        {
            var n=clip.name.ToLowerInvariant();
            if(n.Contains("idle_loop")) idle=clip;
            else if(n.Contains("walk_loop")) walk=clip;
            else if(n.Contains("canter_loop")) canter=clip;
        }
        if(!idle || !walk || !canter) { Debug.LogWarning("Horse animation clips are missing."); return false; }
        var color=Resources.Load<Texture2D>("Warhorse_BaseColor");
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        if(shader && color) foreach(var renderer in model.GetComponentsInChildren<Renderer>())
        {
            var mat=new Material(shader); mat.SetTexture("_BaseMap",color); mat.SetFloat("_Smoothness",.25f);
            var materials=renderer.sharedMaterials;
            for(int i=0;i<materials.Length;i++) materials[i]=mat;
            renderer.materials=materials;
        }
        graph=PlayableGraph.Create("Horse animations");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer=AnimationMixerPlayable.Create(graph,2);
        var output=AnimationPlayableOutput.Create(graph,"Horse",animator);
        output.SetSourcePlayable(mixer); graph.Play();
        CrossfadeTo(idle);
        return true;
    }
    public void SetSpeed(float speed)
    {
        if(!graph.IsValid()) return;
        CrossfadeTo(speed < .04f ? idle : speed < .72f ? walk : canter);
        if(fade<1f)
        {
            fade=Mathf.MoveTowards(fade,1f,Time.deltaTime/.2f);
            mixer.SetInputWeight(0,1f-fade); mixer.SetInputWeight(1,fade);
            if(fade>=1f && previous.IsValid()){mixer.DisconnectInput(0);previous.Destroy();}
        }
        if(current.IsValid() && playing && playing.length>0 && current.GetTime()>=playing.length)
            current.SetTime(current.GetTime()%playing.length);
    }
    void CrossfadeTo(AnimationClip clip)
    {
        if(!clip || clip==playing) return;
        if(previous.IsValid()) previous.Destroy();
        mixer.DisconnectInput(0);mixer.DisconnectInput(1);
        previous=current;current=AnimationClipPlayable.Create(graph,clip);
        current.SetDuration(double.PositiveInfinity);
        if(previous.IsValid()) graph.Connect(previous,0,mixer,0);
        graph.Connect(current,0,mixer,1);
        fade=previous.IsValid()?0f:1f;
        mixer.SetInputWeight(0,1f-fade);mixer.SetInputWeight(1,fade);playing=clip;
    }
    void OnDestroy(){if(graph.IsValid())graph.Destroy();}
}
