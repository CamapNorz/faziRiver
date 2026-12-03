using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class FaziFishCollectionSetupV03
{
    static readonly string[] Ids = {"01_Coarse_Head_Chub","02_Taiwan_Striped_Barb","03_Taiwan_Bitterling","04_Banarescu_Gudgeon","05_Nile_Tilapia","06_Leopard_Sailfin_Pleco"};
    static readonly int[] Counts = {6500,6500,6500,6500,7500,9214};
    [MenuItem("Tools/Fazi Fish/Build Materials and Prefabs V03")]
    public static void Run()
    {
        try {
            string script = AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("FaziFishCollectionSetupV03 t:MonoScript")[0]);
            string root = Path.GetDirectoryName(Path.GetDirectoryName(script)).Replace('\\','/');
            Directory.CreateDirectory(root+"/Materials"); Directory.CreateDirectory(root+"/Prefabs");AssetDatabase.Refresh();
            var report = new StringBuilder("Unity "+Application.unityVersion+" actual FBX import validation\n");
            var pipeline=GraphicsSettings.currentRenderPipeline;
            string shaderName=pipeline==null?"Standard":pipeline.GetType().Name.Contains("HD")?"HDRP/Lit":"Universal Render Pipeline/Lit";
            var shader=Shader.Find(shaderName);if(shader==null)throw new Exception("Missing shader "+shaderName);
            for(int i=0;i<Ids.Length;i++) {
                string id=Ids[i], path=root+"/Models/"+id+".fbx";
                var imp=AssetImporter.GetAtPath(path) as ModelImporter;if(imp==null)throw new Exception("Missing FBX "+id);
                imp.isReadable=true;imp.animationType=ModelImporterAnimationType.None;imp.importAnimation=false;imp.materialImportMode=ModelImporterMaterialImportMode.None;imp.SaveAndReimport();
                string tp=root+"/Textures/"+id+"_BaseColor.png";
                var ti=AssetImporter.GetAtPath(tp) as TextureImporter;if(ti==null)throw new Exception("Missing texture "+id);
                ti.maxTextureSize=4096;ti.sRGBTexture=true;ti.mipmapEnabled=true;ti.SaveAndReimport();
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
                string mp=root+"/Materials/"+id+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(mp);
                if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,mp);}else mat.shader=shader;
                mat.mainTexture=tex;
                foreach(string prop in new[]{"_BaseMap","_BaseColorMap","_MainTex"})if(mat.HasProperty(prop))mat.SetTexture(prop,tex);
                if(mat.HasProperty("_Metallic"))mat.SetFloat("_Metallic",.08f);
                foreach(string prop in new[]{"_Smoothness","_Glossiness"})if(mat.HasProperty(prop))mat.SetFloat(prop,.5f);
                EditorUtility.SetDirty(mat);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
                try {
                    int triangles=0;var filters=instance.GetComponentsInChildren<MeshFilter>();
                    if(filters.Length!=1)throw new Exception("Expected one mesh "+id);
                    foreach(var mf in filters){var mesh=mf.sharedMesh;triangles+=mesh.triangles.Length/3;if(mesh.uv.Length!=mesh.vertexCount)throw new Exception("Missing UV "+id);if(mesh.subMeshCount!=1)throw new Exception("Material slots "+id);}
                    if(triangles!=Counts[i])throw new Exception("Triangle mismatch "+id+" "+triangles);
                    if(tex.width!=4096||tex.height!=4096)throw new Exception("Texture dimensions "+id);
                    var renderers=instance.GetComponentsInChildren<MeshRenderer>();if(renderers.Length!=1)throw new Exception("Missing renderer "+id);
                    foreach(var r in renderers)r.sharedMaterial=mat;
                    PrefabUtility.SaveAsPrefabAsset(instance,root+"/Prefabs/"+id+".prefab");
                    report.AppendLine("PASS "+id+" | "+triangles+" triangles | 1 material | UV present | 4096 texture | bounds="+renderers[0].bounds.size.ToString("F4"));
                } finally {UnityEngine.Object.DestroyImmediate(instance);}
            }
            AssetDatabase.SaveAssets();report.AppendLine("ALL 6 PASS. Static assets. Vuforia tracking and device performance not tested.");File.WriteAllText(root+"/UNITY_VALIDATION.txt",report.ToString());Debug.Log(report);
        } catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
    }
}

