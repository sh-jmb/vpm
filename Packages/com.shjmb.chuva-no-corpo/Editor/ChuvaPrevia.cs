// Mostra a chuva na cena sem mexer no avatar: desenha so a camada de agua num objeto
// escondido, que usa os mesmos ossos e nunca e salvo.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class ChuvaPrevia
{
    const string PREF = "ShJmb.ChuvaNoCorpo.Previa";
    class Item { public SkinnedMeshRenderer smr; public Mesh malha; public string chave; public Material[] volumes = new Material[0]; public Material de; public int versao; }
    static readonly Dictionary<ChuvaNoCorpo, Item> itens = new Dictionary<ChuvaNoCorpo, Item>();
    static bool conferir = true;

    public static bool Ligada
    {
        get { return EditorPrefs.GetBool(PREF, true); }
        set { EditorPrefs.SetBool(PREF, value); conferir = true; }
    }

    static ChuvaPrevia()
    {
        EditorApplication.update += Atualizar;
        EditorApplication.hierarchyChanged += () => conferir = true;
        Undo.undoRedoPerformed += () => conferir = true;
        AssemblyReloadEvents.beforeAssemblyReload += Limpar;
        EditorApplication.quitting += Limpar;
        EditorSceneManager.sceneClosing += (s, r) => Limpar();
        EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.ExitingEditMode) Limpar(); else conferir = true; };
    }

    public static void Reconferir() { conferir = true; }

    static void Limpar()
    {
        foreach (Item i in itens.Values) Apagar(i);
        itens.Clear();
        conferir = true;
    }

    static void Apagar(Item i)
    {
        if (i.smr != null) UnityEngine.Object.DestroyImmediate(i.smr.gameObject);
        foreach (Material m in i.volumes) UnityEngine.Object.DestroyImmediate(m);
        if (i.malha != null) UnityEngine.Object.DestroyImmediate(i.malha);
    }

    static string Chave(ChuvaNoCorpo c)
    {
        Mesh m = c.malha.sharedMesh;
        return c.malha.GetInstanceID() + "|" + (m == null ? 0 : m.GetInstanceID()) + "|" + (m == null ? 0 : m.vertexCount) + "|" + string.Join(",", c.partes ?? new int[0]) + "|" + string.Join(",", ChuvaMalha.Tipos(c.malha, c.partes, c.tipos)) + "|" + string.Join(",", ChuvaMalha.Volumes(c.malha, c.partes, c.tipos).Select(p => p < c.malha.sharedMaterials.Length && c.malha.sharedMaterials[p] != null ? c.malha.sharedMaterials[p].GetInstanceID() : 0));
    }

    static void Atualizar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        if (conferir) { conferir = false; Conferir(); }
        foreach (KeyValuePair<ChuvaNoCorpo, Item> p in itens)
        {
            if (p.Key == null || p.Key.malha == null || p.Value.smr == null) { conferir = true; continue; }
            Acompanhar(p.Key, p.Value);
        }
    }

    static void Conferir()
    {
        ChuvaNoCorpo[] cs = Ligada ? UnityEngine.Object.FindObjectsByType<ChuvaNoCorpo>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID) : new ChuvaNoCorpo[0];
        var valem = new HashSet<ChuvaNoCorpo>(cs.Where(c => c.malha != null && c.material != null));
        foreach (ChuvaNoCorpo c in itens.Keys.ToArray())
            if (c == null || !valem.Contains(c) || itens[c].chave != Chave(c) || (itens[c].malha != null && itens[c].smr == null)) { Apagar(itens[c]); itens.Remove(c); }
        foreach (ChuvaNoCorpo c in valem)
        {
            if (itens.ContainsKey(c)) continue;
            var it = new Item { chave = Chave(c) };
            if (ChuvaMalha.Problema(c.malha, c.partes, false) != null) continue; // o inspetor mostra o motivo
            try { it.malha = ChuvaMalha.Criar(c.malha, c.partes, true, c.tipos); it.volumes = ChuvaPelo.Materiais(c.malha, c.partes, c.tipos, c.material); }
            catch (Exception e) { Debug.LogWarning("Chuva no Corpo: sem previa em '" + c.malha.name + "'. " + e.Message, c); continue; }
            it.malha.hideFlags = HideFlags.HideAndDontSave;
            var go = new GameObject("Chuva Previa") { hideFlags = HideFlags.HideAndDontSave };
            it.smr = go.AddComponent<SkinnedMeshRenderer>();
            it.smr.sharedMesh = it.malha;
            it.smr.bones = c.malha.bones;
            it.smr.rootBone = c.malha.rootBone != null ? c.malha.rootBone : c.malha.transform;
            it.smr.localBounds = c.malha.localBounds;
            it.smr.quality = c.malha.quality;
            it.smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Acompanhar(c, it);
            itens[c] = it;
        }
    }

    // copia o que pode mudar a qualquer momento: posicao, visibilidade, material e blendshapes
    static void Acompanhar(ChuvaNoCorpo c, Item it)
    {
        SkinnedMeshRenderer o = c.malha, p = it.smr;
        bool ver = o.enabled && o.gameObject.activeInHierarchy && !SceneVisibilityManager.instance.IsHidden(o.gameObject);
        if (p.enabled != ver) p.enabled = ver;
        if (!ver) return;
        if (it.de != c.material) { it.de = c.material; it.versao = -1; p.sharedMaterials = new[] { c.material }.Concat(it.volumes).ToArray(); }
        if (it.volumes.Length > 0 && it.versao != EditorUtility.GetDirtyCount(c.material)) { it.versao = EditorUtility.GetDirtyCount(c.material); foreach (Material v in it.volumes) ChuvaPelo.Copiar(c.material, v); }
        if (p.probeAnchor != o.probeAnchor) p.probeAnchor = o.probeAnchor;
        Transform a = o.transform, b = p.transform;
        if (b.position != a.position || b.rotation != a.rotation) b.SetPositionAndRotation(a.position, a.rotation);
        if (b.localScale != a.lossyScale) b.localScale = a.lossyScale;
        if (o.sharedMesh == null) return;
        int n = Mathf.Min(p.sharedMesh.blendShapeCount, o.sharedMesh.blendShapeCount);
        for (int i = 0; i < n; i++)
        {
            float w = o.GetBlendShapeWeight(i);
            if (p.GetBlendShapeWeight(i) != w) p.SetBlendShapeWeight(i, w);
        }
    }
}
#endif
