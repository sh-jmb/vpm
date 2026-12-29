#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

// icones de linha, numa grade de 24. "M x y" comeca, "L x y" risca, "C 6 numeros" curva, "O x y r" circulo
public class ChuvaIcone : VisualElement
{
    static readonly Dictionary<string, string> D = new Dictionary<string, string>
    {
        { "gota", "M 12 3 C 12 3 18 9.5 18 14 C 18 17.3 15.3 20 12 20 C 8.7 20 6 17.3 6 14 C 6 9.5 12 3 12 3" },
        { "corpo", "O 12 4.5 2.2 M 4.5 9 L 12 10 L 19.5 9 M 12 10 L 12 15 L 8.5 21 M 12 15 L 15.5 21" },
        { "seta", "M 6 9 L 12 15 L 18 9" },
        { "voltar", "M 10 4 L 3.5 10 L 10 16 L 10 12.5 C 15 12.3 18.5 14.8 20 20 C 21 12.5 17 7.7 10 7.5 L 10 4" },
        { "lista", "O 5 6 1 M 9.5 6 L 20 6 O 5 12 1 M 9.5 12 L 20 12 O 5 18 1 M 9.5 18 L 20 18" },
        { "gira", "M 19.5 13.5 C 18.8 17.4 15.6 20 12 20 C 7.6 20 4 16.4 4 12 C 4 7.6 7.6 4 12 4 C 14.6 4 16.8 5.1 18.4 7 M 19.5 3 L 19.2 8 L 14.2 7.6" },
        { "rodando", "M 2.5 11 C 3 6 7 2.5 12 2.5 C 15 2.5 17.6 3.8 19.4 6 M 20.2 2 L 19.8 6.6 L 15.2 6.2 M 21.5 13 C 21 18 17 21.5 12 21.5 C 9 21.5 6.4 20.2 4.6 18 M 3.8 22 L 4.2 17.4 L 8.8 17.8" },
        { "sol", "O 12 12 4 M 12 2.5 L 12 5 M 12 19 L 12 21.5 M 2.5 12 L 5 12 M 19 12 L 21.5 12 M 5.3 5.3 L 7 7 M 17 17 L 18.7 18.7 M 18.7 5.3 L 17 7 M 7 17 L 5.3 18.7" },
        { "lua", "M 20 14.5 C 15 17 8.5 13 9.5 4 C 5.5 5.5 3.5 9 4 13 C 4.6 17.4 8.2 20.5 12.5 20.3 C 16 20.1 18.8 17.8 20 14.5" },
        { "direita", "M 9 6 L 15 12 L 9 18" },
        { "mais", "M 12 5 L 12 19 M 5 12 L 19 12" },
        { "ok", "M 5 12.5 L 9.5 17 L 19 7.5" },
        { "pausa", "M 9 6 L 9 18 M 15 6 L 15 18" },
        { "toca", "M 8 5 L 18 12 L 8 19 L 8 5" },
        { "volta", "M 8 5 L 4 9 L 8 13 M 4 9 L 14 9 C 16.8 9 19 11.2 19 14 C 19 16.8 16.8 19 14 19 L 11 19" },
        { "lixo", "M 4 7 L 20 7 M 9 7 L 9 4 L 15 4 L 15 7 M 6 7 L 7 20 L 17 20 L 18 7" },
        { "jogo", "M 8 7 L 16 7 C 19 7 21.5 9.5 21.5 12.5 C 21.5 15.5 19 18 16 18 L 8 18 C 5 18 2.5 15.5 2.5 12.5 C 2.5 9.5 5 7 8 7 M 7.5 10.8 L 7.5 14.2 M 5.8 12.5 L 9.2 12.5 O 16.5 12.5 .8" },
        { "liga", "M 12 3 L 12 11 M 6.5 6.5 C 3.4 9.6 3.4 14.7 6.5 17.8 C 9.5 20.9 14.5 20.9 17.5 17.8 C 20.6 14.7 20.6 9.6 17.5 6.5" },
        { "tam", "M 4 20 L 20 4 M 13 4 L 20 4 L 20 11 M 11 20 L 4 20 L 4 13" },
        { "brilho", "M 12 4 L 13.5 10.5 L 20 12 L 13.5 13.5 L 12 20 L 10.5 13.5 L 4 12 L 10.5 10.5 L 12 4" }
    };
    string nome;
    public ChuvaIcone(string n) { nome = n; AddToClassList("ch-icone"); pickingMode = PickingMode.Ignore; generateVisualContent += Desenhar; }
    public string Nome { set { if (nome == value) return; nome = value; MarkDirtyRepaint(); } }

    void Desenhar(MeshGenerationContext c)
    {
        string d;
        float s = Mathf.Min(contentRect.width, contentRect.height) / 24f;
        if (s <= 0 || float.IsNaN(s) || !D.TryGetValue(nome, out d)) return;
        Painter2D p = c.painter2D;
        p.strokeColor = resolvedStyle.color; p.lineWidth = 1.8f * s; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
        string[] t = d.Split(' ');
        int i = 0; bool aberto = false;
        System.Func<float> n = () => float.Parse(t[i++], CultureInfo.InvariantCulture) * s;
        System.Func<Vector2> v = () => { float x = n(); return new Vector2(x, n()); };
        while (i < t.Length)
        {
            string op = t[i++];
            if (op == "M" || op == "O") { if (aberto) p.Stroke(); p.BeginPath(); aberto = true; }
            if (op == "M") p.MoveTo(v());
            else if (op == "L") p.LineTo(v());
            else if (op == "C") { Vector2 a = v(), b = v(), e = v(); p.BezierCurveTo(a, b, e); }
            else if (op == "O") { Vector2 o = v(); p.Arc(o, n(), 0, 360); }
        }
        if (aberto) p.Stroke();
    }
}
#endif
