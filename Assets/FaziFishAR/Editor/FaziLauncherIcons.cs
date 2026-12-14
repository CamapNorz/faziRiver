using System;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

public static class FaziLauncherIcons
{
    const string Root = "Assets/FaziFishAR/Brand/";
    [MenuItem("Tools/Fazi Fish AR/Apply Android launcher icon")]
    public static void ApplyAndroid()
    {
        var background = Load("FaziLauncherBackground.png");
        var foreground = Load("FaziLauncherForeground.png");
        Set(AndroidPlatformIconKind.Adaptive, background, foreground);
        AssetDatabase.SaveAssets();
        Debug.Log("FAZI_ANDROID_LAUNCHER_ICONS_VERIFIED");
    }
    static Texture2D Load(string file)
    {
        var image = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + file);
        if (image == null || image.width != 1024 || image.height != 1024)
            throw new InvalidOperationException("Launcher asset missing or not 1024 x 1024: " + file);
        return image;
    }
    static void Set(PlatformIconKind kind, params Texture2D[] textures)
    {
        var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
        if (icons.Length == 0) throw new InvalidOperationException("No launcher slots for " + kind);
        foreach (var slot in icons) slot.SetTextures(textures);
        PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        foreach (var slot in PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind))
            for (int layer = 0; layer < textures.Length; layer++)
                if (slot.GetTexture(layer) != textures[layer])
                    throw new InvalidOperationException("Launcher layer did not persist: " + kind);
    }
}