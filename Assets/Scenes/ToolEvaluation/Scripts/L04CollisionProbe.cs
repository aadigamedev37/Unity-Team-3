using UnityEngine;
public sealed class L04CollisionProbe : MonoBehaviour {
 public string Contacts="";
 void OnControllerColliderHit(ControllerColliderHit hit) {
   string item=hit.collider.name+" normal="+hit.normal+" point="+hit.point+";";
   if(!Contacts.Contains(item) && Contacts.Length<4000) Contacts+=item;
 }
}
