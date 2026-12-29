// Desenha o avatar com a chuva dentro da janela. Usa fotos das malhas (BakeMesh):
// nao cria copia do avatar e nao mexe em nada da cena.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

public class ChuvaPalco : IDisposable
{
    class Peca { public Mesh malha; public Matrix4x4 onde; public Material[] mats; public SkinnedMeshRenderer de; public bool foto; }
    readonly List<Peca> pecas = new List<Peca>();
    readonly PreviewRenderUtility pru = new PreviewRenderUtility();
    readonly Texture2D fundo;
    readonly MaterialPropertyBlock bloco = new MaterialPropertyBlock();
    class Camada { public Mesh malha; public Peca corpo; public Material mat; public Material[] volumes; }
    readonly List<Camada> camadas = new List<Camada>();
    Bounds limites; Vector3 cabeca; float altura = 1.6f;
    public float giro = 20, inclina = 4, tempo;
    public Vector3 alvo; public float tamanho = 1;
    public string Erro { get; private set; }

    public ChuvaPalco()
    {
        fundo = new Texture2D(128, 128, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        Fundo(false);
    }

    public void Fundo(bool claro)
    {
        Color a = claro ? new Color32(255, 227, 238, 255) : new Color32(138, 69, 104, 255), b = claro ? new Color32(235, 169, 196, 255) : new Color32(42, 19, 34, 255);
        var cs = new Color[128 * 128];
        for (int i = 0; i < cs.Length; i++)
        {
            float x = (i % 128) / 127f - .38f, y = (i / 128) / 127f - .62f;
            cs[i] = Color.Lerp(a, b, Mathf.Clamp01(Mathf.Sqrt(x * x + y * y) / .75f));
        }
        fundo.SetPixels(cs); fundo.Apply();
    }

    public void Dispose()
    {
        Limpar();
        pru.Cleanup();
        UnityEngine.Object.DestroyImmediate(fundo);
        if (rosa != null) UnityEngine.Object.DestroyImmediate(rosa);
        if (rosaAtras != null) UnityEngine.Object.DestroyImmediate(rosaAtras);
    }

    void Limpar()
    {
        foreach (Peca p in pecas) if (p.foto) UnityEngine.Object.DestroyImmediate(p.malha);
        pecas.Clear();
        Secar();
    }

    void Secar()
    {
        foreach (Camada c in camadas) { UnityEngine.Object.DestroyImmediate(c.malha); foreach (Material m in c.volumes) UnityEngine.Object.DestroyImmediate(m); }
        camadas.Clear();
    }

    // tira novas fotos do avatar na pose e nos blendshapes atuais
    public void Carregar(VRCAvatarDescriptor av)
    {
        Limpar();
        Erro = null;
        if (av == null) return;
        Matrix4x4 volta = Matrix4x4.TRS(av.transform.position, av.transform.rotation, Vector3.one).inverse;
        foreach (Renderer r in av.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled) continue;
            var s = r as SkinnedMeshRenderer;
            var p = new Peca { onde = volta * r.transform.localToWorldMatrix, mats = r.sharedMaterials };
            if (s != null && s.sharedMesh != null)
            {
                p.malha = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                s.BakeMesh(p.malha, true);
                p.de = s; p.foto = true;
            }
            else if (r is MeshRenderer && r.GetComponent<MeshFilter>() != null) p.malha = r.GetComponent<MeshFilter>().sharedMesh;
            if (p.malha == null) continue;
            pecas.Add(p);
        }
        Medir(av, volta);
    }

    // chame NovaChuva e depois Molhar uma vez para cada malha com chuva
    public void NovaChuva() { Secar(); Erro = null; }

