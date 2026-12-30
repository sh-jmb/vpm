// Janela sh-jmb > Chuva no Corpo: o avatar ocupa a janela, com os estilos embaixo e os ajustes por cima.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;

public class ChuvaJanela : EditorWindow
{
    [SerializeField] SkinnedMeshRenderer smr;
    [SerializeField] int[] partes = new int[0]; // enquanto a chuva nao foi aplicada
    [SerializeField] int[] tipos = new int[0]; // pele, cabelo ou roupa, um para cada parte
    [Serializable] class Marca { public SkinnedMeshRenderer malha; public int[] partes, tipos; }
    [SerializeField] List<Marca> outras = new List<Marca>(); // outras malhas escolhidas e ainda nao aplicadas
    [SerializeField] bool seca; // a malha escolhida ficou sem chuva
    [SerializeField] int aba;
    [SerializeField] bool molhado = true, andando = true;
    [SerializeField] bool juntas = true; // ajustar todas as malhas com chuva de uma vez
    [SerializeField] ChuvaMenuOpcoes opcoes = new ChuvaMenuOpcoes(); [SerializeField] VRCAvatarDescriptor menuDe;
    [SerializeField] bool[] secoes = { true, false, true }; // gotas, pele, onde molha
    ChuvaSimulador simulador = new ChuvaSimulador();
    // o que estava escolhido em cada avatar, para trocar e voltar sem perder nada
    class Guardado { public SkinnedMeshRenderer malha; public int[] partes, tipos; public List<Marca> outras; public bool seca; public Material rascunho; public ChuvaMenuOpcoes opcoes; }
    readonly List<Guardado> guardados = new List<Guardado>();
    GameObject semDescriptor; // avatar selecionado sem o VRC Avatar Descriptor
    bool seguir;

    ChuvaPalco palco;
    Material rascunho;
    RenderTexture tela;
    readonly List<RenderTexture> minis = new List<RenderTexture>();
    bool visivel = true, refazer = true, fotos = true;
    double antes, proximo;
    Image imagem; VisualElement painel, vista, faixa, conteudo, abas, cartoes, vazio, pop; Label nomeMalha; Button btSeco, btMolhado, btTocar, btAplicar, btRemover, btTema;
    readonly List<Action> sincronizar = new List<Action>();
    readonly List<KeyValuePair<Button, ChuvaEstilo>> botoes = new List<KeyValuePair<Button, ChuvaEstilo>>();

    [MenuItem("sh-jmb/Chuva no Corpo", false, 0)]
    static void Abrir()
    {
        GameObject g = Selection.activeGameObject;
        Mostrar(g != null ? g.GetComponent<SkinnedMeshRenderer>() : null);
    }

    public static ChuvaJanela Mostrar(SkinnedMeshRenderer r)
    {
        var w = GetWindow<ChuvaJanela>("Chuva no Corpo");
        w.minSize = new Vector2(640, 380);
        if (r != null && r.GetComponentInParent<VRCAvatarDescriptor>(true) != null) w.Trocar(r);
        return w;
    }

    // ---- tema: fica neste computador, vale em todos os projetos ----

    const string TEMA = "ShJmb.ChuvaNoCorpo.Claro";
    static bool Claro { get { return EditorPrefs.GetBool(TEMA, !EditorGUIUtility.isProSkin); } set { EditorPrefs.SetBool(TEMA, value); } }

    void Tema()
    {
        rootVisualElement[0].EnableInClassList("ch-claro", Claro);
        if (btTema != null) { btTema.Q<ChuvaIcone>().Nome = Claro ? "lua" : "sol"; btTema.tooltip = Claro ? "Usar o tema escuro" : "Usar o tema claro"; }
        palco.Fundo(Claro);
        fotos = true;
    }

    // ---- o que esta escolhido ----

