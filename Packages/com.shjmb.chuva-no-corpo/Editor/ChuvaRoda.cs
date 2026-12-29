// O menu redondo do VRChat dentro da janela: clica, entra no submenu e gira os controles
// como no jogo. Os valores vao para o ChuvaSimulador, que so muda o desenho da janela.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// o que o jogador estaria fazendo no jogo. Nada disto e salvo
public class ChuvaSimulador
{
    public bool ligada = true;
    public float forca = 1;                       // seca e molha aos poucos, como no jogo
    public float[] valor = { .5f, .5f, .5f };     // um por controle de ChuvaMenuVRChat.Controles
    public bool Mudando { get { return forca != (ligada ? 1 : 0); } }
    public void Passo(float dt) { forca = Mathf.MoveTowards(forca, ligada ? 1 : 0, dt / .8f); }
}

// Medidas, cores e comportamento seguem o menu do Gesture Manager, que imita o do jogo
public class ChuvaRoda : VisualElement
{
    const float LADO = 228, E = LADO / 300f, R = LADO / 2, DENTRO = LADO / 6, LIMITE = LADO / 3;
    const float GIRO = 100 * E * 1.2f; // diametro do controle de girar
    static readonly Color Fundo = new Color(.14f, .18f, .20f), Borda = new Color(.10f, .35f, .38f), Aceso = new Color(.07f, .55f, .58f),
        Centro = new Color(.06f, .27f, .29f), CentroSobre = new Color(.06f, .20f, .22f), Miolo = new Color(.21f, .24f, .27f);
    static readonly Vector2 C = new Vector2(R, R);

    readonly ChuvaMenuOpcoes o; readonly ChuvaSimulador sim; readonly Action mudou;
    int nivel = 1, sobre = -1;
    int girando = -1; Vector2 origem, ondeGiro; // controle de girar aberto (-1 = nenhum)
    Vector2 mouse = C;
    struct Fatia { public string nome, tipo; public Texture2D icone; public Action clique; public Func<bool> aceso; }
    readonly List<Fatia> fatias = new List<Fatia>();
    readonly List<VisualElement> pecas = new List<VisualElement>();
    readonly List<ChuvaIcone> setas = new List<ChuvaIcone>();
    readonly VisualElement cores, linhas, itens, porCima;
    readonly Label numero;

    public string Dica { get { return girando >= 0 ? "Mova o mouse em volta para girar. Clique para soltar." : nivel == 0 ? "O menu do avatar. Clique em " + o.Nome(0) + " para entrar." : "Clique como no jogo: a chuva responde no modelo."; } }

    public ChuvaRoda(ChuvaMenuOpcoes opcoes, ChuvaSimulador simulador, Action aoMudar)
    {
        o = opcoes; sim = simulador; mudou = aoMudar;
        AddToClassList("ch-roda");
        style.width = LADO; style.height = LADO;
        Add(cores = Folha(Colorir));
        Add(linhas = Folha(Riscar));
        Add(itens = Folha(null));
        Add(porCima = Folha(PorCima));
        numero = new Label { pickingMode = PickingMode.Ignore };
        numero.AddToClassList("ch-roda-num");
        Add(numero);
        RegisterCallback<PointerMoveEvent>(e => Mover(e.localPosition));
        RegisterCallback<PointerLeaveEvent>(e => { if (girando < 0) Mover(new Vector2(-999, -999)); });
        RegisterCallback<PointerDownEvent>(e =>
        {
            if (e.button != 0) return;
            e.StopPropagation();
            Mover(e.localPosition);
            Clicar();
            if (girando >= 0) this.CapturePointer(e.pointerId); else if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
        });
        RegisterCallback<PointerCaptureOutEvent>(e => { if (girando >= 0) Soltar(); });
        // as setas de "ligado" ficam rodando, como no jogo
        schedule.Execute(() => { foreach (ChuvaIcone x in setas) if (x.visible) x.style.rotate = new Rotate(new Angle(Time.realtimeSinceStartup * 90 % 360, AngleUnit.Degree)); }).Every(33);
        Refazer();
    }

    static VisualElement Folha(Action<MeshGenerationContext> desenho)
    {
        var v = new VisualElement { pickingMode = PickingMode.Ignore };
        v.style.position = Position.Absolute;
        v.style.left = v.style.top = 0; v.style.width = v.style.height = LADO;
        if (desenho != null) v.generateVisualContent += desenho;
        return v;
    }