    public void Molhar(SkinnedMeshRenderer smr, int[] partes, int[] tipos, Material mat)
    {
        Peca corpo = pecas.Find(p => p.de == smr && smr != null);
        if (corpo == null) return; // malha desligada na cena
        string erro = ChuvaMalha.Problema(smr, partes, false);
        if (erro != null) { Erro = erro; return; }
        Mesh camada = null, agua = null;
        try
        {
            camada = ChuvaMalha.Criar(smr, partes, true, tipos);
            // a foto do corpo, com os dados da pose de repouso vindos da camada
            agua = UnityEngine.Object.Instantiate(corpo.malha);
            agua.hideFlags = HideFlags.HideAndDontSave;
            if (agua.tangents.Length == 0 && camada.tangents.Length > 0) agua.RecalculateTangents();
            var uv = new List<Vector4>();
            for (int i = 5; i <= 7; i++) { camada.GetUVs(i, uv); agua.SetUVs(i, uv); }
            agua.subMeshCount = 1;
            agua.SetIndices(camada.GetIndices(0), MeshTopology.Triangles, 0);
            agua.subMeshCount = camada.subMeshCount;
            for (int i = 1; i < camada.subMeshCount; i++) agua.SetIndices(camada.GetIndices(i), MeshTopology.Triangles, i);
            camadas.Add(new Camada { malha = agua, corpo = corpo, mat = mat, volumes = ChuvaPelo.Materiais(smr, partes, tipos, mat) });
        }
        catch (Exception e) { Erro = e.Message; if (agua != null) UnityEngine.Object.DestroyImmediate(agua); }
        finally { if (camada != null) UnityEngine.Object.DestroyImmediate(camada); }
    }

