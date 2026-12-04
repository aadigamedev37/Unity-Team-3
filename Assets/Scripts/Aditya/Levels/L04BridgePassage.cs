using UnityEngine;
// Imported entrance panels belong to the bridge mechanism, not permanent walls.
public sealed class L04BridgePassage : MonoBehaviour
{
 public StealableDrawbridge bridge;
 public GameObject[] entrancePanels;
 public AudioSource mechanismAudio;
 private bool opened;
 void Update() {
   bool ready=bridge!=null && bridge.IsBridgeReady;
   if(ready==opened)return;
   opened=ready;
   foreach(var panel in entrancePanels) if(panel!=null) panel.SetActive(!ready);
   if(ready && mechanismAudio!=null)mechanismAudio.Play();
 }
}
