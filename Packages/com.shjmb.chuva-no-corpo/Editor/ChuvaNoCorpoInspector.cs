#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ChuvaNoCorpo))]
public class ChuvaNoCorpoInspector : Editor
{
    public override void OnInspectorGUI() { Desenhar((ChuvaNoCorpo)target); }

    static void Desenhar(ChuvaNoCorpo c)
    {
        EditorGUILayout.HelpBox("O avatar nao e alterado: a chuva entra sozinha no Play e no upload.", MessageType.Info);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.ObjectField("Malha do corpo", c.malha, typeof(SkinnedMeshRenderer), true);
        EditorGUI.BeginChangeCheck();
        var mat = (Material)EditorGUILayout.ObjectField("Material da chuva", c.material, typeof(Material), false);
        var marcadas = new HashSet<int>(c.partes ?? new int[0]);
        Partes(c.malha, marcadas);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(c, "Mudar chuva");
            c.material = mat;
            var l = new List<int>(marcadas); l.Sort();
            int[] antes = c.partes ?? new int[0], tipos = ChuvaMalha.Tipos(c.malha, antes, c.tipos);
            c.tipos = l.ConvertAll(p => { int i = System.Array.IndexOf(antes, p); return i >= 0 ? tipos[i] : ChuvaMalha.Sugerir(c.malha, p); }).ToArray();
            c.partes = l.ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            EditorUtility.SetDirty(c);
            ChuvaPrevia.Reconferir();
        }
        string erro = ChuvaMalha.Problema(c.malha, c.partes);
        if (erro == null && c.material == null) erro = "Escolha o material da chuva.";
        if (erro != null) EditorGUILayout.HelpBox(erro, MessageType.Error);

        bool previa = EditorGUILayout.Toggle("Mostrar na cena", ChuvaPrevia.Ligada);
        if (previa != ChuvaPrevia.Ligada) { ChuvaPrevia.Ligada = previa; SceneView.RepaintAll(); }
        if (GUILayout.Button("Abrir a janela da chuva", GUILayout.Height(30))) ChuvaJanela.Mostrar(c.malha);
        if (GUILayout.Button("Remover a chuva desta malha"))
        {
            ChuvaNoCorpoEditor.Remover(c);
            GUIUtility.ExitGUI();
        }
    }

    static void Partes(SkinnedMeshRenderer smr, HashSet<int> marcadas)
    {
        if (smr == null || smr.sharedMesh == null) return;
        Mesh mesh = smr.sharedMesh;
        Material[] mats = smr.sharedMaterials;
        EditorGUILayout.LabelField("Marque os materiais que vao molhar (pele, por exemplo):", EditorStyles.boldLabel);
        int tris = 0;
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            string nome = i < mats.Length && mats[i] != null ? mats[i].name : "(vazio)";
            int t = (int)(mesh.GetIndexCount(i) / 3);
            if (EditorGUILayout.ToggleLeft(i + ": " + nome + "  (" + t + " triangulos)", marcadas.Contains(i))) { marcadas.Add(i); tris += t; }
            else marcadas.Remove(i);
        }
        EditorGUILayout.LabelField("Triangulos a mais no avatar: " + tris);
    }
}
#endif
