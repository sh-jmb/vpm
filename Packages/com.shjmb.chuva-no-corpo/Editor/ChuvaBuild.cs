// Coloca a chuva na copia do avatar usada no Play e no upload. O avatar da cena fica intacto.
// O VRCFury chama estes ganchos do SDK tambem no Play.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

public class ChuvaBuild : IVRCSDKPreprocessAvatarCallback, IVRCSDKPostprocessAvatarCallback
{
    const string TEMP = "Assets/ChuvaNoCorpo/Temp";
    // antes do NDMF (-11000) e do VRCFury (-10000), que precisam ver a malha ja com a chuva
    public int callbackOrder { get { return -12000; } }

    public bool OnPreprocessAvatar(GameObject avatar)
    {
        ChuvaNoCorpo[] todas = avatar.GetComponentsInChildren<ChuvaNoCorpo>(true);
        if (todas.Length == 0) return true;
        if (!Application.isPlaying) Limpar();
        try
        {
            // o shader e so para PC: no Quest e no celular o avatar sai sem a chuva
            BuildTarget alvo = EditorUserBuildSettings.activeBuildTarget;
            bool pc = alvo == BuildTarget.StandaloneWindows64 || alvo == BuildTarget.StandaloneWindows;
            var feitas = new HashSet<SkinnedMeshRenderer>();
            if (pc) foreach (ChuvaNoCorpo c in todas)
            {
                if (c.malha != null && !c.malha.transform.IsChildOf(avatar.transform))
                    throw new Exception("A malha '" + c.malha.name + "' nao faz parte do avatar '" + avatar.name + "'.");
                if (c.malha != null && !feitas.Add(c.malha)) throw new Exception("A malha '" + c.malha.name + "' tem a chuva duas vezes. Remova uma.");
                Aplicar(c);
            }
            else Debug.Log("Chuva no Corpo: so funciona no PC, entao este envio sai sem a chuva.");
            foreach (ChuvaNoCorpo c in todas) UnityEngine.Object.DestroyImmediate(c);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            if (Application.isPlaying) return true; // no Play, nao atrapalha o resto do avatar
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Chuva no Corpo", "O envio foi cancelado.\n\n" + e.Message, "OK");
            return false;
        }
    }

    public void OnPostprocessAvatar() { Limpar(); }

    static void Aplicar(ChuvaNoCorpo c)
    {
        if (c.material == null) throw new Exception("O material da chuva de '" + c.name + "' sumiu. Remova a chuva e coloque de novo.");
        SkinnedMeshRenderer smr = c.malha;
        Mesh m = ChuvaMalha.Criar(smr, c.partes, false, c.tipos);
        Material[] volumes = ChuvaPelo.Materiais(smr, c.partes, c.tipos, c.material);
        foreach (Material v in volumes) v.hideFlags = HideFlags.None;
        // no upload a malha precisa ser um arquivo, senao se perde quando o SDK salva o avatar
        if (!Application.isPlaying)
        {
            Directory.CreateDirectory(TEMP);
            AssetDatabase.Refresh();
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(TEMP + "/Chuva.asset"));
            foreach (Material v in volumes) AssetDatabase.CreateAsset(v, AssetDatabase.GenerateUniqueAssetPath(TEMP + "/Chuva Pelo.mat"));
        }
        var pesos = new float[m.blendShapeCount];
        for (int i = 0; i < pesos.Length; i++) pesos[i] = smr.GetBlendShapeWeight(i);
        var mats = new List<Material>(smr.sharedMaterials);
        mats.Add(c.material);
        mats.AddRange(volumes);
        smr.sharedMesh = m;
        smr.sharedMaterials = mats.ToArray();
        for (int i = 0; i < pesos.Length; i++) smr.SetBlendShapeWeight(i, pesos[i]);
    }

    static void Limpar()
    {
        if (AssetDatabase.IsValidFolder(TEMP)) AssetDatabase.DeleteAsset(TEMP);
    }
}
#endif
