// Lundun → 21  Building Kit (L1)
// Paints the two building atlases (LundunBuildingKitArt), makes the Bld_Kit_A / Bld_Kit_B materials, then runs
// Lundun → 13 so the city's buildings are rebuilt with the kit and the shop fronts follow the new building types.
// Every plot stays exactly where it was. Afterwards: Lundun → 3 Bake Navigation, then Cmd+S.
// Lundun → 21b puts the old plain boxes back (and remembers that until you run 21 again).
// G8.6a: also paints the normal maps (Kit_A_Normal / Kit_B_Normal) and puts them on the kit materials; the meshes
// that use the kit get tangents (LundunGreyboxBuilder), which normal maps need.
using System.IO;
using LundunGreybox;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class LundunBuildingKitBuilder
{
    const string Dir = "Assets/World/Generated/BuildingKit";
    const string MatDir = "Assets/World/Materials";
    const string PrefKey = "Lundun.BuildingKit";
    const int ArtVersion = 10;                       // 2 = L5 window light variety, 3 = L6 railway strips, 4 = E7 Wheel signs, 5 = E1 Brixtun signs, 6 = E2 Brixtun girders + station board, 7 = G8.6a depth, normal maps, window columns, two shades, 8 = G8.6a Pass 2 wall wear, 9 = G8.6a Pass 3 glass blinds, normal maps off, 10 = G8.8a atlas C (modern London). Bump when the painting code changes, so the atlases are redrawn

    static LundunBuildingKitBuilder() { Generator.UseBuildingKit = EditorPrefs.GetBool(PrefKey, true); }

    [MenuItem("Lundun/21  Building Kit (L1)", false, 23)]
    public static void Build()
    {
        EditorPrefs.SetBool(PrefKey, true);
        Generator.UseBuildingKit = true;
        if (!EnsureMaterials(true)) return;
        LundunDressingBuilder.Build();             // rebuilds World/Buildings with the kit, and re-dresses the streets
        if (File.Exists("Assets/Resources/LundunTowers.json")) AssetDatabase.ImportAsset("Assets/Resources/LundunTowers.json");   // G8.8a Pass 2: the towers, for the game
        RegisterWindowGlow();
        Debug.Log("[Lundun] Building kit in. Next: Lundun → 3 Bake Navigation, then Cmd+S.");
    }

    [MenuItem("Lundun/21b Building Kit – Back to Boxes", false, 24)]
    public static void Undo()
    {
        EditorPrefs.SetBool(PrefKey, false);
        Generator.UseBuildingKit = false;
        LundunDressingBuilder.Build();
        Debug.Log("[Lundun] Plain buildings back (Lundun → 21 brings the kit back). Then Lundun → 3 Bake Navigation, Cmd+S.");
    }

    // ------------------------------------------------------------------ materials
    /// Makes sure both kit materials and their textures exist. force = redraw the textures.
    public static bool EnsureMaterials(bool force = false)
    {
        Ensure("Assets", "World"); Ensure("Assets/World", "Generated"); Ensure("Assets/World/Generated", "BuildingKit"); Ensure("Assets/World", "Materials");
        string vfile = Dir + "/version.txt";
        bool redraw = force || !File.Exists(vfile) || File.ReadAllText(vfile).Trim() != ArtVersion.ToString()
                      || AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_A.png") == null || AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_B.png") == null
                      || AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_C.png") == null
                      || (KitArt.NormalMaps && (AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_A_Normal.png") == null || AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_B_Normal.png") == null));
        try
        {
            for (int a = 0; a < KitArt.Atlases; a++)                  // G8.8a: A, B and C
            {
                string n = a == 0 ? "A" : a == 1 ? "B" : "C";
                if (redraw)
                {
                    EditorUtility.DisplayProgressBar("Lundun", "Painting the building atlas " + n + "…", 0.1f + a * 0.28f);
                    KitArt.Atlas at = KitArt.Paint(a);
                    SaveTexture(Dir + "/Kit_" + n + ".png", at.rgba, KitArt.W, KitArt.H, true);
                    SaveTexture(Dir + "/Kit_" + n + "_Glow.png", at.glow, KitArt.GlowW, KitArt.GlowH, false);
                    if (KitArt.NormalMaps) SaveNormalMap(Dir + "/Kit_" + n + "_Normal.png", at.normal, KitArt.W, KitArt.H);      // G8.6a
                    else AssetDatabase.DeleteAsset(Dir + "/Kit_" + n + "_Normal.png");                                         // G8.6a Pass 3: off (memory)
                }
                MakeMaterial(a);
            }
            if (redraw) { File.WriteAllText(vfile, ArtVersion.ToString()); AssetDatabase.ImportAsset(vfile); }
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Lundun", "Building kit failed: " + e.Message + "\n\nThe Console has the details — copy them to Claude.", "OK");
            return false;
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.SaveAssets();
        return true;
    }

    /// The material for one of the kit names (Bld_Kit_A / Bld_Kit_B), created if needed.
    public static Material MaterialFor(string name)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null && m.GetTexture("_BaseMap") != null) return m;
        EnsureMaterials();
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    static Material MakeMaterial(int atlas)
    {
        string name = atlas == 0 ? Generator.KitMatA : atlas == 1 ? Generator.KitMatB : Generator.KitMatC, n = atlas == 0 ? "A" : atlas == 1 ? "B" : "C";
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_" + n + ".png"));
        m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero);
        m.SetColor("_BaseColor", Color.white);
        // smoothness comes from the atlas alpha: glass shiny, brick and concrete matte
        m.SetFloat("_SmoothnessTextureChannel", 1f);
        m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        m.SetFloat("_Smoothness", 0.8f);
        m.SetFloat("_Metallic", 0f);
        // lit windows at night (LundunLighting turns this up and down with the clock)
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_" + n + "_Glow.png"));
        if (!m.HasProperty("_EmissionColor") || m.GetColor("_EmissionColor").maxColorComponent < 0.01f) m.SetColor("_EmissionColor", Color.white * 1.3f);
        // G8.6a: the relief (URP Lit's own normal map slot; the meshes carry tangents)
        Texture2D nm = KitArt.NormalMaps ? AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/Kit_" + n + "_Normal.png") : null;
        if (nm == null)
        {
            // G8.6a Pass 3: normal maps switched off (KitArt.NormalMaps) — the painted depth stays, no tangents, no map
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
        }
        else
        {
            m.SetTexture("_BumpMap", nm);
            m.SetTextureScale("_BumpMap", Vector2.one); m.SetTextureOffset("_BumpMap", Vector2.zero);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void SaveTexture(string path, byte[] rgba, int w, int h, bool albedo)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.LoadRawTextureData(rgba); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = true; ti.mipmapEnabled = true;
        ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;     // walls repeat along, strips never wrap up/down
        ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = albedo ? 4 : 1;
        ti.alphaSource = albedo ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        ti.alphaIsTransparency = false;
        ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.CompressedHQ;
        TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("iPhone");
        ps.overridden = true; ps.maxTextureSize = 4096;
        ps.format = albedo ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_6x6;
        ps.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SetPlatformTextureSettings(ps);
        ti.SaveAndReimport();
    }

    /// G8.6a: the normal map: imported as a normal map (linear), repeating along the walls, ASTC 6×6 on iPhone.
    static void SaveNormalMap(string path, byte[] rgba, int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        t.LoadRawTextureData(rgba); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.NormalMap;
        ti.convertToNormalmap = false;
        ti.sRGBTexture = false; ti.mipmapEnabled = true;
        ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
        ti.filterMode = FilterMode.Trilinear; ti.anisoLevel = 4;
        ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.CompressedHQ;
        TextureImporterPlatformSettings ps = ti.GetPlatformTextureSettings("iPhone");
        ps.overridden = true; ps.maxTextureSize = 4096;
        ps.format = TextureImporterFormat.ASTC_6x6;
        ps.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SetPlatformTextureSettings(ps);
        ti.SaveAndReimport();
    }

    /// The day/night clock drives window glow through LundunLighting's window materials: add the kit's.
    public static void RegisterWindowGlow()
    {
        LundunLighting ll = null;
        foreach (LundunLighting l in Object.FindObjectsByType<LundunLighting>(FindObjectsInactive.Include)) { ll = l; break; }
        if (ll == null) { Debug.LogWarning("[Lundun] No LundunLighting in the scene — windows won't follow the clock (run Lundun → Lighting → Rebuild Lighting Rig)."); return; }
        SerializedObject so = new SerializedObject(ll);
        SerializedProperty arr = so.FindProperty("windowMaterials");
        if (arr == null) return;
        foreach (string name in new[] { Generator.KitMatA, Generator.KitMatB, Generator.KitMatC })
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat");
            if (m == null) continue;
            bool found = false;
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == m) found = true;
            if (found) continue;
            arr.arraySize++;
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = m;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        if (ll.preset != null) ll.Apply(ll.preset.look);
        EditorUtility.SetDirty(ll);
    }

    static void Ensure(string parent, string child) { if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent, child); }
}
