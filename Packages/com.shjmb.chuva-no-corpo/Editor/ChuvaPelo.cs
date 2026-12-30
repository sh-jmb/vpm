// Para onde o pelo cresce em cada ponto do corpo, e onde nao ha pelo (olhos, dentes, garras).
// Calculado pelos ossos, na pose de repouso. E o material das camadas do pelo com volume.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class ChuvaPelo
{
    public const int PELUGEM = 3, MECHAS = 4, VOLUME = 5, ESCAMAS = 6, OSSO = 7, TUBARAO = 8;
    const string SHADER = "Joseph/Chuva no Corpo (Pelo)";
    static readonly string[] PONTAS = { "ear", "orelha", "mimi", "tail", "cauda", "rabo", "shippo" };

    struct Trecho { public Vector3 a, b, d; }

    // direcao em xyz e quanto pelo em w, para cada vertice
    public static Vector4[] Pentear(SkinnedMeshRenderer smr, Animator an, List<Vector3> pos, List<Vector3> nor, List<int> tri, HashSet<int> inteiras, HashSet<int> escamas, Func<Transform, Vector3> onde)
    {
        var trechos = new List<Trecho>();
        Vector3 cab = Vector3.zero; bool temCab = false; float k = 1;
        var olhos = new List<Vector3>();
        var miudas = new List<Miuda>();
        if (an != null && an.isHuman)
        {
            Func<HumanBodyBones, Transform> O = an.GetBoneTransform;
            Transform h = O(HumanBodyBones.Head), q = O(HumanBodyBones.Hips);
            if (h != null)
            {
                cab = onde(h); temCab = true;
                Transform pe = O(HumanBodyBones.LeftFoot);
                if (pe != null) k = Mathf.Clamp((cab.y - onde(pe).y) / 1.15f, .1f, 10); // medidas feitas para um avatar de 1,4 m
            }
            foreach (HumanBodyBones o in new[] { HumanBodyBones.LeftEye, HumanBodyBones.RightEye }) if (O(o) != null) olhos.Add(onde(O(o)));
            foreach (bool e in new[] { true, false })
            {
                Transform br = O(e ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm), an2 = O(e ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), mao = O(e ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                Transform cx = O(e ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg), jo = O(e ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg), pe = O(e ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot), de = O(e ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                Ligar(trechos, br, an2, onde); Ligar(trechos, an2, mao, onde); Ligar(trechos, cx, jo, onde); Ligar(trechos, jo, pe, onde); Ligar(trechos, pe, de, onde);
                // do pulso e do tornozelo ate a ponta as escamas diminuem; so conta quem e do proprio braco ou da propria perna
                if (an2 != null && mao != null) miudas.Add(new Miuda { c = onde(mao) + (onde(mao) - onde(an2)).normalized * .05f * k, d = (onde(mao) - onde(an2)).normalized, ossos = Filhos(smr, an2) });
                if (jo != null && pe != null) miudas.Add(new Miuda { c = onde(pe), d = Vector3.down, ossos = Filhos(smr, jo) });
                if (an2 != null && mao != null) { Vector3 m = onde(mao), d = (m - onde(an2)).normalized; trechos.Add(new Trecho { a = m, b = m + d * .12f * k, d = d }); }
            }
            if (h != null && q != null) Ligar(trechos, h, q, onde);
        }

        Dictionary<int, Vector3> pontas = Pontas(smr, pos, onde);
        BoneWeight[] pesos = smr.sharedMesh.boneWeights;
        var naPonta = new float[pos.Count];
        var g = new Vector4[pos.Count];
        foreach (int i in tri.Distinct())
        {
            Vector3 p = pos[i], s = Vector3.zero;
            foreach (Trecho t in trechos)
            {
                float u = Mathf.Clamp01(Vector3.Dot(p - t.a, t.b - t.a) / Mathf.Max((t.b - t.a).sqrMagnitude, 1e-10f));
                s += t.d / Mathf.Pow((p - t.a - (t.b - t.a) * u).magnitude / k + .005f, 4);
            }
            s = s.sqrMagnitude > 0 ? s.normalized : Vector3.down;
            float quanto = 1, livre = 1, tam = 1; // livre: 0 em cima dos olhos; tam: 0 na escama menor, 1 na maior
            if (temCab)
            {
                // no rosto o pelo sai do focinho e vai para tras; ali ele e mais curto
                float c = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cab.y - .03f * k, cab.y + .02f * k, p.y) * (1 - Mathf.InverseLerp(.16f * k, .22f * k, Mathf.Abs(p.x - cab.x))));
                Vector3 nariz = cab + new Vector3(0, .02f, .12f) * k;
                s = Vector3.Slerp(s, ((p - nariz).normalized * .9f + new Vector3(0, -.35f, -.3f)).normalized, c);
                quanto = Mathf.Lerp(1, .5f, c);
                foreach (Vector3 o in olhos)
                    if (p.z > cab.z) livre *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.020f * k, .030f * k, new Vector2(p.x - o.x, p.y - o.y).magnitude));
                quanto *= livre;
                tam = Perto(p, nariz, .19f * k, 0);
                if (i < pesos.Length) foreach (Miuda x in miudas) tam = Mathf.Min(tam, Mathf.Lerp(1, Perto(x.d * Mathf.Min(Vector3.Dot(p - x.c, x.d), 0), Vector3.zero, .18f * k, .17f), Peso(pesos[i], x.ossos)));
            }
            if (i < pesos.Length && pontas.Count > 0)
            {
                Vector3 x = Vector3.zero; float w = 0;
                BoneWeight b = pesos[i];
                Somar(pontas, b.boneIndex0, b.weight0, ref x, ref w); Somar(pontas, b.boneIndex1, b.weight1, ref x, ref w);
                Somar(pontas, b.boneIndex2, b.weight2, ref x, ref w); Somar(pontas, b.boneIndex3, b.weight3, ref x, ref w);
                if (w > 0) { s = Vector3.Lerp(s, x / w, w); quanto = Mathf.Lerp(quanto, 1, w); livre = Mathf.Lerp(livre, 1, w); naPonta[i] = w; }
            }
            // nas escamas a mesma conta guarda as duas coisas: ate .5 se ha escama, dali em diante o tamanho
            g[i] = new Vector4(s.x, s.y, s.z, escamas.Contains(i) ? livre * (.5f + .5f * tam) : quanto);
        }
        // olhos e dentes ficam na cabeca; garras, nas maos e nos pes
        var extremos = new List<Vector3>();
        if (temCab) foreach (HumanBodyBones o in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            if (an.GetBoneTransform(o) != null) extremos.Add(onde(an.GetBoneTransform(o)));
        TirarSoltas(g, pos, tri, naPonta, p => !temCab || p.y > cab.y - .02f * k || extremos.Any(x => (x - p).magnitude < .17f * k));
        foreach (int i in inteiras) g[i].w = 1; // osso e feito de pecas soltas: vale todo ele
        return g;
    }

    struct Miuda { public Vector3 c, d; public HashSet<int> ossos; }

    static float Perto(Vector3 p, Vector3 c, float alcance, float menor) { return Mathf.Lerp(menor, 1, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, 1, (p - c).magnitude / alcance))); }

    static HashSet<int> Filhos(SkinnedMeshRenderer smr, Transform raiz)
    {
        Transform[] o = smr.bones;
        return new HashSet<int>(Enumerable.Range(0, o.Length).Where(i => o[i] != null && o[i].IsChildOf(raiz)));
    }

    static float Peso(BoneWeight b, HashSet<int> ossos)
    {
        return (ossos.Contains(b.boneIndex0) ? b.weight0 : 0) + (ossos.Contains(b.boneIndex1) ? b.weight1 : 0) + (ossos.Contains(b.boneIndex2) ? b.weight2 : 0) + (ossos.Contains(b.boneIndex3) ? b.weight3 : 0);
    }

    static void Ligar(List<Trecho> l, Transform a, Transform b, Func<Transform, Vector3> onde)
    {
        if (a == null || b == null) return;
        Vector3 x = onde(a), y = onde(b);
        if ((y - x).sqrMagnitude > 1e-8f) l.Add(new Trecho { a = x, b = y, d = (y - x).normalized });
    }

    static void Somar(Dictionary<int, Vector3> pontas, int osso, float peso, ref Vector3 x, ref float w)
    {
        Vector3 d;
        if (peso > 0 && pontas.TryGetValue(osso, out d)) { x += d * peso; w += peso; }
    }

    // orelhas e cauda: o pelo segue os ossos delas, da base para a ponta
    static Dictionary<int, Vector3> Pontas(SkinnedMeshRenderer smr, List<Vector3> pos, Func<Transform, Vector3> onde)
    {
        var r = new Dictionary<int, Vector3>();
        Transform[] ossos = smr.bones;
        var raizes = new HashSet<Transform>(ossos.Where(o => o != null && ChuvaMalha.Palavras(o.name).Any(x => PONTAS.Contains(x))));
        if (raizes.Count == 0) return r;
        BoneWeight[] pesos = smr.sharedMesh.boneWeights;
        for (int i = 0; i < ossos.Length; i++)
        {
            Transform o = ossos[i];
            if (o == null || !raizes.Any(x => o.IsChildOf(x))) continue;
            Vector3 a = onde(o), d = Vector3.zero;
            // o filho mais longe; sem filho, o meio do que o osso segura
            foreach (Transform f in o) { Vector3 v = onde(f) - a; if (v.sqrMagnitude > d.sqrMagnitude) d = v; }
            if (d.sqrMagnitude < 1e-7f)
            {
                Vector3 soma = Vector3.zero; float w = 0;
                for (int v = 0; v < pesos.Length && v < pos.Count; v++)
                    if (pesos[v].boneIndex0 == i) { soma += pos[v] * pesos[v].weight0; w += pesos[v].weight0; }
                if (w > 0) d = soma / w - a;
            }
            if (d.sqrMagnitude > 1e-10f) r[i] = d.normalized;
        }
        return r;
    }

    // pedacos pequenos e soltos do corpo (olhos, dentes, bigodes, garras) ficam sem pelo.
    // Se a malha e feita so de pedacos, como um tufo de pelo, todos valem
    static void TirarSoltas(Vector4[] g, List<Vector3> pos, List<int> tri, float[] naPonta, Func<Vector3, bool> podeSerSolta)
    {
        var pai = Enumerable.Range(0, g.Length).ToArray();
        Func<int, int> raiz = i => { while (pai[i] != i) { pai[i] = pai[pai[i]]; i = pai[i]; } return i; };
        var lugar = new Dictionary<Vector3, int>();
        int[] vs = tri.Distinct().ToArray();
        foreach (int i in vs)
        {
            int j;
            if (lugar.TryGetValue(pos[i], out j)) pai[raiz(i)] = raiz(j); else lugar[pos[i]] = i;
        }
        for (int i = 0; i + 2 < tri.Count; i += 3) { pai[raiz(tri[i])] = raiz(tri[i + 1]); pai[raiz(tri[i + 1])] = raiz(tri[i + 2]); }
        var conta = new Dictionary<int, int>(); var ponta = new Dictionary<int, float>(); var meio = new Dictionary<int, Vector3>();
        foreach (int i in vs)
        {
            int r = raiz(i), n; float w;
            conta.TryGetValue(r, out n); conta[r] = n + 1;
            ponta.TryGetValue(r, out w); ponta[r] = w + naPonta[i];
            Vector3 m; meio.TryGetValue(r, out m); meio[r] = m + pos[i];
        }
        if (conta.Count < 2 || conta.Values.Max() < vs.Length * .5f) return;
        var fora = new HashSet<int>(conta.Keys.Where(r => conta[r] < vs.Length * .08f && ponta[r] < conta[r] * .5f && podeSerSolta(meio[r] / conta[r])));
        foreach (int i in vs) if (fora.Contains(raiz(i))) g[i].w = 0;
    }

    // o angulo do pelo em volta da normal, medido a partir da tangente: cabe na sobra de um UV.
    // Volta a normal (o comprimento a mais diz quanto pelo ha) e o tipo com o angulo
    public static Vector4 Guardar(Vector3 n, Vector3 t, Vector4 g, int tipo)
    {
        Vector3 r = t - n * Vector3.Dot(t, n);
        if (r.sqrMagnitude < 1e-8f) return new Vector4(n.x, n.y, n.z, 10 + tipo);
        r.Normalize();
        var d = new Vector3(g.x, g.y, g.z);
        float a = Mathf.Atan2(Vector3.Dot(d, Vector3.Cross(n, r)), Vector3.Dot(d, r)) / (2 * Mathf.PI);
        n *= 1 + g.w;
        return new Vector4(n.x, n.y, n.z, 10 + tipo + a * .9f);
    }

    // ---- material das camadas do volume: os ajustes da chuva, com a cor do material original ----

    public static Material[] Materiais(SkinnedMeshRenderer smr, int[] partes, int[] tipos, Material chuva)
    {
        Material[] ms = smr.sharedMaterials;
        return ChuvaMalha.Volumes(smr, partes, tipos).Select(p =>
        {
            Shader sh = Shader.Find(SHADER);
            if (sh == null) throw new Exception("Shader nao encontrado: " + SHADER);
            var m = new Material(sh) { name = "Chuva Pelo " + p, hideFlags = HideFlags.HideAndDontSave };
            Material o = p < ms.Length ? ms[p] : null;
            Texture t = o != null ? o.mainTexture : null;
            if (t != null) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", o.mainTextureScale); m.SetTextureOffset("_MainTex", o.mainTextureOffset); }
            if (o != null && o.HasProperty("_Color")) { Color c = o.GetColor("_Color"); c.a = 1; m.SetColor("_Color", c); }
            Copiar(chuva, m);
            return m;
        }).ToArray();
    }

    static readonly string[] AJUSTES = { "_ChuvaForca", "_ChuvaPele", "_ChuvaPelicula", "_ChuvaPeloTamanho", "_ChuvaPeloAltura" };

    public static void Copiar(Material chuva, Material pelo)
    {
        if (chuva == null || pelo == null) return;
        foreach (string a in AJUSTES) if (chuva.HasProperty(a)) pelo.SetFloat(a, chuva.GetFloat(a));
        if (!chuva.HasProperty("_ChuvaMascara")) return;
        pelo.SetTexture("_ChuvaMascara", chuva.GetTexture("_ChuvaMascara"));
        pelo.SetTextureScale("_ChuvaMascara", chuva.GetTextureScale("_ChuvaMascara")); pelo.SetTextureOffset("_ChuvaMascara", chuva.GetTextureOffset("_ChuvaMascara"));
    }
}
#endif