    VRCAvatarDescriptor Avatar { get { return smr != null ? smr.GetComponentInParent<VRCAvatarDescriptor>(true) : null; } }
    ChuvaNoCorpo Chuva { get { return smr != null ? ChuvaNoCorpoEditor.Achar(smr) : null; } }
    ChuvaNoCorpo[] Todas { get { VRCAvatarDescriptor a = Avatar; return a == null ? new ChuvaNoCorpo[0] : a.GetComponentsInChildren<ChuvaNoCorpo>(true).Where(c => c.malha != null).ToArray(); } }
    static SkinnedMeshRenderer[] Antigas(VRCAvatarDescriptor a) { return a.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null && ChuvaNoCorpoEditor.Antiga(r)).ToArray(); }
    int[] Partes { get { ChuvaNoCorpo c = Chuva; return c != null ? c.partes ?? new int[0] : seca ? new int[0] : partes; } }

    int[] Tipos { get { ChuvaNoCorpo c = Chuva; return ChuvaMalha.Tipos(smr, Partes, c != null ? c.tipos : tipos); } }

    bool Rascunhada { get { return smr != null && !seca && Chuva == null && !ChuvaNoCorpoEditor.Antiga(smr); } }

    // o que o botao Aplicar vai aplicar
    List<Marca> AAplicar()
    {
        VRCAvatarDescriptor a = Avatar;
        List<Marca> l = outras.Where(m => m.malha != null && m.malha != smr && m.malha.GetComponentInParent<VRCAvatarDescriptor>(true) == a && ChuvaNoCorpoEditor.Achar(m.malha) == null && !ChuvaNoCorpoEditor.Antiga(m.malha)).ToList();
        if (Rascunhada) l.Insert(0, new Marca { malha = smr, partes = partes, tipos = tipos });
        return l;
    }

    IEnumerable<SkinnedMeshRenderer> Molhadas() { return Todas.Select(c => c.malha).Concat(AAplicar().Select(m => m.malha)).Concat(Antigas(Avatar)).Distinct(); }
    Material Mat
    {
        get
        {
            ChuvaNoCorpo c = Chuva;
            if (c != null && c.material != null) return c.material;
            return DoRascunho;
        }
    }
    // o visual das malhas ainda nao aplicadas: um so para todas
    Material DoRascunho
    {
        get
        {
            if (rascunho == null)
            {
                // malha nova num avatar que ja tem chuva: comeca igual as outras
                Material outro = Todas.Select(x => x.material).FirstOrDefault(m => m != null);
                rascunho = outro != null ? new Material(outro) : ChuvaNoCorpoEditor.Rascunho();
                rascunho.hideFlags = HideFlags.HideAndDontSave;
            }
            return rascunho;
        }
    }

    int estado;

    // muda quando a pose, os blendshapes, as pecas ligadas, os materiais ou a chuva mudam
    int Estado()
    {
        VRCAvatarDescriptor a = Avatar;
        if (a == null) return 0;
        unchecked
        {
            int h = 17;
            Action<int> mais = x => h = h * 31 + x;
            foreach (Transform t in a.GetComponentsInChildren<Transform>(false)) { mais(t.GetInstanceID()); if (t == a.transform) { mais(t.localScale.GetHashCode()); continue; } mais(t.localPosition.GetHashCode()); mais(t.localRotation.GetHashCode()); mais(t.localScale.GetHashCode()); }
            foreach (Renderer r in a.GetComponentsInChildren<Renderer>(false))
            {
                mais(r.enabled ? 1 : 2);
                foreach (Material m in r.sharedMaterials) mais(m != null ? m.GetInstanceID() : 0);
                var s = r as SkinnedMeshRenderer;
                if (s == null || s.sharedMesh == null) continue;
                mais(s.sharedMesh.GetInstanceID());
                for (int i = 0; i < s.sharedMesh.blendShapeCount; i++) mais(s.GetBlendShapeWeight(i).GetHashCode());
            }
            foreach (ChuvaNoCorpo c in Todas) { mais(c.malha.GetInstanceID()); mais(c.material != null ? c.material.GetInstanceID() : 0); foreach (int p in c.partes ?? new int[0]) mais(p); foreach (int p in c.tipos ?? new int[0]) mais(p); }
            mais(smr.GetInstanceID());
            foreach (Marca m in AAplicar()) { mais(m.malha.GetInstanceID()); foreach (int p in m.partes) mais(p); foreach (int p in m.tipos ?? new int[0]) mais(p); }
            return h;
        }
    }

    void Carregar()
    {
        estado = Estado();
        palco.Carregar(Avatar);
        Molhar();
    }

    void Molhar()
    {
        palco.NovaChuva();
        if (Avatar == null) return;
        foreach (ChuvaNoCorpo c in Todas) palco.Molhar(c.malha, c.partes, c.tipos, c.material);
        foreach (Marca m in AAplicar()) palco.Molhar(m.malha, m.partes, m.tipos, DoRascunho);
        fotos = true;
    }

    void Trocar(SkinnedMeshRenderer r)
    {
        bool mesmo = smr != null && r != null && Avatar == r.GetComponentInParent<VRCAvatarDescriptor>(true);
        Guardado volta = null;
        if (!mesmo)
        {
            if (Avatar != null) guardados.Add(new Guardado { malha = smr, partes = partes, tipos = tipos, outras = outras, seca = seca, rascunho = rascunho, opcoes = menuDe == Avatar ? opcoes : null });
            else if (rascunho != null) DestroyImmediate(rascunho);
            outras = new List<Marca>();
            rascunho = null;
            VRCAvatarDescriptor av = r != null ? r.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
            volta = av != null ? DoAvatar(av) : null;
            if (volta != null)
            {
                guardados.Remove(volta);
                outras = volta.outras; rascunho = volta.rascunho;
                if (volta.opcoes != null) { opcoes = volta.opcoes; menuDe = av; simulador = new ChuvaSimulador(); }
                if (volta.malha != r) { if (!volta.seca) outras.Add(new Marca { malha = volta.malha, partes = volta.partes, tipos = volta.tipos }); volta = null; }
            }
        }
        else if (r != smr && Rascunhada) outras.Add(new Marca { malha = smr, partes = partes, tipos = tipos });
        smr = r;
        seca = false;
        Marca ja = outras.Find(m => m.malha == r);
        outras.RemoveAll(m => m.malha == r || m.malha == null);
        partes = new int[0]; tipos = ja != null ? ja.tipos : new int[0];
        if (r != null && r.sharedMesh != null)
        {
            // sugere a pele; sem nome conhecido, o primeiro material
            string[] pele = { "skin", "body", "pele", "corpo", "fur" };
            Material[] ms = r.sharedMaterials;
            var l = Enumerable.Range(0, Mathf.Min(ms.Length, r.sharedMesh.subMeshCount)).Where(i => ms[i] != null && pele.Any(p => ms[i].name.ToLowerInvariant().Contains(p))).ToList();
            partes = ja != null ? ja.partes : l.Count > 0 ? l.ToArray() : new[] { 0 };
        }
        if (volta != null) { partes = volta.partes; tipos = volta.tipos; seca = volta.seca; }
        refazer = true;
        if (palco != null) { Carregar(); if (!mesmo) palco.Enquadrar(0, false); refazer = false; }
        Montar();
    }

    Guardado DoAvatar(VRCAvatarDescriptor av) { return guardados.Find(g => g.malha != null && g.malha.GetComponentInParent<VRCAvatarDescriptor>(true) == av); }

    void Ir(VRCAvatarDescriptor av)
    {
        Guardado g = DoAvatar(av);
        SkinnedMeshRenderer r = g != null ? g.malha : Sugerir(av);
        if (r != null) Trocar(r);
    }

    // acompanha a Hierarchy. trocar = a selecao acabou de mudar; senao so confere o aviso,
    // para nao desfazer uma troca feita pela lista da janela
    void Seguir(bool trocar)
    {
        if (palco == null || rootVisualElement.childCount == 0) return;
        GameObject g = Selection.activeGameObject, falta = null;
        if (g != null && !EditorUtility.IsPersistent(g) && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(g) == null)
        {
            VRCAvatarDescriptor av = g.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (av == null) falta = SemDescriptor(g.GetComponentsInParent<Animator>(true));
            else if (av != Avatar && (trocar || av.gameObject == semDescriptor) && Sugerir(av) != null) { semDescriptor = null; Ir(av); return; }
        }
        if (vazio != null)
        {
            // a janela estava vazia e agora ha o que mostrar
            VRCAvatarDescriptor achado = smr == null ? Avatares().FirstOrDefault(x => Sugerir(x) != null) : null;
            if (achado != null) { semDescriptor = falta; Ir(achado); return; }
            if (Avatar != null && smr.sharedMesh != null) { semDescriptor = falta; refazer = true; Carregar(); Montar(); palco.Enquadrar(0, false); return; }
        }
        if (falta == semDescriptor) return;
        semDescriptor = falta;
        Montar();
    }

    static GameObject SemDescriptor(IEnumerable<Animator> todos)
    {
        Animator a = todos.LastOrDefault(x => x.avatar != null && x.avatar.isHuman && x.GetComponentInParent<VRCAvatarDescriptor>(true) == null && x.GetComponentInChildren<SkinnedMeshRenderer>(true) != null);
        return a != null ? a.gameObject : null;
    }

    VisualElement Falta(GameObject g)
    {
        return Caixa("ch-falta", Texto(g.name + " não tem o componente VRC Avatar Descriptor. Sem ele, o avatar não recebe a chuva nem pode ser enviado ao VRChat.", "ch-aviso"),
            Botao("Adicionar e usar este avatar", null, () => Tentar(() => Adicionar(g)), "ch-azul ch-fim"));
    }

    void Adicionar(GameObject g)
    {
        if (g == null) return;
        VRCAvatarDescriptor d = g.GetComponent<VRCAvatarDescriptor>();
        if (d == null)
        {
            d = Undo.AddComponent<VRCAvatarDescriptor>(g);
            // ponto de vista entre os olhos; sem ossos de olho, um pouco acima do osso da cabeca
            var an = g.GetComponent<Animator>();
            Transform e = an.GetBoneTransform(HumanBodyBones.LeftEye), o = an.GetBoneTransform(HumanBodyBones.RightEye), h = an.GetBoneTransform(HumanBodyBones.Head);
            if (e != null && o != null) d.ViewPosition = g.transform.InverseTransformPoint((e.position + o.position) / 2);
            else if (h != null) d.ViewPosition = g.transform.InverseTransformPoint(h.position) * 1.05f;
        }
        semDescriptor = null;
        Selection.activeGameObject = g; // o Inspector do SDK completa o componente
        if (Avatar != d) Ir(d);
    }

    static SkinnedMeshRenderer Sugerir(VRCAvatarDescriptor av)
    {
        SkinnedMeshRenderer[] rs = av.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
        ChuvaNoCorpo c = av.GetComponentsInChildren<ChuvaNoCorpo>(true).FirstOrDefault(x => x.malha != null);
        if (c != null) return c.malha;
        return rs.FirstOrDefault(ChuvaNoCorpoEditor.Antiga)
            ?? rs.FirstOrDefault(r => r.name.ToLowerInvariant() == "body" || r.name.ToLowerInvariant() == "corpo")
            ?? rs.OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
    }

    static VRCAvatarDescriptor[] Avatares()
    {
        return UnityEngine.Object.FindObjectsByType<VRCAvatarDescriptor>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).OrderByDescending(a => a.gameObject.activeInHierarchy).ThenBy(a => a.name).ToArray();
    }

    // ---- vida da janela ----

    void OnEnable()
    {
        palco = new ChuvaPalco();
        EditorApplication.update += Andar;
        EditorApplication.hierarchyChanged += Mudou;
        Undo.undoRedoPerformed += Desfez;
        EditorApplication.playModeStateChanged += Play;
    }

    void OnDisable()
    {
        EditorApplication.update -= Andar;
        EditorApplication.hierarchyChanged -= Mudou;
        Undo.undoRedoPerformed -= Desfez;
        EditorApplication.playModeStateChanged -= Play;
        if (palco != null) palco.Dispose();
        palco = null;
        if (tela != null) DestroyImmediate(tela);
        foreach (RenderTexture r in minis) DestroyImmediate(r);
        minis.Clear();
        if (rascunho != null) DestroyImmediate(rascunho);
        foreach (Guardado g in guardados) if (g.rascunho != null) DestroyImmediate(g.rascunho);
        guardados.Clear();
    }

    void OnSelectionChange() { if (visivel) Seguir(true); else seguir = true; }
    void OnBecameVisible() { visivel = true; if (seguir) { seguir = false; Seguir(true); } }
    void OnBecameInvisible() { visivel = false; }
    void OnFocus() { refazer = true; Seguir(false); }
    void Mudou() { refazer = true; Seguir(false); }
    void Desfez() { refazer = true; if (rootVisualElement.childCount > 0) { Montar(); Seguir(false); } }
    void Play(PlayModeStateChange e) { refazer = true; if (rootVisualElement.childCount > 0) Montar(); }

    void CreateGUI()
    {
        rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.shjmb.chuva-no-corpo/Editor/ChuvaJanela.uss"));
        if (smr == null)
        {
            VRCAvatarDescriptor av = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>(true) : null;
            if (av == null) av = Avatares().FirstOrDefault();
            if (av != null) { Trocar(Sugerir(av)); Seguir(false); return; }
        }
        Montar();
        if (Avatar != null) { Carregar(); palco.Enquadrar(0, false); refazer = false; }
        Seguir(false);
    }

    void Andar()
    {
        double agora = EditorApplication.timeSinceStartup;
        if (!visivel || palco == null || imagem == null) return;
        // camera parada: 30 quadros por segundo bastam para as gotas. Em movimento: todos os que der
        bool mexendo = gesto != Gesto.Nenhum || palco.Andando || conferirMouse;
        if (agora < (mexendo ? antes + 1.0 / 150 : proximo)) return;
        proximo = agora + 1.0 / 30;
        Quadro((float)Math.Min(agora - antes, .1));
        antes = agora;
    }

    void Quadro(float dt)
    {
        if (refazer && gesto == Gesto.Nenhum && !palco.Andando)
        {
            refazer = false;
            if (smr == null && vazio == null) { Montar(); return; }
            if (Estado() != estado) Carregar(); // refazer as fotos demora: so quando algo mudou
            foreach (Action a in sincronizar) a();
        }
        if (smr == null) return;
        if (andando) palco.tempo += dt;
        palco.Passo(dt, Voo());
        simulador.Passo(dt);
        if (conferirMouse) ConferirMouse();
        float px = EditorGUIUtility.pixelsPerPoint;
        Rect r = imagem.contentRect;
        if (!(r.width > 10) || !(r.height > 10)) return;
        int w = Mathf.RoundToInt(r.width * px), h = Mathf.RoundToInt(r.height * px);
        if (tela == null || tela.width != w || tela.height != h)
        {
            if (tela != null) DestroyImmediate(tela);
            tela = Nova(w, h);
            imagem.image = tela;
        }
        palco.Desenhar(tela, molhado, new Vector2((painel.layout.width + 8) / r.width, (faixa.layout.height + 8) / r.height));
        if (fotos) { fotos = false; Fotos(); }
        imagem.MarkDirtyRepaint();
    }

    static RenderTexture Nova(int w, int h)
    {
        return new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
    }

    // os cartoes mostram o proprio avatar em cada estilo
    void Fotos()
    {
        var m = new Material(Mat) { hideFlags = HideFlags.HideAndDontSave };
        float t = palco.tempo;
        palco.tempo = 12;
        for (int i = 0; i < botoes.Count; i++)
        {
            while (minis.Count <= i) minis.Add(Nova(236, 136));
            ChuvaEstilos.Usar(botoes[i].Value, m);
            palco.Miniatura(minis[i], m);
            var im = botoes[i].Key.Q<Image>();
            im.image = minis[i];
            im.MarkDirtyRepaint();
        }
        palco.tempo = t;
        DestroyImmediate(m);
    }

    // ---- pecas da tela ----

    static VisualElement Caixa(string classes, params VisualElement[] filhos)
    {
        var v = new VisualElement();
        foreach (string c in classes.Split(' ')) if (c != "") v.AddToClassList(c);
        foreach (VisualElement f in filhos) v.Add(f);
        return v;
    }
    static Label Texto(string t, string classe = null) { var l = new Label(t); if (classe != null) l.AddToClassList(classe); return l; }
    static Button Botao(string t, string icone, Action a, string classe = null)
    {
        var b = new Button(a);
        b.RemoveFromClassList("unity-button");
        b.AddToClassList("ch-bt");
        if (classe != null) b.AddToClassList(classe);
        if (icone != null) b.Add(new ChuvaIcone(icone));
        if (t != null) b.Add(new Label(t)); else b.AddToClassList("ch-so");
        return b;
    }

    void Tentar(Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Chuva no Corpo", e.Message, "OK"); }
        refazer = true;
        Montar();
    }

    void Mexer(string nome, Action<Material> f)
    {
        var ms = new HashSet<Material> { Mat };
        if (juntas) foreach (ChuvaNoCorpo c in Todas) if (c.material != null) ms.Add(c.material);
        if (juntas && AAplicar().Count > 0) ms.Add(DoRascunho);
        Undo.RecordObjects(ms.ToArray(), nome);
        foreach (Material m in ms) { f(m); EditorUtility.SetDirty(m); }
        foreach (Action a in sincronizar) a();
    }

    void Montar()
    {
        VisualElement r = rootVisualElement;
        r.Clear();
        sincronizar.Clear();
        botoes.Clear();
        vazio = null; pop = null; lista = null;
        if (abaRolagem != null) abaRolou = abaRolagem.scrollOffset.y;
        palco.Realce = null;
        VisualElement raiz = Caixa("ch-raiz");
        r.Add(raiz);
        btTema = null;
        Tema();
        imagem = new Image { image = tela, scaleMode = ScaleMode.StretchToFill };
        imagem.AddToClassList("ch-imagem");
        raiz.Add(imagem);
        if (Avatar == null || smr.sharedMesh == null)
        {
            GameObject falta = semDescriptor != null ? semDescriptor : SemDescriptor(UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID));
            vazio = falta != null ? Caixa("ch-vazio", Falta(falta)) : Caixa("ch-vazio", Texto("Coloque um avatar do VRChat na cena para comecar."), Botao("Procurar de novo", null, () => { VRCAvatarDescriptor a = Avatares().FirstOrDefault(); if (a != null) Trocar(Sugerir(a)); }));
            vazio.style.right = 0;
            raiz.Add(vazio);
            imagem = null;
            return;
        }
        Camera(imagem);
        if (semDescriptor != null) { VisualElement f = Falta(semDescriptor); f.AddToClassList("ch-solto"); raiz.Add(f); }

        btSeco = Botao("Seco", null, () => { molhado = false; Vista(); });
        btMolhado = Botao("Molhado", null, () => { molhado = true; Vista(); });
        btTocar = Botao(null, "pausa", () => { andando = !andando; Vista(); });
        btTocar.tooltip = "Pausar ou continuar as gotas";
        // fica preso no topo da aba Configuracoes, sem rolar junto com os ajustes
        vista = Caixa("ch-vista", Caixa("ch-linha", btSeco, btMolhado, btTocar), Caixa("ch-linha", Botao("Rosto", null, () => palco.Enquadrar(0, true)), Botao("Busto", null, () => palco.Enquadrar(1, true)), Botao("Corpo", null, () => palco.Enquadrar(2, true))));

        etiqueta = Texto("", "ch-etiqueta");
        etiqueta.pickingMode = PickingMode.Ignore;
        etiqueta.style.display = DisplayStyle.None;
        raiz.Add(etiqueta);

        painel = Caixa("ch-solto ch-painel");
        painel.style.bottom = 112;
        abas = Caixa("ch-abas");
        string[] nomes = { "Configurações", "Menu do jogo" };
        for (int i = 0; i < nomes.Length; i++)
        {
            int k = i;
            var b = new Button(() => { aba = k; listaAberta = false; abaRolagem.scrollOffset = Vector2.zero; if (k == 1) { molhado = true; Vista(); } Aba(); }) { text = nomes[i] };
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-aba");
            abas.Add(b);
        }
        btTema = Botao(null, "sol", () => { Claro = !Claro; Tema(); }, "ch-tema");
        abas.Add(btTema);
        Tema();
        painel.Add(abas);
        painel.Add(vista);
        var rolagem = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
        rolagem.AddToClassList("ch-x");
        conteudo = rolagem.contentContainer;
        abaRolagem = rolagem;
        painel.Add(rolagem);
        raiz.Add(painel);

        faixa = Caixa("ch-solto ch-faixa");
        var sc = new ScrollView(ScrollViewMode.Horizontal) { verticalScrollerVisibility = ScrollerVisibility.Hidden };
        sc.AddToClassList("ch-cartoes");
        cartoes = sc.contentContainer;
        sc.contentViewport.RegisterCallback<GeometryChangedEvent>(e => Largura(e.newRect.width));
        faixa.Add(sc);
        btAplicar = Botao("Aplicar chuva", "gota", Aplicar, "ch-azul");
        btRemover = Botao("Remover", "lixo", Remover);
        faixa.Add(Caixa("ch-acoes", btAplicar, btRemover));
        raiz.Add(faixa);

        foreach (VisualElement l in raiz.Query<VisualElement>(className: "ch-solto").ToList())
            if (l.childCount > 0 && l != painel && l != faixa) l[l.childCount - 1].AddToClassList("ch-fim");
        foreach (VisualElement l in vista.Children()) l[l.childCount - 1].AddToClassList("ch-fim");
        btAplicar.AddToClassList("ch-fim"); btRemover.AddToClassList("ch-fim");
        Cartoes();
        Vista();
        Aba();
    }

    void Remover()
    {
        Action esta = () => Tentar(() => { ChuvaNoCorpo c = Chuva; if (c == null) return; rascunho = Rascunhar(c.material); partes = c.partes; tipos = c.tipos; ChuvaNoCorpoEditor.Remover(c); seca = true; });
        ChuvaNoCorpo[] ts = Todas;
        if (ts.Length == 0) return;
        if (Chuva == null) { if (ts.Length == 1) { Secar(ts[0].malha); return; } } else if (ts.Length == 1) { esta(); return; }
        var g = new GenericMenu();
        if (Chuva != null) g.AddItem(new GUIContent("Remover de " + smr.name), false, () => esta());
        g.AddItem(new GUIContent("Remover das " + ts.Length + " malhas"), false, () => Tentar(() => { rascunho = Rascunhar(Mat); tipos = Tipos; partes = Partes; foreach (ChuvaNoCorpo c in ts) if (c != null) ChuvaNoCorpoEditor.Remover(c); seca = true; }));
        g.ShowAsContext();
    }

    Material Rascunhar(Material m)
    {
        Material n = m != null ? new Material(m) { hideFlags = HideFlags.HideAndDontSave } : null;
        if (rascunho != null) DestroyImmediate(rascunho);
        return n;
    }

    void Vista()
    {
        btSeco.EnableInClassList("ch-on", !molhado);
        btMolhado.EnableInClassList("ch-on", molhado);
        btTocar.Q<ChuvaIcone>().Nome = andando ? "pausa" : "toca";
        bool tem = Chuva != null, antiga = Antigas(Avatar).Length > 0;
        int faltam = antiga ? 0 : AAplicar().Count;
        tem = tem || Todas.Length > 0;
        bool pronta = tem && faltam == 0;
        btAplicar.SetEnabled(tem || faltam > 0);
        btAplicar.Q<Label>().text = pronta ? "Chuva aplicada" : faltam > 1 ? "Aplicar em " + faltam : "Aplicar chuva";
        btAplicar.Q<ChuvaIcone>().Nome = pronta ? "ok" : "gota";
        btAplicar.EnableInClassList("ch-azul", !pronta);
        btAplicar.tooltip = pronta ? "A chuva entra sozinha no Play e no upload. Os ajustes ja valem." : "O avatar nao e alterado: a chuva entra sozinha no Play e no upload.";
        btAplicar.style.display = antiga ? DisplayStyle.None : DisplayStyle.Flex;
        btRemover.style.display = tem ? DisplayStyle.Flex : DisplayStyle.None;
        btAplicar.parent.style.display = antiga ? DisplayStyle.None : DisplayStyle.Flex;
    }

    void Aplicar()
    {
        List<Marca> l = AAplicar();
        ChuvaNoCorpo c = Chuva != null ? Chuva : Todas.FirstOrDefault();
        if (l.Count == 0 && c != null) { Selection.activeGameObject = c.gameObject; EditorGUIUtility.PingObject(c.gameObject); return; }
        Tentar(() =>
        {
            // todas ou nenhuma, num Ctrl+Z so
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Aplicar chuva");
            int grupo = Undo.GetCurrentGroup();
            try { foreach (Marca m in l) ChuvaNoCorpoEditor.Aplicar(m.malha, m.partes, DoRascunho, m.tipos); Undo.CollapseUndoOperations(grupo); outras.Clear(); }
            catch { Undo.RevertAllDownToGroup(grupo); throw; }
        });
    }

    // ---- camera: os mesmos controles da aba Scene ----
    // Alt+esquerdo gira, meio move, direito olha (com WASD/QE voa), roda e Alt+direito dao zoom, F enquadra

    enum Gesto { Nenhum, Orbitar, Mover, Olhar, Zoom }
    Gesto gesto; bool correndo; float veloc = 1;
    readonly HashSet<KeyCode> teclas = new HashSet<KeyCode>();

    static Gesto QualGesto(int botao, bool alt, bool ctrl)
    {
        if (botao == 2) return Gesto.Mover;
        if (botao == 1) return alt ? Gesto.Zoom : Gesto.Olhar;
        if (botao != 0) return Gesto.Nenhum;
        if (alt) return ctrl ? Gesto.Mover : Gesto.Orbitar;
        return Tools.current == Tool.View ? Gesto.Mover : Gesto.Nenhum; // ferramenta da maozinha
    }

    static bool DeVoo(KeyCode k)
    {
        return k == KeyCode.W || k == KeyCode.A || k == KeyCode.S || k == KeyCode.D || k == KeyCode.Q || k == KeyCode.E
            || k == KeyCode.UpArrow || k == KeyCode.DownArrow || k == KeyCode.LeftArrow || k == KeyCode.RightArrow;
    }

    static Vector2 Na(VisualElement v, Vector2 p) { return new Vector2(p.x / v.contentRect.width, p.y / v.contentRect.height); }

    void Camera(VisualElement v)
    {
        int botao = -1; Vector2 ult = Vector2.zero;
        Action soltar = () =>
        {
            v.RemoveFromClassList("ch-c-" + gesto.ToString().ToLowerInvariant());
            botao = -1; gesto = Gesto.Nenhum; teclas.Clear();
        };
        soltar();
        v.focusable = true;
        v.RegisterCallback<PointerDownEvent>(e =>
        {
            if (botao >= 0) return;
            v.Focus();
            if (lista != null && e.button == 0 && !e.altKey)
            {
                SkinnedMeshRenderer r = palco.Apontar(Na(v, e.localPosition));
                e.StopPropagation();
                if (r != null) Escolher(r);
                return;
            }
            gesto = QualGesto(e.button, e.altKey, e.ctrlKey || e.commandKey);
            if (gesto == Gesto.Nenhum) return;
            palco.Parar();
            botao = e.button; ult = e.position; correndo = e.shiftKey;
            v.AddToClassList("ch-c-" + gesto.ToString().ToLowerInvariant());
            v.CapturePointer(e.pointerId);
            Apontado(null); etiqueta.style.display = DisplayStyle.None;
            e.StopPropagation();
        });
        v.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (botao < 0) { mouse = Na(v, e.localPosition); conferirMouse = lista != null; }
            if (botao < 0 || !v.HasPointerCapture(e.pointerId)) return;
            Vector2 p = e.position, d = p - ult;
            ult = p; correndo = e.shiftKey;
            if (gesto == Gesto.Orbitar) palco.Orbitar(d);
            else if (gesto == Gesto.Olhar) palco.Olhar(d);
            else if (gesto == Gesto.Mover) palco.Mover(d, v.contentRect.height);
            else palco.Zoom(Mathf.Max(1 - (Mathf.Abs(d.x) > Mathf.Abs(d.y) ? d.x : d.y) * (e.shiftKey ? .027f : .009f), .1f), null);
        });
        v.RegisterCallback<PointerUpEvent>(e => { if (e.button != botao) return; v.ReleasePointer(e.pointerId); soltar(); });
        v.RegisterCallback<PointerLeaveEvent>(e => { if (lista == null) return; conferirMouse = false; Apontado(null); etiqueta.style.display = DisplayStyle.None; });
        v.RegisterCallback<PointerCaptureOutEvent>(e => soltar());
        v.RegisterCallback<BlurEvent>(e => teclas.Clear());
        v.RegisterCallback<WheelEvent>(e =>
        {
            e.StopPropagation();
            float y = Mathf.Abs(e.delta.y) > .001f ? e.delta.y : e.delta.x; // com Shift, alguns mouses mandam no x
            if (gesto == Gesto.Olhar) { veloc = Mathf.Clamp(veloc * (1 - y * .05f), .05f, 10); return; }
            Rect r = v.contentRect;
            palco.PedirZoom(Mathf.Clamp(1 + y * (e.shiftKey ? .135f : .045f), .2f, 3), new Vector2(e.localMousePosition.x / r.width, e.localMousePosition.y / r.height));
        });
        v.RegisterCallback<KeyDownEvent>(e =>
        {
            correndo = e.shiftKey;
            if (gesto == Gesto.Olhar) { if (DeVoo(e.keyCode)) teclas.Add(e.keyCode); e.StopPropagation(); } // senao W e E trocariam a ferramenta do Unity
            else if (e.keyCode == KeyCode.F && !e.ctrlKey && !e.altKey && !e.commandKey) { palco.Enquadrar(2, true); e.StopPropagation(); }
        });
        v.RegisterCallback<KeyUpEvent>(e => { correndo = e.shiftKey; teclas.Remove(e.keyCode); });
    }

    float Eixo(KeyCode mais, KeyCode mais2, KeyCode menos, KeyCode menos2)
    {
        return (teclas.Contains(mais) || teclas.Contains(mais2) ? 1 : 0) - (teclas.Contains(menos) || teclas.Contains(menos2) ? 1 : 0);
    }

    Vector3 Voo()
    {
        if (gesto != Gesto.Olhar) return Vector3.zero;
        var d = new Vector3(Eixo(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow), Eixo(KeyCode.E, KeyCode.E, KeyCode.Q, KeyCode.Q), Eixo(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
        return d.normalized * (veloc * (correndo ? 5 : 1));
    }

    // ---- lista de pecas: o mouse por cima destaca em rosa, o clique molha ----

    [SerializeField] bool listaAberta;
    VisualElement lista; ScrollView abaRolagem; Label etiqueta; float rolou, abaRolou;
    SkinnedMeshRenderer calado; int caladoParte; // recem-clicado: sem rosa por cima, para ver o molhado
    Vector2 mouse; bool conferirMouse;

    void MenuMalhas() { listaAberta = !listaAberta; rolou = 0; Apontado(null); etiqueta.style.display = DisplayStyle.None; Aba(); }

    void Apontado(SkinnedMeshRenderer r, int parte = -1)
    {
        if (r != calado || parte != caladoParte) calado = null;
        palco.Realce = calado != null ? null : r;
        palco.RealceParte = parte;
        if (lista != null) foreach (VisualElement x in lista.Query<VisualElement>(className: "ch-item").ToList()) x.EnableInClassList("ch-rosa", r != null && x.userData as SkinnedMeshRenderer == r);
    }

    void AoPassar(VisualElement v, SkinnedMeshRenderer r, int parte = -1)
    {
        v.RegisterCallback<PointerEnterEvent>(e => Apontado(r, parte));
        v.RegisterCallback<PointerLeaveEvent>(e => Apontado(null));
    }

    // no modelo, so com a lista aberta: assim o rosa nao atrapalha quem esta vendo a chuva
    void ConferirMouse()
    {
        conferirMouse = false;
        if (lista == null || gesto != Gesto.Nenhum) return;
        SkinnedMeshRenderer r = palco.Apontar(mouse);
        Apontado(r);
        etiqueta.text = r != null ? r.name : "";
        etiqueta.style.display = r != null ? DisplayStyle.Flex : DisplayStyle.None;
        etiqueta.style.left = mouse.x * imagem.contentRect.width + 16;
        etiqueta.style.top = mouse.y * imagem.contentRect.height + 14;
    }

    void Escolher(SkinnedMeshRenderer r)
    {
        molhado = true;
        if (r == smr) { seca = false; Molhar(); Montar(); } else Trocar(r);
        calado = r; caladoParte = -1;
    }

    // qual avatar e qual malha; a lista abre logo abaixo
    void Seletor()
    {
        Button malha = Botao(Avatar.name + ": " + smr.name, "corpo", MenuMalhas, "ch-seletor");
        malha.tooltip = "Escolher as pecas que molham, ou trocar de avatar";
        malha.Add(new ChuvaIcone(listaAberta ? "seta" : "direita") { style = { marginLeft = 8, marginRight = 0 } });
        conteudo.Add(malha);
        if (!listaAberta) return;
        lista = Caixa("ch-lista");
        lista.Add(Texto("Passe o mouse para achar a peca, aqui ou no modelo. Clique para molhar.", "ch-fraco"));
        var rol = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
        VRCAvatarDescriptor av = Avatar;
        HashSet<SkinnedMeshRenderer> molhadas = new HashSet<SkinnedMeshRenderer>(Molhadas());
        foreach (SkinnedMeshRenderer s in av.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(x => x.sharedMesh != null))
        {
            SkinnedMeshRenderer k = s;
            var b = new Button(() => Escolher(k)) { userData = k };
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-item"); b.AddToClassList("ch-baixo");
            b.EnableInClassList("ch-atual", k == smr);
            b.Add(new ChuvaIcone("gota") { style = { marginRight = 8, opacity = molhadas.Contains(k) ? 1 : .15f } });
            b.Add(Texto(k.name, "ch-nome"));
            if (!k.enabled || !k.gameObject.activeInHierarchy) b.Add(Texto("desligada", "ch-fraco"));
            if (molhadas.Contains(k) && !ChuvaNoCorpoEditor.Antiga(k))
            {
                Button x = Botao(null, "lixo", () => Secar(k), "ch-secar");
                x.tooltip = "Tirar a chuva desta peca";
                b.Add(x);
            }
            AoPassar(b, k);
            rol.Add(b);
        }
        VRCAvatarDescriptor[] outros = Avatares().Where(a => a != av && Sugerir(a) != null).ToArray();
        if (outros.Length > 0) rol.Add(Texto("Outros avatares", "ch-titulo"));
        foreach (VRCAvatarDescriptor a in outros)
        {
            VRCAvatarDescriptor k = a;
            var b = new Button(() => Ir(k));
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-item"); b.AddToClassList("ch-baixo");
            b.Add(new ChuvaIcone("corpo") { style = { marginRight = 8 } });
            b.Add(Texto(k.name, "ch-nome"));
            rol.Add(b);
        }
        lista.Add(rol);
        conteudo.Add(lista);
        float volta = rolou;
        rol.verticalScroller.valueChanged += y => rolou = y;
        Voltar(rol, volta);
    }

    // depois de um clique tudo e refeito: volta a rolagem para onde estava
    static void Voltar(ScrollView rol, float y)
    {
        VisualElement c = rol.contentContainer;
        EventCallback<GeometryChangedEvent> uma = null;
        uma = e => { c.UnregisterCallback(uma); rol.scrollOffset = new Vector2(0, y); };
        c.RegisterCallback(uma);
        rol.schedule.Execute(() => c.UnregisterCallback(uma)).ExecuteLater(200);
    }

    void Secar(SkinnedMeshRenderer r)
    {
        ChuvaNoCorpo c = ChuvaNoCorpoEditor.Achar(r);
        Tentar(() =>
        {
            if (c != null)
            {
                if (rascunho == null) rascunho = Rascunhar(c.material);
                ChuvaNoCorpoEditor.Remover(c);
            }
            outras.RemoveAll(m => m.malha == r);
            if (r == smr) seca = true;
        });
    }

    // ---- estilos ----

    void Cartoes()
    {
        foreach (ChuvaEstilo e in ChuvaEstilos.Todos())
        {
            ChuvaEstilo k = e;
            var b = new Button(() => Mexer("Estilo " + k.nome, m => ChuvaEstilos.Usar(k, m)));
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-cartao");
            b.Add(new Image { scaleMode = ScaleMode.ScaleAndCrop });
            b.Add(new Label(k.nome));
            if (!k.pronto)
            {
                b.tooltip = "Botao direito para apagar";
                b.AddManipulator(new ContextualMenuManipulator(ev => ev.menu.AppendAction("Apagar estilo", _ => { ChuvaEstilos.Apagar(k.nome); fotos = true; Montar(); })));
            }
            cartoes.Add(b);
            botoes.Add(new KeyValuePair<Button, ChuvaEstilo>(b, k));
        }
        Button novo = Botao(null, "mais", PedirNome);
        novo.RemoveFromClassList("ch-bt");
        novo.AddToClassList("ch-cartao"); novo.AddToClassList("ch-novo");
        novo.tooltip = "Salvar os ajustes atuais como um estilo seu";
        cartoes.Add(novo);
        fotos = true;
    }

    // numa janela pequena os cartoes estreitam, para caber todos os prontos
    void Largura(float w)
    {
        if (botoes.Count == 0 || !(w > 0)) return;
        float c = Mathf.Clamp(Mathf.Floor((w - 30) / botoes.Count) - 5, 68, 96);
        foreach (var b in botoes) b.Key.style.width = c;
    }

    void MarcarEstilo()
    {
        Material m = Mat;
        bool achou = false;
        foreach (KeyValuePair<Button, ChuvaEstilo> p in botoes)
        {
            bool e = !achou && ChuvaEstilos.Igual(p.Value, m);
            achou |= e;
            p.Key.EnableInClassList("ch-on", e);
        }
    }

    void PedirNome()
    {
        if (pop != null) { pop.RemoveFromHierarchy(); pop = null; return; }
        var campo = new TextField { value = "Meu estilo", maxLength = 24 };
        campo.style.marginLeft = 0; campo.style.marginRight = 0; campo.style.marginBottom = 8;
        Label erro = Texto("", "ch-fraco");
        Action salvar = () =>
        {
            string n = campo.value.Trim();
            if (n == "") { erro.text = "Escreva um nome."; return; }
            if (ChuvaEstilos.Todos().Any(e => e.pronto && e.nome == n)) { erro.text = "Esse nome ja e de um estilo pronto."; return; }
            ChuvaEstilos.Salvar(n, Mat);
            Montar();
        };
        pop = Caixa("ch-solto ch-pop", Texto("Salvar como meu estilo", "ch-titulo"), campo, erro,
            Caixa("ch-linha", Botao("Salvar", null, salvar, "ch-azul"), Botao("Cancelar", null, PedirNome)));
        rootVisualElement[0].Add(pop);
        campo.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) salvar(); }, TrickleDown.TrickleDown);
        campo.Focus();
    }

    // ---- abas ----

    void Aba()
    {
        aba = Mathf.Clamp(aba, 0, 1);
        palco.Simulador = null;
        if (pop != null) { pop.RemoveFromHierarchy(); pop = null; }
        for (int i = 0; i < 2; i++) abas[i].EnableInClassList("ch-sel", i == aba);
        vista.style.display = aba == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (conteudo.childCount > 0) abaRolou = abaRolagem.scrollOffset.y;
        Voltar(abaRolagem, abaRolou);
        lista = null;
        if (aba == 0 && !secoes[2] && Antigas(Avatar).Length == 0) listaAberta = false;
        conteudo.Clear();
        sincronizar.Clear();
        sincronizar.Add(MarcarEstilo);
        if (EditorApplication.isPlayingOrWillChangePlaymode) conteudo.Add(Texto("O Unity esta no Play. Os ajustes de gotas e pele ficam salvos; para aplicar, remover ou criar o menu, saia do Play.", "ch-aviso"));
        if (Antigas(Avatar).Length > 0) { Antiga(); foreach (Action a in sincronizar) a(); return; }
        Label aviso = Texto("", "ch-aviso");
        conteudo.Add(aviso);
        sincronizar.Add(() => { aviso.text = palco.Erro ?? ""; aviso.style.display = palco.Erro == null ? DisplayStyle.None : DisplayStyle.Flex; });
        if (aba == 1) MenuDoJogo();
        else
        {
            Secao(0, "Gotas", Gotas);
            Secao(1, "Pele molhada", Pele);
            Secao(2, "Onde molha", Onde);
        }
        foreach (Action a in sincronizar) a();
    }

    void Antiga()
    {
        SkinnedMeshRenderer[] rs = Antigas(Avatar);
        Seletor();
        conteudo.Add(Texto("A versao antiga do Chuva no Corpo trocou " + (rs.Length == 1 ? "a malha " : "estas malhas: ") + string.Join(", ", rs.Select(r => r.name)) + ".\n\nO botao azul devolve as originais e mantem a chuva, com os mesmos ajustes. Da para desfazer com Ctrl+Z.", "ch-aviso"));
        Button a = Botao("Devolver e manter a chuva", null, () => Tentar(() => ChuvaNoCorpoEditor.ConverterTodas(rs)), "ch-azul");
        Button b = Botao("Devolver e tirar a chuva", null, () => Tentar(() => { foreach (SkinnedMeshRenderer r in rs) ChuvaNoCorpoEditor.Restaurar(r); }));
        a.style.marginRight = 0; a.style.marginBottom = 7;
        conteudo.Add(a); conteudo.Add(b);
    }

    // titulo que abre e fecha o seu pedaco da aba
    void Secao(int i, string nome, Action encher)
    {
        VisualElement fora = conteudo, dentro = Caixa("ch-secao");
        var seta = new ChuvaIcone(secoes[i] ? "seta" : "direita");
        var b = new Button(() => { secoes[i] = !secoes[i]; if (i == 2 && listaAberta) { MenuMalhas(); return; } dentro.style.display = secoes[i] ? DisplayStyle.Flex : DisplayStyle.None; seta.Nome = secoes[i] ? "seta" : "direita"; });
        b.RemoveFromClassList("unity-button");
        b.AddToClassList("ch-cabeca");
        b.Add(seta); b.Add(new Label(nome) { pickingMode = PickingMode.Ignore });
        dentro.style.display = secoes[i] ? DisplayStyle.Flex : DisplayStyle.None;
        fora.Add(b); fora.Add(dentro);
        conteudo = dentro;
        try { encher(); } finally { conteudo = fora; }
    }

    void Gotas()
    {
        Barra("Gotas paradas", "_ChuvaParadas", "%");
        Barra("Gotas escorrendo", "_ChuvaEscorrendo", "%");
        Barra("Tamanho", "_ChuvaTamanho", "x");
        Barra("Relevo", "_ChuvaRelevo", "");
        Barra("Brilho", "_ChuvaBrilho", "");
        Barra("Velocidade", "_ChuvaVelocidade", "x");
        Chave("Seguir a gravidade", "Ao levantar o braco, a gota cai para baixo", () => Mat.GetFloat("_ChuvaGravidade") > .5f, v => Mexer("Gravidade", m => m.SetFloat("_ChuvaGravidade", v ? 1 : 0)));
    }

    void Pele()
    {
        Barra("Escurecer a pele", "_ChuvaPele", "%");
        Barra("Brilho da pele molhada", "_ChuvaPelicula", "");
        Barra("Poros", "_ChuvaPoros", "");
        // so para quem tem pelo, escamas ou osso
        BarraDe("Tamanho das mechas", "_ChuvaPeloTamanho", ChuvaPelo.PELUGEM, ChuvaPelo.VOLUME);
        BarraDe("Altura do pelo", "_ChuvaPeloAltura", ChuvaPelo.VOLUME, ChuvaPelo.VOLUME);
        BarraDe("Tamanho da textura", "_ChuvaEscamaTamanho", ChuvaPelo.ESCAMAS, ChuvaPelo.TUBARAO);
        BarraDe("Relevo da textura", "_ChuvaRelevoPeca", ChuvaPelo.ESCAMAS, ChuvaPelo.TUBARAO);
        var cor = new ColorField { showAlpha = false };
        cor.style.width = 76; cor.style.marginRight = 0;
        cor.RegisterValueChangedCallback(e => Mexer("Luz dentro da gota", m => m.SetColor("_ChuvaCorInterna", e.newValue)));
        sincronizar.Add(() => cor.SetValueWithoutNotify(Mat.GetColor("_ChuvaCorInterna")));
        conteudo.Add(Caixa("ch-linha", Texto("Luz dentro da gota", "ch-x"), cor));
    }

    // uma barra que so aparece quando algum tipo entre de e ate esta em uso
    void BarraDe(string nome, string prop, int de, int ate)
    {
        Barra(nome, prop, "x");
        VisualElement b = conteudo[conteudo.childCount - 1];
        sincronizar.Add(() => b.style.display = TemTipo(de, ate) ? DisplayStyle.Flex : DisplayStyle.None);
    }

    bool TemTipo(int de, int ate)
    {
        Func<int, bool> e = t => t >= de && t <= ate;
        return Tipos.Any(e) || (juntas && (Todas.Any(c => ChuvaMalha.Tipos(c.malha, c.partes, c.tipos).Any(e)) || AAplicar().Any(m => ChuvaMalha.Tipos(m.malha, m.partes, m.tipos).Any(e))));
    }

    static readonly string[] DICAS =
    {
        "Gotas paradas e escorrendo, com poros", "Para cabelo: gotas pequenas e rapidas, e mechas molhadas", "O tecido absorve: manchas escuras, quase sem gotas",
        "Pele com pelo curtinho: pelos finos deitados e muitas gotinhas presas", "Pelo molhado que junta em mechas", "Mechas levantadas da pele. E o mais pesado: use so onde aparece",
        "Escamas de peixe prateadas, que se cobrem como telhas e diminuem no rosto, nas mãos e nos pés", "Osso molhado: sulcos no comprimento e furinhos",
        "Pele de tubarão: dentinhos bem finos, com brilho de cetim. De longe parece lisa"
    };

    void Onde()
    {
        Mesh mesh = smr.sharedMesh;
        Material[] ms = smr.sharedMaterials;
        Seletor();
        conteudo.Add(Texto("Materiais", "ch-titulo"));
        Label total = Texto("", "ch-fraco");
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            int k = i;
            var b = new Button(() => { calado = smr; caladoParte = k; Marcar(k); Apontado(smr, k); });
            AoPassar(b, smr, k);
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-item");
            b.Add(Caixa("ch-marca", new ChuvaIcone("ok")));
            b.Add(Texto(i < ms.Length && ms[i] != null ? ms[i].name : "(vazio)", "ch-nome"));
            b.Add(Texto((mesh.GetIndexCount(i) / 3).ToString("N0") + " tri", "ch-fraco"));
            VisualElement como = Caixa("ch-tipos"), linha = null;
            for (int j = 0; j < ChuvaMalha.TIPOS.Length; j++)
            {
                int t = j;
                if (j % 3 == 0) como.Add(linha = Caixa("ch-linha"));
                Button x = Botao(ChuvaMalha.TIPOS[j], null, () => MudarTipo(k, t));
                x.tooltip = DICAS[j];
                if (j % 3 == 2 || j == ChuvaMalha.TIPOS.Length - 1) x.AddToClassList("ch-fim");
                sincronizar.Add(() => { int i2 = Array.IndexOf(Partes, k); x.EnableInClassList("ch-on", i2 >= 0 && Tipos[i2] == t); });
                linha.Add(x);
            }
            sincronizar.Add(() => { bool s = Partes.Contains(k); b.EnableInClassList("ch-sel", s); como.style.display = s ? DisplayStyle.Flex : DisplayStyle.None; });
            conteudo.Add(b);
            conteudo.Add(como);
        }
        sincronizar.Add(() => total.text = Partes.Concat(ChuvaMalha.Volumes(smr, Partes, Tipos)).Where(i => i < mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i) / 3).ToString("N0") + " triangulos a mais no avatar");
        conteudo.Add(total);
        conteudo.Add(Texto("Mascara", "ch-titulo"));
        var campo = new ObjectField { objectType = typeof(Texture2D), allowSceneObjects = false };
        campo.style.marginLeft = 0; campo.style.marginRight = 0;
        campo.RegisterValueChangedCallback(e => Mexer("Mascara", m => m.SetTexture("_ChuvaMascara", e.newValue as Texture)));
        sincronizar.Add(() => campo.SetValueWithoutNotify(Mat.GetTexture("_ChuvaMascara")));
        conteudo.Add(campo);
        conteudo.Add(Texto("Branco molha, preto fica seco. Vazia, molha tudo.", "ch-fraco"));
        if (Molhadas().Any(m => m != smr)) conteudo.Add(Texto("Outras malhas", "ch-titulo"));
        ChuvaNoCorpo[] ts = Todas;
        foreach (SkinnedMeshRenderer m in Molhadas())
        {
            if (m == smr) continue;
            SkinnedMeshRenderer k = m;
            var b = new Button(() => Escolher(k));
            AoPassar(b, k);
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-item");
            b.Add(Texto(k.name, "ch-nome"));
            b.Add(Texto(ChuvaNoCorpoEditor.Achar(k) != null ? "com chuva" : "falta aplicar", "ch-fraco"));
            conteudo.Add(b);
        }
        if (ts.Length > 1 || (ts.Length == 1 && Chuva == null)) Chave("Ajustar todas juntas", "Estilos, gotas, pele e mascara valem para todas as malhas", () => juntas, v => { juntas = v; foreach (Action a in sincronizar) a(); });
        Chave("Mostrar tambem na cena", "So uma previa, nao altera o avatar", () => ChuvaPrevia.Ligada, v => { ChuvaPrevia.Ligada = v; SceneView.RepaintAll(); foreach (Action a in sincronizar) a(); });
    }

    void Marcar(int k)
    {
        var l = new HashSet<int>(Partes);
        if (!l.Remove(k)) l.Add(k);
        int[] n = l.OrderBy(x => x).ToArray(), antes = Partes, ts = Tipos;
        // cada parte leva junto o seu tipo
        Guardar(n, n.Select(p => { int i = Array.IndexOf(antes, p); return i >= 0 ? ts[i] : ChuvaMalha.Sugerir(smr, p); }).ToArray());
    }

    void MudarTipo(int parte, int tipo)
    {
        int[] ts = Tipos; int i = Array.IndexOf(Partes, parte);
        if (i < 0) return;
        ts[i] = tipo;
        molhado = true; Vista();
        Guardar(Partes, ts);
    }

    void Guardar(int[] n, int[] ts)
    {
        ChuvaNoCorpo c = Chuva;
        if (c != null)
        {
            Undo.RecordObject(c, "Onde molha");
            c.partes = n; c.tipos = ts;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            EditorUtility.SetDirty(c);
            ChuvaPrevia.Reconferir();
        }
        else { partes = n; tipos = ts; seca = n.Length == 0; }
        Molhar();
        foreach (Action a in sincronizar) a();
    }

    // ---- menu do jogo ----

    void MenuDoJogo()
    {
        if (menuDe != Avatar) { menuDe = Avatar; opcoes = ChuvaMenuVRChat.Ler(menuDe); simulador = new ChuvaSimulador(); }
        palco.Simulador = simulador;
        Label dica = Texto("", "ch-fraco");
        dica.AddToClassList("ch-dica");
        ChuvaRoda roda = null;
        roda = new ChuvaRoda(opcoes, simulador, () => { if (roda == null) return; dica.text = roda.Dica; if (!molhado) { molhado = true; Vista(); } });
        dica.text = roda.Dica;
        conteudo.Add(roda);
        conteudo.Add(dica);
        for (int i = 0; i < 5; i++) LinhaDoMenu(i, roda);
        Action s = () => { foreach (Action a in sincronizar) a(); };
        Chave("Comecar com a chuva ligada", null, () => opcoes.ligada, v => { opcoes.ligada = v; s(); });
        Label bits = Texto("", "ch-fraco");
        bits.style.marginBottom = 6;
        sincronizar.Add(() => bits.text = "Usa " + (1 + 8 * opcoes.ver.Count(x => x)) + " dos 256 bits do avatar. O meio de cada controle e o visual da aba Configurações.");
        conteudo.Add(bits);
        if (Todas.Length == 0) { conteudo.Add(Texto("Para criar o menu, clique primeiro em Aplicar chuva.", "ch-aviso")); return; }
        Button b = Botao(ChuvaMenuVRChat.Existe(Avatar) ? "Atualizar menu do jogo" : "Criar menu do jogo", "jogo", () => Tentar(() =>
            EditorUtility.DisplayDialog("Chuva no Corpo", ChuvaMenuVRChat.Criar(Avatar, opcoes), "OK")), "ch-azul");
        b.style.marginRight = 0;
        conteudo.Add(b);
    }

    // icone (clique troca), nome (escreva por cima) e a chave de quem pode sair do menu
    void LinhaDoMenu(int i, ChuvaRoda roda)
    {
        var im = new Image { image = opcoes.Icone(i), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        Button ic = null;
        ic = Botao(null, null, () => EscolherIcone(i, () => { im.image = opcoes.Icone(i); roda.Refazer(); }), "ch-troca");
        ic.tooltip = "Trocar o icone";
        ic.Add(im);
        var nome = new TextField { value = opcoes.Nome(i), maxLength = 24, tooltip = "Nome no menu do jogo" };
        nome.AddToClassList("ch-x"); nome.AddToClassList("ch-campo");
        nome.RegisterValueChangedCallback(e => { opcoes.nomes[i] = e.newValue == ChuvaMenuOpcoes.Padrao(i) ? null : e.newValue; roda.Refazer(); });
        nome.RegisterCallback<FocusOutEvent>(e => nome.SetValueWithoutNotify(opcoes.Nome(i)));
        VisualElement l = Caixa("ch-linha ch-linha-menu", ic, nome);
        if (i >= 2)
        {
            int k = i - 2;
            var b = new Button(() => { opcoes.ver[k] = !opcoes.ver[k]; roda.Refazer(); foreach (Action a in sincronizar) a(); }) { tooltip = "Mostrar no menu" };
            b.RemoveFromClassList("unity-button");
            b.AddToClassList("ch-chave");
            b.Add(new VisualElement { pickingMode = PickingMode.Ignore });
            sincronizar.Add(() => { b.EnableInClassList("ch-sel", opcoes.ver[k]); ic.style.opacity = nome.style.opacity = opcoes.ver[k] ? 1 : .4f; });
            l.Add(b);
        }
        conteudo.Add(l);
    }

    void EscolherIcone(int i, Action pronto)
    {
        if (pop != null) pop.RemoveFromHierarchy();
        Action fechar = () => { if (pop != null) pop.RemoveFromHierarchy(); pop = null; };
        VisualElement grade = Caixa("ch-grade");
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ChuvaMenuVRChat.ICONES }))
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
            Button b = Botao(null, null, () => { opcoes.icones[i] = t == ChuvaMenuVRChat.IconePronto(ChuvaMenuOpcoes.Padrao(i)) ? null : t; fechar(); pronto(); }, "ch-troca");
            b.tooltip = t.name.Replace("Icone_", "");
            b.EnableInClassList("ch-on-icone", opcoes.Icone(i) == t);
            b.Add(new Image { image = t, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
            grade.Add(b);
        }
        var campo = new ObjectField { objectType = typeof(Texture2D), allowSceneObjects = false, value = opcoes.icones[i] };
        campo.style.marginLeft = 0; campo.style.marginRight = 0; campo.style.marginBottom = 6;
        campo.RegisterValueChangedCallback(e => { opcoes.icones[i] = e.newValue as Texture2D; pronto(); });
        pop = Caixa("ch-solto ch-pop ch-pop-icone", Texto("Icone de " + opcoes.Nome(i), "ch-titulo"), grade, Texto("Ou uma imagem sua", "ch-fraco"), campo,
            Texto("Maior que 256 pixels, vira uma copia menor.", "ch-fraco"), Botao("Fechar", null, fechar, "ch-fim"));
        rootVisualElement[0].Add(pop);
    }

    void Barra(string nome, string prop, string unidade)
    {
        Shader sh = Mat.shader;
        int id = sh.FindPropertyIndex(prop);
        Vector2 lim = sh.GetPropertyRangeLimits(id);
        float padrao = sh.GetPropertyDefaultFloatValue(id);
        Label num = Texto("", "ch-num");
        var s = new Slider(lim.x, lim.y) { tooltip = nome };
        s.AddToClassList("ch-slider");
        VisualElement cheio = Caixa("ch-cheio");
        cheio.pickingMode = PickingMode.Ignore;
        s.Q(className: "unity-base-slider__tracker").Add(cheio);
        s.RegisterValueChangedCallback(e => Mexer(nome, m => m.SetFloat(prop, e.newValue)));
        Button volta = Botao(null, "volta", () => Mexer(nome, m => m.SetFloat(prop, padrao)), "ch-volta");
        volta.tooltip = "Voltar ao padrao";
        sincronizar.Add(() =>
        {
            float v = Mat.GetFloat(prop);
            s.SetValueWithoutNotify(v);
            cheio.style.width = Length.Percent(Mathf.InverseLerp(lim.x, lim.y, v) * 100);
            num.text = unidade == "%" ? Mathf.RoundToInt(v * 100) + " %" : v.ToString("0.00") + (unidade == "x" ? " x" : "");
        });
        conteudo.Add(Caixa("ch-controle", Caixa("ch-linha", Texto(nome, "ch-x"), num, volta), s));
    }

    void Chave(string nome, string detalhe, Func<bool> ler, Action<bool> por)
    {
        var b = new Button(() => por(!ler())) { tooltip = nome };
        b.RemoveFromClassList("unity-button");
        b.AddToClassList("ch-chave");
        b.Add(new VisualElement { pickingMode = PickingMode.Ignore });
        sincronizar.Add(() => b.EnableInClassList("ch-sel", ler()));
        VisualElement t = Caixa("ch-x", new Label(nome));
        if (detalhe != null) t.Add(Texto(detalhe, "ch-fraco"));
        VisualElement l = Caixa("ch-linha", t, b);
        l.style.marginBottom = 8;
        conteudo.Add(l);
    }
}
#endif
