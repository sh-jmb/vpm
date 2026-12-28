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

public static class ChuvaMenuVRChat
{
    const string PASTA = "Assets/ChuvaNoCorpo/Gerado";
    const string SHADER = "Joseph/Chuva no Corpo";
    const string OBJETO = "Chuva Menu";

    [MenuItem("Tools/Chuva no Corpo - Criar menu do jogo")]
    public static void Criar()
    {
        try
        {
            string msg = Fazer();
            EditorUtility.DisplayDialog("Chuva no Corpo", msg, "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Chuva no Corpo", e.Message, "OK");
        }
    }

    static string Fazer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new Exception("Saia do modo Play primeiro. O que e criado durante o Play se perde.");
        VRCAvatarDescriptor av = AcharAvatar();

        // todas as malhas deste avatar que tem o material da chuva
        var malhas = new List<string>();
        Material mat = null;
        foreach (SkinnedMeshRenderer r in av.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Material m = r.sharedMaterials.FirstOrDefault(x => x != null && x.shader != null && x.shader.name == SHADER);
            if (m == null) continue;
            if (mat == null) mat = m;
            malhas.Add(AnimationUtility.CalculateTransformPath(r.transform, av.transform));
        }
        if (mat == null) throw new Exception("Nenhuma malha de '" + av.name + "' tem a chuva. Use antes Tools > Chuva no Corpo > Aplicar chuva.");

