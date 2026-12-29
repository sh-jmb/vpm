// Aplica, remove e converte a chuva. Ela fica num objeto a parte dentro do avatar,
// sem trocar a malha nem os materiais dele.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

public static class ChuvaNoCorpoEditor
{
    const string PASTA = "Assets/ChuvaNoCorpo/Gerado";
    const string SHADER = "Joseph/Chuva no Corpo";
    public const string OBJETO = "Chuva no Corpo";
    public static ChuvaNoCorpo Achar(SkinnedMeshRenderer r)
    {
        return r.transform.root.GetComponentsInChildren<ChuvaNoCorpo>(true).FirstOrDefault(c => c.malha == r);
    }

    static void SairDoPlay()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Saia do modo Play primeiro. O que e feito durante o Play se perde.");
    }

    public static ChuvaNoCorpo Aplicar(SkinnedMeshRenderer r, int[] partes, Material mat, int[] tipos = null)
    {
        SairDoPlay();
        if (EditorUtility.IsPersistent(r)) throw new Exception("Use o avatar que esta na cena.");
        var av = r.GetComponentInParent<VRCAvatarDescriptor>(true);
        if (av == null) throw new Exception("Esta malha nao esta dentro de um avatar do VRChat (VRC Avatar Descriptor).");
        if (Achar(r) != null) throw new Exception("A chuva ja esta aplicada nesta malha.");
        string erro = ChuvaMalha.Problema(r, partes);
        if (erro != null) throw new Exception(erro);
        // um rascunho da janela vira arquivo do projeto
        if (mat == null || !EditorUtility.IsPersistent(mat)) mat = NovoMaterial(r, mat);
        GameObject go = Objeto(av);
        ChuvaNoCorpo c = Undo.AddComponent<ChuvaNoCorpo>(go);
        c.malha = r;
        c.tipos = ChuvaMalha.Tipos(r, partes, tipos).Zip(partes, (t, p) => new { t, p }).OrderBy(x => x.p).Select(x => x.t).ToArray();
        c.partes = partes.OrderBy(x => x).ToArray();
        c.material = mat;
        EditorUtility.SetDirty(c);
        ChuvaPrevia.Reconferir();
        return c;
    }

    // o objeto que guarda a chuva (e o menu) dentro do avatar
    public static GameObject Objeto(VRCAvatarDescriptor av)
    {
        Transform t = av.transform.Find(OBJETO);
        if (t != null) return t.gameObject;
        var go = new GameObject(OBJETO);
        go.transform.SetParent(av.transform, false);
        Undo.RegisterCreatedObjectUndo(go, "Aplicar chuva");
        return go;
    }

    // material novo, so na memoria
    public static Material Rascunho()
    {
        Shader sh = Shader.Find(SHADER);
        if (sh == null) throw new Exception("Shader nao encontrado: " + SHADER);
        var m = new Material(sh);
        ChuvaManutencao.PorTexturas(m);
        return m;
    }

    static Material NovoMaterial(SkinnedMeshRenderer r, Material modelo)
    {
        Directory.CreateDirectory(PASTA);
        AssetDatabase.Refresh();
        Material mat = modelo != null ? new Material(modelo) { hideFlags = HideFlags.None } : Rascunho();
        string limpo = string.Join("_", r.name.Split(Path.GetInvalidFileNameChars()));
        AssetDatabase.CreateAsset(mat, AssetDatabase.GenerateUniqueAssetPath(PASTA + "/" + limpo + "_Chuva.mat"));
        AssetDatabase.SaveAssets();
        return mat;
    }

    public static void Remover(ChuvaNoCorpo c)
    {
        GameObject go = c.gameObject;
        Undo.DestroyObjectImmediate(c);
        // sem nenhuma chuva sobrando, o menu dela tambem sai
        if (go.name == OBJETO && go.GetComponent<ChuvaNoCorpo>() == null && !PrefabUtility.IsPartOfPrefabInstance(go)) Undo.DestroyObjectImmediate(go);
        ChuvaPrevia.Reconferir();
    }

    // ---- avatares feitos ate a versao 1.0.x, em que a malha era trocada na cena ----

    public static bool Antiga(SkinnedMeshRenderer r)
    {
        string p = AssetDatabase.GetAssetPath(r.sharedMesh);
        return !string.IsNullOrEmpty(p) && p.StartsWith(PASTA + "/");
    }

    static Mesh Original(Mesh copia)
    {
        AssetImporter imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(copia));
        string[] d = (imp.userData ?? "").Split('|');
        if (d.Length == 2)
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(d[0])))
            {
                string g; long id;
                if (o is Mesh && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out g, out id) && id.ToString() == d[1]) return (Mesh)o;
            }
        throw new Exception("Nao achei a malha original. Recoloque pelo campo Mesh do Skinned Mesh Renderer.");
    }

    public static void Restaurar(SkinnedMeshRenderer r)
    {
        SairDoPlay();
        Mesh orig = Original(r.sharedMesh);
        Undo.RecordObject(r, "Devolver malha original");
        var pesos = new float[r.sharedMesh.blendShapeCount];
        for (int i = 0; i < pesos.Length; i++) pesos[i] = r.GetBlendShapeWeight(i);
        r.sharedMaterials = r.sharedMaterials.Take(orig.subMeshCount).ToArray();
        r.sharedMesh = orig;
        for (int i = 0; i < pesos.Length && i < orig.blendShapeCount; i++) r.SetBlendShapeWeight(i, pesos[i]);
        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        EditorUtility.SetDirty(r);
    }

    // todas de uma vez: ou converte tudo, ou nao muda nada
    public static void ConverterTodas(IEnumerable<SkinnedMeshRenderer> rs)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Converter chuva");
        int grupo = Undo.GetCurrentGroup();
        try { foreach (SkinnedMeshRenderer r in rs) Converter(r); Undo.CollapseUndoOperations(grupo); }
        catch { Undo.RevertAllDownToGroup(grupo); throw; }
    }

    public static ChuvaNoCorpo Converter(SkinnedMeshRenderer r)
    {
        SairDoPlay();
        Mesh copia = r.sharedMesh, orig = Original(copia);
        Material mat = r.sharedMaterials.LastOrDefault(m => m != null && m.shader != null && m.shader.name == SHADER);
        if (mat == null) throw new Exception("Nao achei o material da chuva nesta malha.");
        // a ultima parte da copia e a soma, em ordem, das partes que foram marcadas
        int[] agua = copia.GetIndices(copia.subMeshCount - 1, true);
        var partes = new List<int>();
        int pos = 0;
        for (int i = 0; i < orig.subMeshCount && pos < agua.Length; i++)
        {
            int[] x = orig.GetIndices(i, true);
            if (x.Length == 0 || pos + x.Length > agua.Length) continue;
            bool igual = true;
            for (int k = 0; k < x.Length && igual; k++) igual = agua[pos + k] == x[k];
            if (igual) { partes.Add(i); pos += x.Length; }
        }
        if (pos != agua.Length) throw new Exception("A malha original mudou desde que a chuva foi aplicada. Use o botao que tira a chuva e aplique de novo.");
        Undo.SetCurrentGroupName("Converter chuva");
        int grupo = Undo.GetCurrentGroup();
        try { Restaurar(r); ChuvaNoCorpo c = Aplicar(r, partes.ToArray(), mat); Undo.CollapseUndoOperations(grupo); return c; }
        catch { Undo.RevertAllDownToGroup(grupo); throw; }
    }
}
#endif
