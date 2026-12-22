using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Applies the doodle look to the settings panel and popups in the open scene,
// saving the generated sprites and bold text material under Assets/UI/Doodle.
// Re-run after changing the doodle style or resizing a styled element.
public static class DoodleBaker
{
    const string Folder = "Assets/UI/Doodle";

    [MenuItem("Mel-Low/Bake Doodle UI")]
    static void Bake()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("Exit play mode before baking the doodle UI.");
            return;
        }

        if (Directory.Exists(Folder)) AssetDatabase.DeleteAsset(Folder);
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();

        int count = 0;
        DoodleSprite.Baker = tex => SaveSprite(tex, $"doodle_{count++:000}");
        DoodleStyle.MaterialBaker = SaveMaterial;
        DoodleStyle.ResetCache();

        try
        {
            foreach (var s in Object.FindObjectsByType<SettingsUI>(FindObjectsInactive.Include))
                s.ApplyDoodleStyle();
            foreach (var p in Object.FindObjectsByType<ColorPickerPopup>(FindObjectsInactive.Include))
                p.ApplyDoodleStyle();
            foreach (var a in Object.FindObjectsByType<ActivitiesMenu>(FindObjectsInactive.Include))
                a.ApplyDoodleStyle();
            foreach (var c in Object.FindObjectsByType<CalculatorPopup>(FindObjectsInactive.Include))
                c.ApplyDoodleStyle();
            foreach (var k in Object.FindObjectsByType<CheckersPopup>(FindObjectsInactive.Include))
                k.ApplyDoodleStyle();
        }
        finally
        {
            DoodleSprite.Baker = null;
            DoodleStyle.MaterialBaker = null;
            DoodleStyle.ResetCache();
        }

        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Baked {count} doodle sprites into {Folder} and saved {scene.name}.");
    }

    static Sprite SaveSprite(Texture2D tex, string name)
    {
        string path = $"{Folder}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType         = TextureImporterType.Sprite;
        importer.spriteImportMode    = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled       = false;
        importer.npotScale           = TextureImporterNPOTScale.None;
        importer.filterMode          = FilterMode.Bilinear;
        importer.wrapMode            = TextureWrapMode.Clamp;
        importer.textureCompression  = TextureImporterCompression.Uncompressed;
        importer.spritePixelsPerUnit = 100f;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Material SaveMaterial(Material mat)
    {
        string path = $"{Folder}/DoodleThick.mat";
        AssetDatabase.CreateAsset(mat, path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }
}
