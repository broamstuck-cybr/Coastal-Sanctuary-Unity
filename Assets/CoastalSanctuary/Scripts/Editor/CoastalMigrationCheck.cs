using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using CoastalSanctuary.Editor;
using System.IO;

public static class CoastalMigrationCheck
{
    public static void Prepare()
    {
        foreach (string path in Directory.GetFiles("Assets/CoastalSanctuary/Materials", "*.mat"))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m.shader.name != "Universal Render Pipeline/Lit" &&
                m.shader.name != "Universal Render Pipeline/Unlit") continue;
            var replacement = new Material(Shader.Find("HDRP/Lit")) {name=m.name};
            replacement.SetColor("_BaseColor",m.GetColor("_BaseColor"));
            replacement.SetTexture("_BaseColorMap",m.GetTexture("_BaseMap"));
            if (m.HasProperty("_Smoothness")) replacement.SetFloat("_Smoothness",m.name=="WetSlate" ? 0.22f : m.GetFloat("_Smoothness"));
            if (m.HasProperty("_Metallic")) replacement.SetFloat("_Metallic",m.GetFloat("_Metallic"));
            if (m.HasProperty("_BumpMap")) replacement.SetTexture("_NormalMap",m.GetTexture("_BumpMap"));
            if (m.HasProperty("_EmissionColor")) replacement.SetColor("_EmissiveColor",m.GetColor("_EmissionColor")*700f);
            if (m.HasProperty("_Surface")) replacement.SetFloat("_SurfaceType",m.GetFloat("_Surface"));
            HDMaterial.ValidateMaterial(replacement);
            EditorUtility.CopySerialized(replacement, m);
            EditorUtility.SetDirty(m);
            Object.DestroyImmediate(replacement);
        }
        AssetDatabase.SaveAssets();
        SanctuaryMasterBuilder.BuildAll();
    }

    public static void Check()
    {
        ShaderUtil.allowAsyncCompilation = false;
        foreach (string path in Directory.GetFiles("Assets/CoastalSanctuary/Shaders", "*.shader"))
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);
            var mat=new Material(shader);
            for (int i=0; i<mat.passCount; ++i) ShaderUtil.CompilePass(mat,i,true);
            Debug.Log($"CHECK {shader.name} supported={shader.isSupported} passes={mat.passCount}");
            foreach (var msg in ShaderUtil.GetShaderMessages(shader))
                Debug.Log($"CHECK {shader.name}: {msg.severity} {msg.file}:{msg.line} {msg.message}");
            Object.DestroyImmediate(mat);
        }
        SanctuaryMasterBuilder.CaptureVerificationShots();
        foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
        {
            foreach(var mat in renderer.sharedMaterials)
                if (!mat || !mat.shader || !mat.shader.isSupported || mat.GetTag("RenderPipeline",false)!="HDRenderPipeline")
                    Debug.LogError($"CHECK renderer {renderer.name} material {mat} shader {(mat ? mat.shader : null)}");
        }
    }
}
