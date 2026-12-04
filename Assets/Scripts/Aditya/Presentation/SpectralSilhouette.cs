using UnityEngine;
public sealed class SpectralSilhouette : MonoBehaviour
{
    Renderer[] renderers;
    Material[][] originals;
    Material rim;
    void Start(){
        var shader=Resources.Load<Shader>("SpectralRim");if(shader==null)return;
        rim=new Material(shader);
        renderers=GetComponentsInChildren<SkinnedMeshRenderer>(true);
        originals=new Material[renderers.Length][];
        for(int i=0;i<renderers.Length;i++){
            originals[i]=renderers[i].sharedMaterials;
            var mats=new Material[originals[i].Length];for(int j=0;j<mats.Length;j++)mats[j]=rim;
            renderers[i].sharedMaterials=mats;
        }
    }
    void OnDestroy(){
        if(renderers!=null)for(int i=0;i<renderers.Length;i++)if(renderers[i]!=null)renderers[i].sharedMaterials=originals[i];
        if(rim!=null)Destroy(rim);
    }
}