using System.IO;
using UnityEditor;

// Copied into a throwaway Unity project by Build-ShaderBundle.ps1.
public static class ShaderBundleBuilder
{
    public static void Build()
    {
        Directory.CreateDirectory("Out");
        var bundle = new AssetBundleBuild
        {
            assetBundleName = "itemsense_shaders.bundle",
            assetNames = new[] { "Assets/ItemSenseOutline.shader" }
        };
        if (BuildPipeline.BuildAssetBundles("Out", new[] { bundle }, BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64) == null)
        {
            EditorApplication.Exit(1);
        }
    }
}