        Type api = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("com.vrcfury.api.FuryComponents", false)).FirstOrDefault(t => t != null);
        if (api == null) throw new Exception("Nao achei o VRCFury neste projeto. Instale ou atualize pelo ALCOM.");

        string nome = string.Join("_", av.name.Split(Path.GetInvalidFileNameChars()));
        string pasta = PASTA + "/Menu " + nome;
        Directory.CreateDirectory(PASTA);
        AssetDatabase.Refresh();
        if (AssetDatabase.IsValidFolder(pasta)) AssetDatabase.DeleteAsset(pasta);
        AssetDatabase.CreateFolder(PASTA, "Menu " + nome);

        // animacoes: o meio do controle (50%) e sempre o visual atual do material
        AnimationClip seco = Clipe(pasta, "Seco", malhas, new Dictionary<string, float[]> { { "_ChuvaForca", new[] { 0f, 0f, 0f } } });
        AnimationClip molhado = Clipe(pasta, "Molhado", malhas, new Dictionary<string, float[]> { { "_ChuvaForca", new[] { 1f, 1f, 1f } } });
        AnimationClip tamanho = Clipe(pasta, "Tamanho", malhas, new Dictionary<string, float[]> {
            { "_ChuvaTamanho", new[] { 0.3f, mat.GetFloat("_ChuvaTamanho"), 3f } } });
        AnimationClip quantidade = Clipe(pasta, "Quantidade", malhas, new Dictionary<string, float[]> {
            { "_ChuvaParadas", new[] { 0f, mat.GetFloat("_ChuvaParadas"), 1f } },
            { "_ChuvaEscorrendo", new[] { 0f, mat.GetFloat("_ChuvaEscorrendo"), 1f } } });
        AnimationClip brilho = Clipe(pasta, "Brilho", malhas, new Dictionary<string, float[]> {
            { "_ChuvaBrilho", new[] { 0f, mat.GetFloat("_ChuvaBrilho"), 3f } },
            { "_ChuvaPelicula", new[] { 0f, mat.GetFloat("_ChuvaPelicula"), 3f } } });

        // controller
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(pasta + "/Chuva FX.controller");
        c.AddParameter(new AnimatorControllerParameter { name = "Chuva/Ligada", type = AnimatorControllerParameterType.Bool, defaultBool = false });
        AnimatorStateMachine sm = c.layers[0].stateMachine;
        AnimatorState off = sm.AddState("Seco"), on = sm.AddState("Molhado");
        off.motion = seco; on.motion = molhado;
        sm.defaultState = off;
        Transicao(off, on, AnimatorConditionMode.If);
        Transicao(on, off, AnimatorConditionMode.IfNot);
        Radial(c, "Chuva/Tamanho", tamanho);
        Radial(c, "Chuva/Quantidade", quantidade);
        Radial(c, "Chuva/Brilho", brilho);
        AnimatorControllerLayer[] camadas = c.layers;
        for (int i = 0; i < camadas.Length; i++) camadas[i].defaultWeight = 1f;
        c.layers = camadas;
        EditorUtility.SetDirty(c);

        // parametros (25 bits sincronizados)
        var prm = ScriptableObject.CreateInstance<VRCExpressionParameters>();
        prm.parameters = new[]
        {
            Param("Chuva/Ligada", VRCExpressionParameters.ValueType.Bool, 0f),
            Param("Chuva/Tamanho", VRCExpressionParameters.ValueType.Float, .5f),
            Param("Chuva/Quantidade", VRCExpressionParameters.ValueType.Float, .5f),
            Param("Chuva/Brilho", VRCExpressionParameters.ValueType.Float, .5f)
        };
        AssetDatabase.CreateAsset(prm, pasta + "/Chuva Parametros.asset");

        // menu
        var sub = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        sub.controls = new List<VRCExpressionsMenu.Control>
        {
            new VRCExpressionsMenu.Control {
                name = "Ligar", type = VRCExpressionsMenu.Control.ControlType.Toggle, value = 1f,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "Chuva/Ligada" } },
            Controle("Tamanho", "Chuva/Tamanho"),
            Controle("Quantidade", "Chuva/Quantidade"),
            Controle("Brilho", "Chuva/Brilho")
        };
        AssetDatabase.CreateAsset(sub, pasta + "/Chuva Submenu.asset");
        var menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
        menu.controls = new List<VRCExpressionsMenu.Control>
        {
            new VRCExpressionsMenu.Control { name = "Chuva", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = sub }
        };
        AssetDatabase.CreateAsset(menu, pasta + "/Chuva Menu.asset");
        AssetDatabase.SaveAssets();

        // objeto com o componente do VRCFury (Full Controller)
        Transform velho = av.transform.Find(OBJETO);
        if (velho != null) Undo.DestroyObjectImmediate(velho.gameObject);
        var go = new GameObject(OBJETO);
        go.transform.SetParent(av.transform, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar menu da chuva");
        object fc = api.GetMethod("CreateFullController").Invoke(null, new object[] { go });
        Type tf = fc.GetType();
        tf.GetMethod("AddController").Invoke(fc, new object[] { c, VRCAvatarDescriptor.AnimLayerType.FX });
        tf.GetMethod("AddMenu").Invoke(fc, new object[] { menu, "" });
        tf.GetMethod("AddParams").Invoke(fc, new object[] { prm });
        foreach (Component k in go.GetComponents<Component>()) EditorUtility.SetDirty(k);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        return "Menu 'Chuva' criado em '" + av.name + "' (" + malhas.Count + " malha(s)).\n\nSalve a cena (Ctrl+S), de Play e abra o Gesture Manager. A chuva comeca DESLIGADA.";
    }

    static VRCAvatarDescriptor AcharAvatar()
    {
        if (Selection.activeGameObject != null)
        {
            var a = Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>(true);
            if (a != null) return a;
        }
        // sem selecao: serve se so um avatar da cena tiver a chuva
        VRCAvatarDescriptor[] com = UnityEngine.Object.FindObjectsOfType<VRCAvatarDescriptor>(true)
            .Where(a => a.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Any(r => r.sharedMaterials.Any(m => m != null && m.shader != null && m.shader.name == SHADER))).ToArray();
        if (com.Length == 1) return com[0];
        throw new Exception("Selecione o avatar na Hierarchy e tente de novo.");
    }

    static AnimationClip Clipe(string pasta, string nome, List<string> malhas, Dictionary<string, float[]> props)
    {
        var clip = new AnimationClip { name = nome, frameRate = 60 };
        foreach (string caminho in malhas)
            foreach (KeyValuePair<string, float[]> p in props)
            {
                var curva = new AnimationCurve(new Keyframe(0f, p.Value[0]), new Keyframe(.5f, p.Value[1]), new Keyframe(1f, p.Value[2]));
                for (int i = 0; i < 3; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curva, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curva, i, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(caminho, typeof(SkinnedMeshRenderer), "material." + p.Key), curva);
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

    static VRCExpressionsMenu.Control Controle(string nome, string param)
    {
        return new VRCExpressionsMenu.Control
        {
            name = nome,
            type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
            subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = param } }
        };
    }
}
#endif
