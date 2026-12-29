// Cria os controles da chuva no menu do VRChat (Expression Menu), usando o VRCFury.
// Nao altera o controller, o menu nem os parametros originais do avatar.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

// como o menu vai ficar no jogo. Nomes e icones: 0 = Chuva (entrada), 1 = Ligar, 2 em diante = os controles
[Serializable]
public class ChuvaMenuOpcoes
{
    public bool[] ver = { true, true, true };
    public bool ligada;
    public string[] nomes = new string[5];
    public Texture2D[] icones = new Texture2D[5];

    public static string Padrao(int i) { return i == 0 ? "Chuva" : i == 1 ? "Ligar" : ChuvaMenuVRChat.Controles[i - 2].nome; }
    public string Nome(int i) { return string.IsNullOrWhiteSpace(nomes[i]) ? Padrao(i) : nomes[i].Trim(); }
    public Texture2D Icone(int i) { return icones[i] != null ? icones[i] : ChuvaMenuVRChat.IconePronto(Padrao(i)); }
}

public static class ChuvaMenuVRChat
{
    public struct Prop { public string nome; public float min, max; }
    public class Controle { public string nome; public Prop[] props; public string Param { get { return "Chuva/" + nome; } } }

    // o meio de cada controle (50%) e sempre o visual ajustado na janela
    public static readonly Controle[] Controles =
    {
        new Controle { nome = "Tamanho", props = new[] { P("_ChuvaTamanho", .3f, 3f) } },
        new Controle { nome = "Quantidade", props = new[] { P("_ChuvaParadas", 0f, 1f), P("_ChuvaEscorrendo", 0f, 1f) } },
        new Controle { nome = "Brilho", props = new[] { P("_ChuvaBrilho", 0f, 3f), P("_ChuvaPelicula", 0f, 3f) } }
    };
    static Prop P(string n, float a, float b) { return new Prop { nome = n, min = a, max = b }; }

    public const string ICONES = "Packages/com.shjmb.chuva-no-corpo/Icones";
    public static Texture2D IconePronto(string nome) { return AssetDatabase.LoadAssetAtPath<Texture2D>(ICONES + "/Icone_" + nome + ".png"); }