    // chame quando um nome, um icone ou um controle mudar
    public void Refazer()
    {
        fatias.Clear(); itens.Clear(); pecas.Clear(); setas.Clear();
        girando = -1; sobre = -1;
        fatias.Add(new Fatia { nome = "Voltar", clique = () => Ir(0) });
        if (nivel == 0) fatias.Add(new Fatia { nome = o.Nome(0), icone = o.Icone(0), tipo = "lista", clique = () => Ir(1) });
        else
        {
            fatias.Add(new Fatia { nome = o.Nome(1), icone = o.Icone(1), tipo = "toca", aceso = () => sim.ligada, clique = () => { sim.ligada = !sim.ligada; Acender(); mudou(); } });
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                if (o.ver[i]) fatias.Add(new Fatia { nome = o.Nome(i + 2), icone = o.Icone(i + 2), tipo = "gira", clique = () => Abrir(k) });
            }
        }
        for (int i = 0; i < fatias.Count; i++) Peca(fatias[i], Mathf.PI * 2 * i / fatias.Count);
        Acender();
        Numero();
        Redesenhar();
        mudou();
    }

    void Ir(int n) { nivel = n; Refazer(); }
    void Redesenhar() { cores.MarkDirtyRepaint(); linhas.MarkDirtyRepaint(); porCima.MarkDirtyRepaint(); }
    void Acender() { int k = 0; foreach (Fatia f in fatias) if (f.aceso != null) setas[k++].visible = f.aceso(); }

    void Peca(Fatia f, float a)
    {
        var v = new VisualElement { pickingMode = PickingMode.Ignore };
        v.AddToClassList("ch-fatia");
        var foto = new VisualElement { pickingMode = PickingMode.Ignore };
        foto.AddToClassList("ch-fatia-icone");
        if (f.icone != null) foto.Add(new Image { image = f.icone, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore });
        else foto.Add(new ChuvaIcone("voltar"));
        if (f.aceso != null) { var s = new ChuvaIcone("rodando"); s.AddToClassList("ch-rodando"); foto.Add(s); setas.Add(s); }
        if (f.tipo != null)
        {
            var b = new VisualElement { pickingMode = PickingMode.Ignore };
            b.AddToClassList("ch-tipo");
            b.Add(new ChuvaIcone(f.tipo));
            foto.Add(b);
        }
        v.Add(foto);
        v.Add(new Label(f.nome) { pickingMode = PickingMode.Ignore });
        Vector2 p = C + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * LIMITE;
        v.style.left = p.x - 38; v.style.top = p.y - 27;
        itens.Add(v);
        pecas.Add(v);
    }

    int Achar(Vector2 p)
    {
        Vector2 d = p - C;
        if (girando >= 0 || d.magnitude < DENTRO || d.magnitude > R) return -1;
        return Mathf.RoundToInt(Volta(d) * fatias.Count) % fatias.Count;
    }

    // de 0 a 1, com o zero em cima e no sentido do relogio
    static float Volta(Vector2 d) { return Mathf.Repeat(Mathf.Atan2(d.x, -d.y) / (Mathf.PI * 2), 1); }

    void Mover(Vector2 p)
    {
        mouse = p;
        if (girando >= 0) Girar();
        int s = Achar(p);
        if (s != sobre)
        {
            sobre = s;
            for (int i = 0; i < pecas.Count; i++) pecas[i].EnableInClassList("ch-sobre", i == s);
            cores.MarkDirtyRepaint();
        }
        porCima.MarkDirtyRepaint();
    }

    void Clicar()
    {
        if (girando >= 0) { Soltar(); return; }
        int i = Achar(mouse);
        if (i >= 0) fatias[i].clique();
    }

    void Abrir(int k)
    {
        origem = mouse;
        ondeGiro = C + Vector2.ClampMagnitude(mouse - C, LIMITE);
        girando = k;
        Mover(mouse);
        Numero();
        mudou();
    }

    void Soltar() { girando = -1; Mover(mouse); Numero(); mudou(); }

    void Girar()
    {
        Vector2 d = mouse - origem;
        if (d.magnitude < 14) return;
        float a = Volta(d), v = sim.valor[girando];
        // nao pula de 100% para 0% ao passar pelo topo
        if (Mathf.Abs(a - v) > .5f) a = v > .5f ? 1 : 0;
        if (Mathf.Abs(a - .5f) < .02f) a = .5f; // o meio e o visual ajustado
        sim.valor[girando] = a;
        Numero();
        mudou();
    }

    void Numero()
    {
        numero.style.display = girando >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (girando < 0) return;
        numero.text = Mathf.RoundToInt(sim.valor[girando] * 100) + "%";
        numero.style.left = ondeGiro.x - 21; numero.style.top = ondeGiro.y - 9;
    }

    // ---- desenho ----

    // cada fatia vai de uma cor no centro a outra na beira
    void Colorir(MeshGenerationContext ctx)
    {
        const int P = 24;
        int n = fatias.Count;
        var vs = new Vertex[n * (P + 2)]; var idx = new ushort[n * P * 3];
        for (int i = 0; i < n; i++)
        {
            int b = i * (P + 2);
            Color dentro = i == sobre ? CentroSobre : Centro, fora = i == sobre ? Aceso : Fundo;
            vs[b] = new Vertex { position = new Vector3(C.x, C.y, Vertex.nearZ), tint = dentro };
            for (int k = 0; k <= P; k++)
            {
                float a = (i - .5f + (float)k / P) / n * Mathf.PI * 2;
                vs[b + 1 + k] = new Vertex { position = new Vector3(C.x + Mathf.Sin(a) * (R - 1), C.y - Mathf.Cos(a) * (R - 1), Vertex.nearZ), tint = fora };
                if (k == P) continue;
                int t = (i * P + k) * 3;
                idx[t] = (ushort)b; idx[t + 1] = (ushort)(b + 1 + k); idx[t + 2] = (ushort)(b + 2 + k);
            }
        }
        MeshWriteData w = ctx.Allocate(vs.Length, idx.Length);
        w.SetAllVertices(vs); w.SetAllIndices(idx);
    }

    static void Disco(Painter2D p, Vector2 c, float r, Color cor) { p.fillColor = cor; p.BeginPath(); p.Arc(c, r, 0, 360); p.Fill(); }
    static void Aro(Painter2D p, Vector2 c, float r, float w, Color cor) { p.strokeColor = cor; p.lineWidth = w; p.BeginPath(); p.Arc(c, r, 0, 360); p.ClosePath(); p.Stroke(); }

    void Riscar(MeshGenerationContext ctx)
    {
        Painter2D p = ctx.painter2D;
        p.lineWidth = 2; p.strokeColor = Borda;
        for (int i = 0; i < fatias.Count; i++)
        {
            float a = (i + .5f) / fatias.Count * Mathf.PI * 2;
            p.BeginPath(); p.MoveTo(C); p.LineTo(C + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * (R - 1)); p.Stroke();
        }
        Aro(p, C, R - 1, 2, Borda);
        Disco(p, C, DENTRO, Miolo);
        Aro(p, C, DENTRO, 2, Borda);
    }

    void PorCima(MeshGenerationContext ctx)
    {
        Painter2D p = ctx.painter2D;
        Vector2 cursor;
        if (girando >= 0)
        {
            float v = sim.valor[girando], r = GIRO / 2, meio = GIRO * .325f;
            Vector2 c = ondeGiro;
            Disco(p, c, r, Fundo);
            if (v > .998f) Disco(p, c, r - 2, Aceso);
            else if (v > .002f) { p.fillColor = Aceso; p.BeginPath(); p.MoveTo(c); p.Arc(c, r - 2, -90, v * 360 - 90); p.ClosePath(); p.Fill(); }
            Aro(p, c, r, 2, Borda);
            Disco(p, c, meio, Miolo);
            Aro(p, c, meio, 2, Borda);
            // o losango na beira aponta o valor
            float a = v * Mathf.PI * 2, t = 9 * E * 1.2f * 1.4f;
            var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); var l = new Vector2(-d.y, d.x);
            Vector2 m = c + d * (r + 3);
            p.fillColor = Aceso; p.strokeColor = new Color(.105f, .825f, .87f); p.lineWidth = 2; p.lineJoin = LineJoin.Miter;
            p.BeginPath(); p.MoveTo(m + d * t); p.LineTo(m + l * t); p.LineTo(m - d * t); p.LineTo(m - l * t); p.ClosePath(); p.Fill(); p.Stroke();
            cursor = c + Vector2.ClampMagnitude(mouse - origem, 20 * E * 1.2f);
        }
        else
        {
            Vector2 d = mouse - C;
            cursor = d.magnitude < R ? C + Vector2.ClampMagnitude(d, LIMITE) : C;
        }
        // o analogico: tres circulos
        float k = 25 * E;
        var fraca = new Color(Borda.r, Borda.g, Borda.b, .5f);
        Disco(p, cursor, k, new Color(Fundo.r, Fundo.g, Fundo.b, .7f));
        Aro(p, cursor, k, 2, fraca); Aro(p, cursor, k / 1.5f, 2, fraca); Aro(p, cursor, k / 4, 2, fraca);
    }
}
#endif
