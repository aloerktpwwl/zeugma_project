using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class ZeugmaTextureSetup
{
    const string Key="ZeugmaDokuBagla_20261217_v1";
    static ZeugmaTextureSetup(){if(!SessionState.GetBool(Key,false) && !File.Exists("Assets/BlenderDeneme/texture_report.txt")){ EditorApplication.delayCall+=Begin; }}
    static void Begin(){if(EditorApplication.isPlayingOrWillChangePlaymode){EditorApplication.playModeStateChanged+=OnPlayMode;EditorApplication.isPlaying=false;}else Apply();}
    static void OnPlayMode(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredEditMode){EditorApplication.playModeStateChanged-=OnPlayMode;EditorApplication.delayCall+=Apply;}}
    static void Apply()
    {
        if(SessionState.GetBool(Key,false))return;
        if(SceneManager.GetActiveScene().name!="Blender_Karsilastirma"){Debug.LogWarning("Textures were not applied because the comparison scene is not open.");return;}
        SessionState.SetBool(Key,true);
        try{
            const string baseDir="Assets/BlenderDeneme";
            var root=SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g=>g.activeSelf && g.name=="Zeugma_Converted");
            if(!root)throw new Exception("Active Blender model was not found.");
            var maps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);string name=null;
            foreach(var raw in File.ReadAllLines(baseDir+"/materials.txt")){
                var line=raw.Trim();if(line.StartsWith("newmtl "))name=line.Substring(7).Trim();
                else if(name!=null && line.StartsWith("map_Kd "))maps[name]=Path.GetFileName(line.Substring(7).Trim().Replace('\\','/'));
            }
            string dir=baseDir+"/DokuMalzemeleri"; if(!AssetDatabase.IsValidFolder(dir))AssetDatabase.CreateFolder(baseDir,"DokuMalzemeleri");
            var shader=Shader.Find("Universal Render Pipeline/Lit");if(!shader)throw new Exception("URP shader not found.");
            var cache=new Dictionary<string,Material>(StringComparer.OrdinalIgnoreCase);var missing=new HashSet<string>();int slots=0;
            foreach(var rend in root.GetComponentsInChildren<Renderer>(true)){
                var mats=rend.sharedMaterials;bool changed=false;
                for(int i=0;i<mats.Length;i++){
                    if(!mats[i])continue;var key=mats[i].name.Replace(" (Instance)","").Trim();
                    string file;if(!maps.TryGetValue(key,out file)){missing.Add(key);continue;}
                    Material material;if(!cache.TryGetValue(key,out material)){
                        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(baseDir+"/textures/"+file);
                        if(!tex){missing.Add(key+" missing texture "+file);continue;}
                        string path=dir+"/"+key+".mat";material=AssetDatabase.LoadAssetAtPath<Material>(path);
                        if(!material){material=new Material(shader);AssetDatabase.CreateAsset(material,path);}
                        material.SetTexture("_BaseMap",tex);material.SetColor("_BaseColor",Color.white);material.SetFloat("_Smoothness",.12f);EditorUtility.SetDirty(material);cache[key]=material;
                    }
                    mats[i]=material;changed=true;slots++;
                }
                if(changed){Undo.RecordObject(rend,"Apply Zeugma textures");rend.sharedMaterials=mats;PrefabUtility.RecordPrefabInstancePropertyModifications(rend);EditorUtility.SetDirty(rend);}
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.scene);EditorSceneManager.SaveScene(root.scene);
            string report="Mapped slots: "+slots+"; created materials: "+cache.Count+"; unmatched: "+string.Join(", ",missing.OrderBy(x=>x));
            File.WriteAllText(baseDir+"/texture_report.txt",report);AssetDatabase.Refresh();Debug.Log("Zeugma texture repair: "+report);
        }catch(Exception e){Debug.LogError("Zeugma texture repair failed: "+e);}
    }
}

