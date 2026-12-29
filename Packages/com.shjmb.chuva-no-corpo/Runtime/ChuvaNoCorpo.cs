// Guarda onde a chuva vai. O avatar na cena nao muda: a malha so e trocada na copia
// que o VRChat usa no Play e no upload (veja Editor/ChuvaBuild.cs).
using UnityEngine;

[AddComponentMenu("sh-jmb/Chuva no Corpo")]
public class ChuvaNoCorpo : MonoBehaviour, VRC.SDKBase.IEditorOnly
{
    public SkinnedMeshRenderer malha;
    public int[] partes = new int[0]; // numeros dos materiais que molham
    public int[] tipos = new int[0]; // um para cada parte: 0 pele, 1 cabelo, 2 roupa. Vazio = pelo nome
    public Material material;
}
