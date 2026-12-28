// Prepara a malha do avatar para o shader "Joseph/Chuva no Corpo".
// Cria uma COPIA da malha com: (1) a pose de repouso (bracos para baixo) gravada em UV6/UV7,
// para as gotas descerem certo; (2) um submesh extra, que e a camada de agua.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class ChuvaNoCorpoEditor : EditorWindow
{
    const string PASTA = "Assets/ChuvaNoCorpo/Gerado";
    const string SHADER = "Joseph/Chuva no Corpo";
    SkinnedMeshRenderer smr;
    bool[] usar = new bool[0];
    Vector2 scroll;

    [MenuItem("Tools/Chuva no Corpo")]
    static void Abrir()
    {
        var w = GetWindow<ChuvaNoCorpoEditor>("Chuva no Corpo");
        if (Selection.activeGameObject != null) w.smr = Selection.activeGameObject.GetComponent<SkinnedMeshRenderer>();
    }

    void OnGUI()
    {
        smr = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Malha do corpo", smr, typeof(SkinnedMeshRenderer), true);
        if (smr == null || smr.sharedMesh == null)
        {
            EditorGUILayout.HelpBox("Arraste aqui o objeto do corpo (o que tem Skinned Mesh Renderer).", MessageType.Info);
            return;
        }
        if (Aplicada(smr))
        {
            if (SemGravidade(smr.sharedMesh))
            {
                EditorGUILayout.HelpBox("Esta malha e de uma versao antiga: ao levantar o braco, as gotas sobem. Clique abaixo para corrigir.", MessageType.Warning);
                if (GUILayout.Button("Atualizar malha (gravidade)", GUILayout.Height(30))) Tentar(() => { GravarTangentes(smr); AssetDatabase.SaveAssets(); });
            }
            else EditorGUILayout.HelpBox("A chuva ja esta aplicada nesta malha.", MessageType.Info);
            if (GUILayout.Button("Criar menu do jogo (VRCFury)", GUILayout.Height(30)))
            {
                Selection.activeGameObject = smr.gameObject;
                ChuvaMenuVRChat.Criar();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button("Remover e voltar para a malha original")) Tentar(Remover);
            return;
        }
        Mesh mesh = smr.sharedMesh;
        Material[] mats = smr.sharedMaterials;
        if (usar.Length != mesh.subMeshCount) usar = new bool[mesh.subMeshCount];
        EditorGUILayout.LabelField("Marque os materiais que vao molhar (pele, por exemplo):", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        int tris = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            string nome = i < mats.Length && mats[i] != null ? mats[i].name : "(vazio)";
            int t = (int)(mesh.GetIndexCount(i) / 3);
            usar[i] = EditorGUILayout.ToggleLeft(i + ": " + nome + "  (" + t + " triangulos)", usar[i]);
            if (usar[i]) tris += t;
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField("Triangulos a mais no avatar: " + tris);
        using (new EditorGUI.DisabledScope(tris == 0))
            if (GUILayout.Button("Aplicar chuva", GUILayout.Height(30))) Tentar(Aplicar);
    }

    static void Tentar(Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Chuva no Corpo", e.Message, "OK"); }
        GUIUtility.ExitGUI();
    }

    static bool Aplicada(SkinnedMeshRenderer r)
    {
        string p = AssetDatabase.GetAssetPath(r.sharedMesh);
        return !string.IsNullOrEmpty(p) && p.StartsWith(PASTA + "/");
    }

    void Aplicar()
    {
        Mesh orig = smr.sharedMesh;
        if (!orig.isReadable) throw new Exception("Ative 'Read/Write' nas opcoes de importacao do modelo (FBX) e tente de novo.");
        if (smr.sharedMaterials.Length != orig.subMeshCount)
            throw new Exception("O numero de materiais (" + smr.sharedMaterials.Length + ") e diferente do numero de partes da malha (" + orig.subMeshCount + "). Ajuste isso antes.");
        Shader sh = Shader.Find(SHADER);
        if (sh == null) throw new Exception("Shader nao encontrado: " + SHADER);
        string guid; long id;
        if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(orig, out guid, out id))
            throw new Exception("A malha original precisa ser um arquivo do projeto.");

        List<Vector3> pos, nor, tan;
        Repouso(out pos, out nor, out tan);

        Mesh m = Instantiate(orig);
        m.name = orig.name + "_Chuva";
        m.SetUVs(6, pos);
        m.SetUVs(7, nor);
        var idx = new List<int>();
        for (int i = 0; i < orig.subMeshCount; i++)
        {
            if (!usar[i]) continue;
            if (orig.GetTopology(i) != MeshTopology.Triangles) throw new Exception("A parte " + i + " nao e feita de triangulos.");
            idx.AddRange(orig.GetIndices(i, true));
        }
        int novo = m.subMeshCount;
        m.subMeshCount = novo + 1;
        m.SetIndices(idx.ToArray(), MeshTopology.Triangles, novo, false);
        m.bounds = orig.bounds;

        Directory.CreateDirectory(PASTA);
        AssetDatabase.Refresh();
        string limpo = string.Join("_", smr.name.Split(Path.GetInvalidFileNameChars()));
        string meshPath = AssetDatabase.GenerateUniqueAssetPath(PASTA + "/" + limpo + "_Chuva.asset");
        AssetDatabase.CreateAsset(m, meshPath);
        // guarda qual era a malha original, para o botao Remover
        AssetImporter imp = AssetImporter.GetAtPath(meshPath);
        imp.userData = guid + "|" + id;
        imp.SaveAndReimport();
        m = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);

        var mat = new Material(sh);
        ChuvaManutencao.PorTexturas(mat);
        AssetDatabase.CreateAsset(mat, AssetDatabase.GenerateUniqueAssetPath(PASTA + "/" + limpo + "_Chuva.mat"));

        Undo.RecordObject(smr, "Aplicar chuva");
        float[] pesos = Pesos(smr);
        var mats = new List<Material>(smr.sharedMaterials);
        mats.Add(mat);
        smr.sharedMesh = m;
        smr.sharedMaterials = mats.ToArray();
        Restaurar(smr, pesos);
        GravarTangentes(smr);
        PrefabUtility.RecordPrefabInstancePropertyModifications(smr);
        EditorUtility.SetDirty(smr);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(mat);
    }

    void Remover()
    {
        AssetImporter imp = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(smr.sharedMesh));
        string[] d = (imp.userData ?? "").Split('|');
        Mesh orig = null;
        if (d.Length == 2)
            foreach (UnityEngine.Object o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(d[0])))
            {
                string g; long id;
                if (o is Mesh && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out g, out id) && id.ToString() == d[1]) orig = (Mesh)o;
            }
        if (orig == null) throw new Exception("Nao achei a malha original. Recoloque pelo campo Mesh do Skinned Mesh Renderer.");
        Undo.RecordObject(smr, "Remover chuva");
        float[] pesos = Pesos(smr);
        var mats = new List<Material>(smr.sharedMaterials);
        while (mats.Count > orig.subMeshCount) mats.RemoveAt(mats.Count - 1);
        smr.sharedMesh = orig;
        smr.sharedMaterials = mats.ToArray();
        Restaurar(smr, pesos);
        PrefabUtility.RecordPrefabInstancePropertyModifications(smr);
        EditorUtility.SetDirty(smr);
    }

    static bool SemGravidade(Mesh m)
    {
        return !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord5) || !m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent);
    }

    // Grava em UV5 a tangente da pose de repouso. Com ela o shader descobre quanto cada parte
    // do corpo girou e para onde fica "para baixo". So mexe na copia da malha (pasta Gerado).
    void GravarTangentes(SkinnedMeshRenderer r)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Saia do modo Play primeiro.");
        if (!Aplicada(r)) throw new Exception("Esta malha nao e a copia da chuva.");
        Mesh m = r.sharedMesh;
        if (!m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent)) m.RecalculateTangents();
        List<Vector3> pos, nor, tan;
        Repouso(out pos, out nor, out tan);
        if (tan.Count != m.vertexCount) throw new Exception("Nao consegui ler as tangentes da malha.");
        // as tres informacoes precisam vir da mesma pose
        m.SetUVs(5, tan);
        m.SetUVs(6, pos);
        m.SetUVs(7, nor);
        EditorUtility.SetDirty(m);
    }

    static float[] Pesos(SkinnedMeshRenderer r)
    {
        var p = new float[r.sharedMesh.blendShapeCount];
        for (int i = 0; i < p.Length; i++) p[i] = r.GetBlendShapeWeight(i);
        return p;
    }

    static void Restaurar(SkinnedMeshRenderer r, float[] p)
    {
        for (int i = 0; i < p.Length && i < r.sharedMesh.blendShapeCount; i++) r.SetBlendShapeWeight(i, p[i]);
    }

    // Abaixa os bracos por um instante, le a malha nessa pose e devolve tudo ao lugar.
    void Repouso(out List<Vector3> pos, out List<Vector3> nor, out List<Vector3> tan)
    {
        pos = new List<Vector3>();
        nor = new List<Vector3>();
        tan = new List<Vector3>();
        Animator an = smr.GetComponentInParent<Animator>(true);
        Transform raiz = an != null ? an.transform : smr.transform.root;
        var salvos = new List<KeyValuePair<Transform, Quaternion>>();
        var tmp = new Mesh();
        try
        {
            if (an != null && an.isHuman)
            {
                Braco(an, raiz, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, salvos);
                Braco(an, raiz, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, salvos);
            }
            else Debug.LogWarning("Chuva no Corpo: avatar sem Animator humanoide, usando a pose atual dos bracos.");
            smr.BakeMesh(tmp, true);
            Matrix4x4 rot = Matrix4x4.TRS(raiz.position, raiz.rotation, Vector3.one).inverse * smr.transform.localToWorldMatrix;
            Matrix4x4 rotN = rot.inverse.transpose;
            Vector3[] v = tmp.vertices, n = tmp.normals;
            foreach (Vector4 t in tmp.tangents) tan.Add(rot.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized);
            for (int i = 0; i < v.Length; i++)
            {
                pos.Add(rot.MultiplyPoint3x4(v[i]));
                nor.Add(i < n.Length ? rotN.MultiplyVector(n[i]).normalized : Vector3.forward);
            }
        }
        finally
        {
            for (int i = salvos.Count - 1; i >= 0; i--) salvos[i].Key.localRotation = salvos[i].Value;
            DestroyImmediate(tmp);
        }
    }

    static void Braco(Animator an, Transform raiz, HumanBodyBones a, HumanBodyBones b, HumanBodyBones c, List<KeyValuePair<Transform, Quaternion>> salvos)
    {
        Transform ta = an.GetBoneTransform(a), tb = an.GetBoneTransform(b), tc = an.GetBoneTransform(c);
        if (ta == null || tb == null || tc == null) return;
        salvos.Add(new KeyValuePair<Transform, Quaternion>(ta, ta.localRotation));
        salvos.Add(new KeyValuePair<Transform, Quaternion>(tb, tb.localRotation));
        ta.rotation = Quaternion.FromToRotation(tb.position - ta.position, -raiz.up) * ta.rotation;
        tb.rotation = Quaternion.FromToRotation(tc.position - tb.position, -raiz.up) * tb.rotation;
    }
}
#endif