    // o VRChat recusa o envio se um icone passar de 256 pixels ou nao for comprimido: nesse caso, usa uma copia ajustada
    public static Texture2D PrepararIcone(Texture2D t)
    {
        if (t == null) return null;
        if (t.width <= 256 && t.height <= 256 && EditorUtility.IsPersistent(t) && UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(t.graphicsFormat)) return t;
        float k = Mathf.Min(1, 256f / Mathf.Max(t.width, t.height));
        int w = Mathf.Max(4, Mathf.RoundToInt(t.width * k / 4) * 4), h = Mathf.Max(4, Mathf.RoundToInt(t.height * k / 4) * 4);
        RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), antes = RenderTexture.active;
        var x = new Texture2D(w, h, TextureFormat.RGBA32, false);
        byte[] png;
        try { Graphics.Blit(t, rt); RenderTexture.active = rt; x.ReadPixels(new Rect(0, 0, w, h), 0, 0); png = x.EncodeToPNG(); }
        finally { RenderTexture.active = antes; RenderTexture.ReleaseTemporary(rt); UnityEngine.Object.DestroyImmediate(x); }
        string pasta = PASTA + "/Icones";
        Directory.CreateDirectory(pasta);
        AssetDatabase.Refresh();
        string p = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + string.Join("_", t.name.Split(Path.GetInvalidFileNameChars())) + ".png");
        File.WriteAllBytes(p, png);
        AssetDatabase.ImportAsset(p);
        var imp = (TextureImporter)AssetImporter.GetAtPath(p);
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.maxTextureSize = 256;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }

    static string Pasta(VRCAvatarDescriptor av) { return PASTA + "/Menu " + string.Join("_", av.name.Split(Path.GetInvalidFileNameChars())); }

    // le o menu que ja existe, para a janela abrir com as escolhas anteriores
    public static ChuvaMenuOpcoes Ler(VRCAvatarDescriptor av)
    {
        var o = new ChuvaMenuOpcoes();
        if (!Existe(av)) return o;
        var menu = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(Pasta(av) + "/Chuva Menu.asset");
        var sub = AssetDatabase.LoadAssetAtPath<VRCExpressionsMenu>(Pasta(av) + "/Chuva Submenu.asset");
        var prm = AssetDatabase.LoadAssetAtPath<VRCExpressionParameters>(Pasta(av) + "/Chuva Parametros.asset");
        if (menu == null || sub == null || menu.controls.Count == 0) return o;
        Action<int, VRCExpressionsMenu.Control> ler = (i, c) => { o.nomes[i] = c.name == ChuvaMenuOpcoes.Padrao(i) ? null : c.name; o.icones[i] = c.icon == IconePronto(ChuvaMenuOpcoes.Padrao(i)) ? null : c.icon; };
        ler(0, menu.controls[0]);
        for (int i = 0; i < 3; i++) o.ver[i] = false;
        foreach (VRCExpressionsMenu.Control c in sub.controls)
        {
            if (c.type == VRCExpressionsMenu.Control.ControlType.Toggle) { ler(1, c); continue; }
            int k = Array.FindIndex(Controles, x => c.subParameters != null && c.subParameters.Length > 0 && c.subParameters[0].name == x.Param);
            if (k >= 0) { o.ver[k] = true; ler(k + 2, c); }
        }
        VRCExpressionParameters.Parameter lig = prm != null ? prm.parameters.FirstOrDefault(x => x.name == "Chuva/Ligada") : null;
        o.ligada = lig != null && lig.defaultValue > .5f;
        return o;
    }

    const string PASTA = "Assets/ChuvaNoCorpo/Gerado";
    const string SHADER = "Joseph/Chuva no Corpo";
    const string OBJETO = "Chuva Menu";

    public static string Criar(VRCAvatarDescriptor av, ChuvaMenuOpcoes o)
    {
        bool ligada = o.ligada;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new Exception("Saia do modo Play primeiro. O que e criado durante o Play se perde.");

        // todas as malhas deste avatar que tem o material da chuva
        var malhas = new List<KeyValuePair<string, Material>>();
        foreach (SkinnedMeshRenderer r in av.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Material m = MaterialDaChuva(av, r);
            if (m == null) continue;
            malhas.Add(new KeyValuePair<string, Material>(AnimationUtility.CalculateTransformPath(r.transform, av.transform), m));
        }
        if (malhas.Count == 0) throw new Exception("Nenhuma malha de '" + av.name + "' tem a chuva. Clique antes em Aplicar chuva.");

        Type api = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("com.vrcfury.api.FuryComponents", false)).FirstOrDefault(t => t != null);
        if (api == null) throw new Exception("Nao achei o VRCFury neste projeto. Instale ou atualize pelo ALCOM.");

        // antes de refazer a pasta, que pode conter icones em uso
        var icones = new Texture2D[5];
        for (int i = 0; i < 5; i++)
        {
            icones[i] = PrepararIcone(o.Icone(i));
            if (o.icones[i] != null) o.icones[i] = icones[i]; // da proxima vez a copia ja serve
        }

        string pasta = Pasta(av);
        Directory.CreateDirectory(PASTA);
        AssetDatabase.Refresh();
        if (AssetDatabase.IsValidFolder(pasta)) AssetDatabase.DeleteAsset(pasta);
        AssetDatabase.CreateFolder(PASTA, Path.GetFileName(pasta));

        AnimationClip seco = Clipe(pasta, "Seco", malhas, new[] { P("_ChuvaForca", 0f, 0f) }, 0f);
        AnimationClip molhado = Clipe(pasta, "Molhado", malhas, new[] { P("_ChuvaForca", 1f, 1f) }, 1f);

        // controller
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(pasta + "/Chuva FX.controller");
        c.AddParameter(new AnimatorControllerParameter { name = "Chuva/Ligada", type = AnimatorControllerParameterType.Bool, defaultBool = ligada });
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        AnimatorState off = sm.AddState("Seco"), on = sm.AddState("Molhado");
        off.motion = seco; on.motion = molhado;
        sm.defaultState = ligada ? on : off;
        Transicao(off, on, AnimatorConditionMode.If);
        Transicao(on, off, AnimatorConditionMode.IfNot);
        for (int i = 0; i < Controles.Length; i++)
            if (o.ver[i]) Radial(c, Controles[i].Param, Clipe(pasta, Controles[i].nome, malhas, Controles[i].props, null));
        AnimatorControllerLayer[] camadas = c.layers;
        for (int i = 0; i < camadas.Length; i++) camadas[i].defaultWeight = 1f;
        c.layers = camadas;
        EditorUtility.SetDirty(c);

        // parametros: 1 bit para ligar e 8 para cada controle
        var lp = new List<VRCExpressionParameters.Parameter> { Param("Chuva/Ligada", VRCExpressionParameters.ValueType.Bool, ligada ? 1f : 0f) };
        for (int i = 0; i < Controles.Length; i++)
            if (o.ver[i]) lp.Add(Param(Controles[i].Param, VRCExpressionParameters.ValueType.Float, .5f));
        var prm = ScriptableObject.CreateInstance<VRCExpressionParameters>();
        prm.parameters = lp.ToArray();
        AssetDatabase.CreateAsset(prm, pasta + "/Chuva Parametros.asset");

        // menu
        var sub = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        sub.controls = new List<VRCExpressionsMenu.Control>
        {
            new VRCExpressionsMenu.Control {
                name = o.Nome(1), icon = icones[1], type = VRCExpressionsMenu.Control.ControlType.Toggle, value = 1f,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "Chuva/Ligada" } }
        };
        for (int i = 0; i < Controles.Length; i++)
            if (o.ver[i]) sub.controls.Add(Radial(o.Nome(i + 2), icones[i + 2], Controles[i].Param));
        AssetDatabase.CreateAsset(sub, pasta + "/Chuva Submenu.asset");
        var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        menu.controls = new List<VRCExpressionsMenu.Control>
        {
            new VRCExpressionsMenu.Control { name = o.Nome(0), icon = icones[0], type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = sub }
        };
        AssetDatabase.CreateAsset(menu, pasta + "/Chuva Menu.asset");
        AssetDatabase.SaveAssets();

        // objeto com o componente do VRCFury (Full Controller). Ate a 1.0.x ele ficava direto no avatar
        Transform pai = ChuvaNoCorpoEditor.Objeto(av).transform;
        foreach (Transform velho in new[] { av.transform.Find(OBJETO), pai.Find(OBJETO) })
            if (velho != null) Undo.DestroyObjectImmediate(velho.gameObject);
        var go = new GameObject(OBJETO);
        go.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar menu da chuva");
        object fc = api.GetMethod("CreateFullController").Invoke(null, new object[] { go });
        Type tf = fc.GetType();
        tf.GetMethod("AddController").Invoke(fc, new object[] { c, VRCAvatarDescriptor.AnimLayerType.FX });
        tf.GetMethod("AddMenu").Invoke(fc, new object[] { menu, "" });
        tf.GetMethod("AddParams").Invoke(fc, new object[] { prm });
        foreach (Component k in go.GetComponents<Component>()) EditorUtility.SetDirty(k);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        return "Menu '" + o.Nome(0) + "' criado em '" + av.name + "' (" + malhas.Count + " malha(s)).\n\nSalve a cena (Ctrl+S), de Play e abra o Gesture Manager. A chuva comeca " + (ligada ? "LIGADA." : "DESLIGADA.");
    }

    // o material da chuva desta malha, ou null. Vale tambem para malhas trocadas pela versao 1.0.x
    static Material MaterialDaChuva(VRCAvatarDescriptor av, SkinnedMeshRenderer r)
    {
        ChuvaNoCorpo c = av.GetComponentsInChildren<ChuvaNoCorpo>(true).FirstOrDefault(x => x.malha == r && x.material != null);
        if (c != null) return c.material;
        return r.sharedMaterials.FirstOrDefault(x => x != null && x.shader != null && x.shader.name == SHADER);
    }

    public static bool Existe(VRCAvatarDescriptor av)
    {
        return av.transform.Find(ChuvaNoCorpoEditor.OBJETO + "/" + OBJETO) != null || av.transform.Find(OBJETO) != null;
    }

    static AnimationClip Clipe(string pasta, string nome, List<KeyValuePair<string, Material>> malhas, Prop[] props, float? fixo)
    {
        var clip = new AnimationClip { name = nome, frameRate = 60 };
        foreach (KeyValuePair<string, Material> malha in malhas)
            foreach (Prop p in props)
            {
                var curva = new AnimationCurve(new Keyframe(0f, p.min), new Keyframe(.5f, fixo ?? malha.Value.GetFloat(p.nome)), new Keyframe(1f, p.max));
                for (int i = 0; i < 3; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curva, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curva, i, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(malha.Key, typeof(SkinnedMeshRenderer), "material." + p.nome), curva);
            }
        AssetDatabase.CreateAsset(clip, pasta + "/" + nome + ".anim");
        return clip;
    }

    static void Transicao(AnimatorState de, AnimatorState para, AnimatorConditionMode modo)
    {
        AnimatorStateTransition t = de.AddTransition(para);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = .8f; // molha e seca aos poucos
        t.AddCondition(modo, 0f, "Chuva/Ligada");
    }

    static void Radial(AnimatorController c, string param, AnimationClip clip)
    {
        c.AddParameter(new AnimatorControllerParameter { name = param, type = AnimatorControllerParameterType.Float, defaultFloat = .5f });
        c.AddLayer(param.Replace("/", " "));
        AnimatorState s = c.layers[c.layers.Length - 1].stateMachine.AddState(clip.name);
        s.motion = clip;
        s.timeParameterActive = true;
        s.timeParameter = param;
    }

    static VRCExpressionParameters.Parameter Param(string nome, VRCExpressionParameters.ValueType tipo, float padrao)
    {
        return new VRCExpressionParameters.Parameter { name = nome, valueType = tipo, defaultValue = padrao, saved = true, networkSynced = true };
    }

    static VRCExpressionsMenu.Control Radial(string nome, Texture2D icone, string param)
    {
        return new VRCExpressionsMenu.Control
        {
            name = nome,
            icon = icone,
            type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
            subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = param } }
        };
    }
}
#endif
