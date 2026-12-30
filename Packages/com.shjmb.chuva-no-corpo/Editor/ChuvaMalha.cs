// Monta a copia da malha com a chuva: (1) a pose de repouso (bracos para baixo) em UV5/UV6/UV7,
// para as gotas descerem certo; (2) um submesh extra, que e a camada de agua.
// Nada aqui altera o avatar nem a malha original.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public static class ChuvaMalha
{
    // diz por que a chuva nao pode ser aplicada, ou null se esta tudo certo
    public static string Problema(SkinnedMeshRenderer smr, int[] partes, bool conferirMateriais = true)
    {
        if (smr == null || smr.sharedMesh == null) return "A malha do corpo nao foi encontrada.";
        Mesh orig = smr.sharedMesh;
        if (!orig.isReadable) return "Ative 'Read/Write' nas opcoes de importacao do modelo (FBX) de '" + orig.name + "'.";
        if (conferirMateriais && smr.sharedMaterials.Length != orig.subMeshCount)
            return "O numero de materiais de '" + smr.name + "' (" + smr.sharedMaterials.Length + ") e diferente do numero de partes da malha (" + orig.subMeshCount + ").";
        if (partes == null || partes.Length == 0) return "Marque pelo menos um material para molhar em '" + smr.name + "'.";
        foreach (int i in partes)
        {
            if (i < 0 || i >= orig.subMeshCount) return "A malha '" + orig.name + "' mudou e a parte " + i + " nao existe mais. Marque os materiais de novo.";
            if (orig.GetTopology(i) != MeshTopology.Triangles) return "A parte " + i + " de '" + orig.name + "' nao e feita de triangulos.";
        }
        return null;
    }

    public static readonly string[] TIPOS = { "Pele", "Cabelo", "Roupa", "Pelugem", "Mechas", "Volume", "Escamas", "Osso", "Tubarão" };
    static readonly string[] OSSO = { "bone", "bones", "osso", "ossos", "skeleton", "esqueleto", "skull", "caveira" };
    static readonly string[] ESCAMAS = { "scale", "scales", "escama", "escamas", "fish", "peixe" };
    static readonly string[] TUBARAO = { "shark", "sharks", "tubarao" };
    static readonly string[] PELO = { "fur", "underfur", "neckfur", "pelo", "pelugem", "fluff" };
    static readonly string[] CABELO = { "hair", "cabelo", "bang", "bangs", "fringe", "ponytail", "ahoge", "tail", "cauda", "rabo", "mane", "ear", "ears", "orelha", "orelhas" };
    static readonly string[] ROUPA = { "cloth", "clothes", "clothing", "outfit", "roupa", "shirt", "tshirt", "top", "pants", "shorts", "jeans", "skirt", "saia", "dress", "vestido", "jacket", "coat", "casaco", "hoodie", "sweater", "sock", "socks", "meia", "stocking", "stockings", "thighhighs", "shoe", "shoes", "boots", "sapato", "glove", "gloves", "luva", "bra", "panties", "underwear", "bikini", "sleeve", "sleeves", "scarf", "hat", "calca", "camisa", "camiseta", "blusa" };

    // "b_HairFront.001" vira b, hair, front
    public static string[] Palavras(string nome)
    {
        return System.Text.RegularExpressions.Regex.Replace(nome.Replace("T-shirt", "tshirt").Replace("Tshirt", "tshirt").Replace("TShirt", "tshirt"), "([a-z])([A-Z])", "$1 $2").ToLowerInvariant().Split(" _-.0123456789()[]".ToCharArray());
    }

    // adivinha pelo nome do material e da malha. A pessoa pode trocar na janela
    public static int Sugerir(SkinnedMeshRenderer smr, int parte)
    {
        Material[] ms = smr.sharedMaterials;
        // malha com um material so: o nome dela diz mais (o pelo costuma usar o material do corpo)
        var nomes = new List<string> { parte < ms.Length && ms[parte] != null ? ms[parte].name : "", smr.name };
        if (smr.sharedMesh != null && smr.sharedMesh.subMeshCount == 1) nomes.Reverse();
        foreach (string nome in nomes)
        {
            string[] p = Palavras(nome);
            if (p.Any(x => x == "skin" || x == "body" || x == "face" || x == "pele" || x == "corpo" || x == "rosto")) return 0;
            if (p.Any(x => ROUPA.Contains(x))) return 2;
            if (p.Any(x => OSSO.Contains(x))) return ChuvaPelo.OSSO;
            if (p.Any(x => TUBARAO.Contains(x))) return ChuvaPelo.TUBARAO;
            if (p.Any(x => ESCAMAS.Contains(x))) return ChuvaPelo.ESCAMAS;
            if (p.Any(x => PELO.Contains(x))) return ChuvaPelo.MECHAS;
            if (p.Any(x => CABELO.Contains(x))) return 1;
        }
        return 0;
    }

    // o tipo de cada parte, na mesma ordem delas
    public static int[] Tipos(SkinnedMeshRenderer smr, int[] partes, int[] tipos)
    {
        return (partes ?? new int[0]).Select((p, i) => tipos != null && tipos.Length == partes.Length && tipos[i] >= 0 && tipos[i] < TIPOS.Length ? tipos[i] : Sugerir(smr, p)).ToArray();
    }

    // as partes que tem pelo com volume, em ordem: cada uma ganha um submesh e um material a mais
    public static int[] Volumes(SkinnedMeshRenderer smr, int[] partes, int[] tipos)
    {
        int[] ts = Tipos(smr, partes, tipos);
        return (partes ?? new int[0]).Where((p, i) => ts[i] == ChuvaPelo.VOLUME).Distinct().OrderBy(x => x).ToArray();
    }

    // soCamada = so a camada de agua, para a previa. Senao, a malha inteira mais a camada.
    // Depois da camada vem um submesh para cada parte de Volumes()
    public static Mesh Criar(SkinnedMeshRenderer smr, int[] partes, bool soCamada, int[] tipos = null)
    {
        string erro = Problema(smr, partes, !soCamada);
        if (erro != null) throw new Exception(erro);
        Mesh orig = smr.sharedMesh;
        Mesh m = UnityEngine.Object.Instantiate(orig);
        try
        {
            m.name = orig.name + "_Chuva";
            if (!m.HasVertexAttribute(VertexAttribute.Tangent)) m.RecalculateTangents();
            List<Vector3> pos, nor, tan;
            Animator an; Func<Transform, Vector3> onde;
            Repouso(smr, m, out pos, out nor, out tan, out an, out onde);
            var idx = new List<int>();
            var peludo = new List<int>();
            var tipo = new int[pos.Count];
            int[] ts = Tipos(smr, partes, tipos);
            foreach (int i in partes.Distinct().OrderBy(x => x))
            {
                int[] x = orig.GetIndices(i, true);
                int t = ts[Array.IndexOf(partes, i)];
                foreach (int k in x) tipo[k] = t;
                idx.AddRange(x);
                if (t >= ChuvaPelo.PELUGEM) peludo.AddRange(x);
            }
            Vector2[] face = Faces(pos, nor, idx);
            Vector4[] pelo = peludo.Count > 0 ? ChuvaPelo.Pentear(smr, an, pos, nor, peludo, new HashSet<int>(peludo.Where(i => tipo[i] == ChuvaPelo.OSSO)), new HashSet<int>(peludo.Where(i => tipo[i] == ChuvaPelo.ESCAMAS)), onde) : null;
            m.SetUVs(5, tan.Select((v, i) => new Vector4(v.x, v.y, v.z, face[i].x)).ToList());
            m.SetUVs(6, pos.Select((v, i) => new Vector4(v.x, v.y, v.z, face[i].y)).ToList());
            m.SetUVs(7, nor.Select((v, i) => pelo != null && tipo[i] >= ChuvaPelo.PELUGEM ? ChuvaPelo.Guardar(v, tan[i], pelo[i], tipo[i]) : new Vector4(v.x, v.y, v.z, 10 + tipo[i])).ToList());
            int novo = soCamada ? 0 : orig.subMeshCount;
            int[] volumes = Volumes(smr, partes, tipos);
            m.subMeshCount = novo + 1 + volumes.Length;
            m.SetIndices(idx.ToArray(), MeshTopology.Triangles, novo, false);
            for (int i = 0; i < volumes.Length; i++) m.SetIndices(orig.GetIndices(volumes[i], true), MeshTopology.Triangles, novo + 1 + i, false);
            m.bounds = orig.bounds;
            return m;
        }
        catch { UnityEngine.Object.DestroyImmediate(m); throw; }
    }

    // Para onde a superficie aponta de verdade. A normal da malha nao serve: em cabelo e rosto ela
    // costuma ser mudada para o sombreado ficar bonito, e as gotas saiam esticadas.
    // Volta em duas contas (octaedro), que cabem nas sobras dos UVs.
    static Vector2[] Faces(List<Vector3> pos, List<Vector3> nor, List<int> idx)
    {
        // vertices no mesmo lugar (costuras do UV) contam como um so
        var lugar = new Dictionary<Vector3, int>();
        var id = new int[pos.Count];
        for (int i = 0; i < id.Length; i++)
        {
            int k;
            if (!lugar.TryGetValue(pos[i], out k)) { k = lugar.Count; lugar[pos[i]] = k; }
            id[i] = k;
        }
        var soma = new Vector3[lugar.Count];
        var so = new Vector3[pos.Count];
        for (int i = 0; i + 2 < idx.Count; i += 3)
        {
            int a = idx[i], b = idx[i + 1], c = idx[i + 2];
            Vector3 f = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]) * 1e4f; // o tamanho da face e o peso
            foreach (int v in new[] { a, b, c }) { soma[id[v]] += f; so[v] += f; }
        }
        var r = new Vector2[pos.Count];
        for (int i = 0; i < r.Length; i++)
        {
            // frente e verso colados se anulam: ai vale so a face do proprio vertice
            Vector3 n = Vector3.Dot(soma[id[i]].normalized, so[i].normalized) > .5f ? soma[id[i]] : so[i];
            n = n.sqrMagnitude > 1e-20f ? n / Mathf.Max(Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z), 1e-20f) : Vector3.zero;
            if (n == Vector3.zero) { n = nor[i]; float s = Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z); n = s > 0 ? n / s : Vector3.forward; }
            r[i] = n.z >= 0 ? new Vector2(n.x, n.y) : new Vector2((1 - Mathf.Abs(n.y)) * (n.x < 0 ? -1 : 1), (1 - Mathf.Abs(n.x)) * (n.y < 0 ? -1 : 1));
        }
        return r;
    }

    // Le a malha com os bracos para baixo. Usa ossos temporarios, entao o avatar nao se mexe.
    static void Repouso(SkinnedMeshRenderer smr, Mesh m, out List<Vector3> pos, out List<Vector3> nor, out List<Vector3> tan, out Animator an, out Func<Transform, Vector3> onde)
    {
        pos = new List<Vector3>(); nor = new List<Vector3>(); tan = new List<Vector3>();
        an = smr.GetComponentInParent<Animator>(true);
        Transform raiz = an != null ? an.transform : smr.transform.root;
        var bracos = new List<Giro>();
        if (an != null && an.isHuman)
        {
            Braco(an, raiz, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, bracos);
            Braco(an, raiz, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, bracos);
        }
        // o lugar de um osso com os bracos para baixo
        Matrix4x4 volta = Matrix4x4.TRS(raiz.position, raiz.rotation, Vector3.one).inverse;
        onde = t => { Vector3 p = t.position; Quaternion q = t.rotation; foreach (Giro g in bracos) g.Aplicar(t, ref p, ref q); return volta.MultiplyPoint3x4(p); };
        if (bracos.Count < 2) Debug.LogWarning("Chuva no Corpo: nao achei os bracos do avatar, usando a pose atual.", smr);

        var base0 = new GameObject("Chuva Repouso") { hideFlags = HideFlags.HideAndDontSave };
        var baked = new Mesh();
        try
        {
            base0.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
            base0.transform.localScale = smr.transform.lossyScale;
            Transform[] ossos = smr.bones;
            var novos = new Transform[ossos.Length];
            for (int i = 0; i < ossos.Length; i++)
            {
                if (ossos[i] == null) continue;
                Vector3 p = ossos[i].position; Quaternion r = ossos[i].rotation;
                foreach (Giro g in bracos) g.Aplicar(ossos[i], ref p, ref r);
                var t = new GameObject("osso") { hideFlags = HideFlags.HideAndDontSave }.transform;
                t.SetPositionAndRotation(p, r);
                t.localScale = ossos[i].lossyScale;
                t.SetParent(base0.transform, true);
                novos[i] = t;
            }
            var tmp = base0.AddComponent<SkinnedMeshRenderer>();
            tmp.quality = smr.quality;
            tmp.sharedMesh = m;
            tmp.bones = novos;
            for (int i = 0; i < m.blendShapeCount; i++) tmp.SetBlendShapeWeight(i, smr.GetBlendShapeWeight(i));
            tmp.BakeMesh(baked, true);

            Matrix4x4 rot = volta * base0.transform.localToWorldMatrix;
            Matrix4x4 rotN = rot.inverse.transpose;
            Vector3[] v = baked.vertices, n = baked.normals;
            Vector4[] tg = baked.tangents;
            for (int i = 0; i < v.Length; i++)
            {
                pos.Add(rot.MultiplyPoint3x4(v[i]));
                nor.Add(i < n.Length ? rotN.MultiplyVector(n[i]).normalized : Vector3.forward);
                // sem tangente = zero: o shader entao deixa a queda reta
                tan.Add(i < tg.Length ? rot.MultiplyVector(new Vector3(tg[i].x, tg[i].y, tg[i].z)).normalized : Vector3.zero);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(base0);
            UnityEngine.Object.DestroyImmediate(baked);
        }
    }

    // giro que leva um pedaco do braco para baixo, junto com tudo que esta preso nele
    class Giro
    {
        public Transform osso; public Vector3 centro, centroNovo; public Quaternion giro;
        public Transform fimDoOsso; // dali em diante quem manda e o proximo giro
        public void Aplicar(Transform t, ref Vector3 p, ref Quaternion r)
        {
            if (!t.IsChildOf(osso) || (fimDoOsso != null && t.IsChildOf(fimDoOsso))) return;
            p = centroNovo + giro * (p - centro);
            r = giro * r;
        }
    }

    static void Braco(Animator an, Transform raiz, HumanBodyBones a, HumanBodyBones b, HumanBodyBones c, List<Giro> l)
    {
        Transform ta = an.GetBoneTransform(a), tb = an.GetBoneTransform(b), tc = an.GetBoneTransform(c);
        if (ta == null || tb == null || tc == null) return;
        Quaternion g1 = Quaternion.FromToRotation(tb.position - ta.position, -raiz.up);
        Vector3 cotovelo = ta.position + g1 * (tb.position - ta.position);
        Quaternion g2 = Quaternion.FromToRotation(g1 * (tc.position - tb.position), -raiz.up) * g1;
        l.Add(new Giro { osso = ta, fimDoOsso = tb, centro = ta.position, centroNovo = ta.position, giro = g1 });
        l.Add(new Giro { osso = tb, centro = tb.position, centroNovo = cotovelo, giro = g2 });
    }
}
#endif
