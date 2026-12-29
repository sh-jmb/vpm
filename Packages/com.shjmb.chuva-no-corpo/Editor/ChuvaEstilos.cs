// Estilos prontos da chuva e os que a pessoa salva (ficam neste computador, valem em todos os projetos).
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[Serializable]
public class ChuvaEstilo
{
    public string nome;
    public float[] v; // na ordem de ChuvaEstilos.PROPS
    [NonSerialized] public bool pronto;
}

public static class ChuvaEstilos
{
    const string PREF = "ShJmb.ChuvaNoCorpo.Estilos";
    public static readonly string[] PROPS = { "_ChuvaParadas", "_ChuvaEscorrendo", "_ChuvaTamanho", "_ChuvaBrilho", "_ChuvaPele", "_ChuvaPelicula" };
    [Serializable] class Lista { public List<ChuvaEstilo> l = new List<ChuvaEstilo>(); }

    static ChuvaEstilo E(string n, params float[] v) { return new ChuvaEstilo { nome = n, v = v, pronto = true }; }
    static readonly ChuvaEstilo[] PRONTOS =
    {
        E("Garoa", .35f, .20f, .70f, 1f, .08f, .6f),
        E("Chuva", .60f, .65f, 1f, 1f, .14f, 1f),
        E("Temporal", .95f, 1f, 1.35f, 1.3f, .28f, 1.6f),
        E("Suor", .50f, .12f, .50f, 1.1f, .10f, 1.7f),
        E("Saiu do banho", .75f, .50f, 1.1f, 1.2f, .30f, 2.4f),
        E("Orvalho", .95f, 0f, .55f, 1.1f, .05f, .4f)
    };

    static Lista Meus()
    {
        try { return JsonUtility.FromJson<Lista>(EditorPrefs.GetString(PREF, "{}")) ?? new Lista(); }
        catch (ArgumentException) { return new Lista(); }
    }

    public static List<ChuvaEstilo> Todos()
    {
        var r = new List<ChuvaEstilo>(PRONTOS);
        r.AddRange(Meus().l.FindAll(e => e.v != null && e.v.Length == PROPS.Length));
        return r;
    }

    public static void Salvar(string nome, Material m)
    {
        Lista l = Meus();
        l.l.RemoveAll(e => e.nome == nome);
        l.l.Add(new ChuvaEstilo { nome = nome, v = Array.ConvertAll(PROPS, m.GetFloat) });
        EditorPrefs.SetString(PREF, JsonUtility.ToJson(l));
    }

    public static void Apagar(string nome)
    {
        Lista l = Meus();
        l.l.RemoveAll(e => e.nome == nome);
        EditorPrefs.SetString(PREF, JsonUtility.ToJson(l));
    }

    public static void Usar(ChuvaEstilo e, Material m)
    {
        for (int i = 0; i < PROPS.Length; i++) m.SetFloat(PROPS[i], e.v[i]);
    }

    public static bool Igual(ChuvaEstilo e, Material m)
    {
        for (int i = 0; i < PROPS.Length; i++) if (Mathf.Abs(m.GetFloat(PROPS[i]) - e.v[i]) > .004f) return false;
        return true;
    }
}
#endif