    void Medir(VRCAvatarDescriptor av, Matrix4x4 volta)
    {
        limites = new Bounds(Vector3.up * .8f, Vector3.one * .1f);
        bool tem = false;
        foreach (Peca p in pecas)
        {
            if (p.de == null) continue;
            Bounds b = p.malha.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                c = p.onde.MultiplyPoint3x4(c);
                if (!tem) { limites = new Bounds(c, Vector3.zero); tem = true; } else limites.Encapsulate(c);
            }
        }
        var an = av.GetComponent<Animator>();
        Transform h = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
        Vector3 olhos = Vector3.Scale(av.ViewPosition, av.transform.lossyScale);
        altura = Mathf.Clamp(olhos.y > .1f ? olhos.y * 1.08f : limites.max.y, .1f, 50f);
        cabeca = h != null ? volta.MultiplyPoint3x4(h.position) + Vector3.up * altura * .045f : new Vector3(0, altura * .93f, 0);
    }

    public void Enquadrar(int o, bool deslizar) // 0 rosto, 1 busto, 2 corpo
    {
        Parar();
        deAlvo = alvo; deTamanho = tamanho; deInclina = inclina;
        if (o == 2) { alvo = new Vector3(0, altura * .5f, 0); tamanho = altura * 1.25f; }
        else if (o == 1) { alvo = cabeca - Vector3.up * altura * .13f; tamanho = altura * .58f; }
        else { alvo = cabeca; tamanho = altura * .33f; }
        inclina = 4;
        if (!deslizar) return;
        ateAlvo = alvo; ateTamanho = tamanho;
        alvo = deAlvo; tamanho = deTamanho; inclina = deInclina;
        viagem = 0;
    }

    // ---- movimento suave: um passo por quadro ----

    Vector3 deAlvo, ateAlvo, vel; float deTamanho, ateTamanho, deInclina, viagem = 1, faltaZoom; Vector2 mouseZoom;

    public bool Andando { get { return viagem < 1 || faltaZoom != 0 || vel != Vector3.zero; } }

    // um gesto novo interrompe o que estava deslizando
    public void Parar() { viagem = 1; faltaZoom = 0; vel = Vector3.zero; }

    public void PedirZoom(float fator, Vector2 mouse) { viagem = 1; faltaZoom = Mathf.Clamp(faltaZoom + Mathf.Log(fator), -4, 4); mouseZoom = mouse; }

    // voo = velocidade pedida, em alturas do avatar por segundo
    public void Passo(float dt, Vector3 voo)
    {
        if (viagem < 1)
        {
            viagem = Mathf.Min(viagem + dt / .3f, 1);
            float t = 1 - Mathf.Pow(1 - viagem, 3);
            alvo = Vector3.Lerp(deAlvo, ateAlvo, t); tamanho = Mathf.Lerp(deTamanho, ateTamanho, t); inclina = Mathf.Lerp(deInclina, 4, t);
        }
        if (faltaZoom != 0)
        {
            float z = Mathf.Abs(faltaZoom) < .002f ? faltaZoom : faltaZoom * (1 - Mathf.Exp(-dt * 20));
            faltaZoom -= z;
            Zoom(Mathf.Exp(z), mouseZoom);
        }
        vel = Vector3.Lerp(vel, voo, 1 - Mathf.Exp(-dt * 9));
        if (voo == Vector3.zero && vel.magnitude < .004f) vel = Vector3.zero;
        if (vel != Vector3.zero) alvo += Rot() * vel * (dt * altura);
    }

    // ---- camera, com os mesmos gestos e a mesma sensibilidade da aba Scene ----

    const float grausPorPonto = .003f * Mathf.Rad2Deg;
    Vector3 recuo = new Vector3(0, 0, -3); // da camera ate o alvo, nos eixos da camera
    float quadro = 1, largura = 1;         // tamanho da tela inteira na distancia do alvo

    void Virar(Vector2 d) { giro += d.x * grausPorPonto; inclina = Mathf.Clamp(inclina + d.y * grausPorPonto, -90, 90); }

    // gira em volta do avatar
    public void Orbitar(Vector2 d) { Virar(d); }

    // vira a cabeca: a camera fica no lugar e o alvo anda
    public void Olhar(Vector2 d)
    {
        Vector3 olho = alvo + Rot() * recuo;
        Virar(d);
        alvo = olho - Rot() * recuo;
    }

    public void Mover(Vector2 d, float alturaTela)
    {
        float k = quadro / Mathf.Max(alturaTela, 1);
        alvo += Rot() * new Vector3(-d.x * k, d.y * k, 0);
    }

    // mouse = posicao na tela de 0 a 1, com o zero em cima: o ponto embaixo dele fica parado
    public void Zoom(float fator, Vector2? mouse)
    {
        float novo = Mathf.Clamp(tamanho * fator, altura * .03f, altura * 4), f = novo / tamanho;
        if (mouse.HasValue)
        {
            var m = new Vector3((mouse.Value.x - .5f) * largura + recuo.x, (.5f - mouse.Value.y) * quadro + recuo.y, 0);
            alvo += Rot() * m * (1 - f);
        }
        tamanho = novo; recuo *= f; quadro *= f; largura *= f;
    }

    // ---- destaque rosa e malha embaixo do mouse ----

    public SkinnedMeshRenderer Realce; public int RealceParte = -1; // -1 = a malha toda
    Material rosa, rosaAtras;

    void Realcar()
    {
        Peca p = Realce != null ? pecas.Find(x => x.de == Realce) : null;
        if (p == null) return;
        if (rosa == null)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.shjmb.chuva-no-corpo/Editor/ChuvaRealce.shader");
            if (sh == null) return;
            rosa = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 4000 };
            // o que esta escondido atras de outra peca aparece mais fraco
            rosaAtras = new Material(rosa) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 4001 };
            rosaAtras.SetColor("_Cor", new Color(1, .32f, .62f, .2f)); rosaAtras.SetFloat("_Borda", .15f);
            rosaAtras.SetFloat("_Teste", (float)UnityEngine.Rendering.CompareFunction.Greater);
        }
        for (int i = 0; i < p.malha.subMeshCount; i++)
        {
            if (RealceParte >= 0 && i != RealceParte) continue;
            pru.DrawMesh(p.malha, p.onde, rosa, i);
            pru.DrawMesh(p.malha, p.onde, rosaAtras, i);
        }
    }

    public bool Tem(SkinnedMeshRenderer r) { return pecas.Exists(p => p.de == r); }

    delegate bool Raio(Ray r, Mesh m, Matrix4x4 onde, out RaycastHit h);
    static readonly Raio raio = AcharRaio();
    static Raio AcharRaio()
    {
        // o mesmo teste que a aba Scene usa; o Unity nao o deixa publico
        var m = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
            null, new[] { typeof(Ray), typeof(Mesh), typeof(Matrix4x4), typeof(RaycastHit).MakeByRefType() }, null);
        return m != null ? (Raio)Delegate.CreateDelegate(typeof(Raio), m, false) : null;
    }

    // mouse de 0 a 1, com o zero em cima
    public SkinnedMeshRenderer Apontar(Vector2 mouse)
    {
        if (raio == null) return null;
        Quaternion q = Rot();
        var r = new Ray(alvo + q * recuo, q * new Vector3((mouse.x - .5f) * largura, (.5f - mouse.y) * quadro, -recuo.z));
        SkinnedMeshRenderer achou = null; float perto = float.MaxValue;
        foreach (Peca p in pecas)
        {
            if (p.de == null) continue;
            Matrix4x4 v = p.onde.inverse; RaycastHit h;
            if (!p.malha.bounds.IntersectRay(new Ray(v.MultiplyPoint3x4(r.origin), v.MultiplyVector(r.direction)))) continue;
            if (raio(r, p.malha, p.onde, out h) && h.distance < perto) { perto = h.distance; achou = p.de; }
        }
        return achou;
    }

    // ---- o menu do jogo, so neste desenho: a mesma conta das animacoes do avatar ----

    public ChuvaSimulador Simulador;

    void Simular(Material m)
    {
        bloco.SetFloat("_ChuvaForca", Simulador.forca);
        for (int i = 0; i < ChuvaMenuVRChat.Controles.Length; i++)
            foreach (ChuvaMenuVRChat.Prop p in ChuvaMenuVRChat.Controles[i].props)
            {
                float v = Simulador.valor[i], meio = m.GetFloat(p.nome);
                bloco.SetFloat(p.nome, v < .5f ? Mathf.Lerp(p.min, meio, v * 2) : Mathf.Lerp(meio, p.max, v * 2 - 1));
            }
    }

    Quaternion Rot() { return Quaternion.Euler(inclina, 180 + giro, 0); }

    // livre = parte da tela coberta pelos paineis (direita, embaixo), de 0 a 1
    public void Desenhar(RenderTexture rt, bool molhado, Vector2 coberto)
    {
        Foto(rt, null, molhado, Rot(), alvo, tamanho, coberto);
        float prop = (float)rt.width / rt.height;
        quadro = tamanho / Mathf.Max(1 - coberto.y, .3f); largura = quadro * prop;
        recuo = new Vector3(largura * coberto.x * .5f, -quadro * coberto.y * .5f, -quadro * .5f / Mathf.Tan(12.5f * Mathf.Deg2Rad));
    }

    // foto de perto, para os cartoes de estilo
    public void Miniatura(RenderTexture rt, Material chuva)
    {
        Foto(rt, chuva, true, Quaternion.Euler(2, 205, 0), cabeca - Vector3.up * altura * .02f, altura * .15f, Vector2.zero);
    }

    void Foto(RenderTexture rt, Material trocar, bool molhado, Quaternion q, Vector3 olhar, float tam, Vector2 coberto)
    {
        Camera cam = pru.camera;
        float dist = tam * .5f / Mathf.Tan(12.5f * Mathf.Deg2Rad), prop = (float)rt.width / rt.height;
        // o avatar fica no meio da area livre, nao atras dos paineis
        float cabe = Mathf.Max(1 - coberto.y, .3f);
        dist /= cabe; tam /= cabe;
        Vector3 desvio = q * new Vector3(tam * prop * coberto.x * .5f, -tam * coberto.y * .5f, 0);
        pru.BeginPreview(new Rect(0, 0, rt.width, rt.height), GUIStyle.none);
        RenderTexture dela = cam.targetTexture;
        try
        {
            Graphics.Blit(fundo, rt);
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.Depth;
            cam.fieldOfView = 25; cam.aspect = prop;
            cam.nearClipPlane = Mathf.Max(dist * .05f, .005f); cam.farClipPlane = dist + altura * 6;
            cam.transform.SetPositionAndRotation(olhar + desvio - q * Vector3.forward * dist, q);
            pru.ambientColor = new Color(.42f, .46f, .50f);
            pru.lights[0].intensity = 1.05f; pru.lights[0].color = new Color(1, .96f, .9f);
            pru.lights[0].transform.rotation = q * Quaternion.Euler(38, 32, 0);
            pru.lights[1].intensity = .35f; pru.lights[1].color = new Color(.6f, .8f, 1f);
            pru.lights[1].transform.rotation = q * Quaternion.Euler(-10, -140, 0);
            foreach (Peca p in pecas)
                for (int i = 0; i < p.mats.Length; i++)
                    if (p.mats[i] != null) pru.DrawMesh(p.malha, p.onde, p.mats[i], Mathf.Min(i, p.malha.subMeshCount - 1));
            bloco.Clear();
            bloco.SetVector("_ChuvaRelogio", new Vector4(1, tempo, 0, 0));
            if (molhado) foreach (Camada c in camadas)
            {
                Material m = trocar != null ? trocar : c.mat;
                if (m == null) continue;
                if (trocar == null && Simulador != null) Simular(m);
                pru.DrawMesh(c.malha, c.corpo.onde, m, 0, bloco);
                for (int i = 0; i < c.volumes.Length; i++) { ChuvaPelo.Copiar(m, c.volumes[i]); pru.DrawMesh(c.malha, c.corpo.onde, c.volumes[i], i + 1, bloco); }
            }
            if (trocar == null) Realcar();
            pru.Render(false, false);
        }
        finally { cam.targetTexture = dela; pru.EndPreview(); }
    }
}
#endif
