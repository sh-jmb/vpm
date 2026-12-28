// Mantem os materiais da chuva em ordem: religa o shader se ele mudou de lugar
// e coloca as texturas. So mexe em materiais de Assets/ChuvaNoCorpo/Gerado.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ChuvaManutencao
{
    const string PASTA = "Assets/ChuvaNoCorpo/Gerado";
    const string SHADER = "Joseph/Chuva no Corpo";
    static readonly string[,] TEX =
    {
        { "_ChuvaTexGotas", "0cc8793f7bea5e90b1868c98132b1b69" },
        { "_ChuvaTexEscorre", "07f23d30425b5602a32a7d3644bc5153" },
        { "_ChuvaTexPele", "a77df06e08c85fbb8f2e5a1d10ffc65c" }
    };

    static ChuvaManutencao() { EditorApplication.delayCall += Conferir; }

    // coloca as texturas que faltam. Retorna true se mudou algo
    public static bool PorTexturas(Material m)
    {
        bool mudou = false;
        for (int i = 0; i < TEX.GetLength(0); i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(TEX[i, 1]);
            if (string.IsNullOrEmpty(p) || !m.HasProperty(TEX[i, 0])) continue;
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp != null && (imp.sRGBTexture || !imp.streamingMipmaps))
            {
                imp.sRGBTexture = false; // sao dados, nao cor
                imp.streamingMipmaps = true;
                imp.SaveAndReimport();
            }
            if (m.GetTexture(TEX[i, 0]) != null) continue;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t == null) continue;
            m.SetTexture(TEX[i, 0], t);
            mudou = true;
        }
        if (mudou) EditorUtility.SetDirty(m);
        return mudou;
    }

    static void Conferir()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !AssetDatabase.IsValidFolder(PASTA)) return;
        Shader sh = Shader.Find(SHADER);
        if (sh == null) return;
        bool salvar = false;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { PASTA }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            Material m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) continue;
            bool perdido = m.shader == null || m.shader.name == "Hidden/InternalErrorShader";
            if (perdido && p.Contains("_Chuva")) { m.shader = sh; EditorUtility.SetDirty(m); salvar = true; }
            if (m.shader != sh) continue;
            if (PorTexturas(m)) { salvar = true; Debug.Log("Chuva no Corpo: texturas colocadas em " + p); }
        }
        if (salvar) AssetDatabase.SaveAssets();
    }
}
#endif
