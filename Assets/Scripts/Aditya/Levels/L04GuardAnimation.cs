using UnityEngine;
[RequireComponent(typeof(Animator))]
public sealed class L04GuardAnimation : MonoBehaviour {
 Animator animator; Transform root; Vector3 previous;
 void Start(){ animator=GetComponent<Animator>();animator.applyRootMotion=false;root=GetComponentInParent<L04ArmedPatrol>().transform;previous=root.position;}
 void Update(){ if(Time.deltaTime<=0)return;float speed=(root.position-previous).magnitude/Time.deltaTime;previous=root.position;animator.SetFloat("Speed",speed);animator.SetFloat("MotionSpeed",1);animator.SetBool("Grounded",true);}
 public void OnFootstep(AnimationEvent evt){} // Patrol owns spatial footsteps.
 public void OnLand(AnimationEvent evt){}


void OnAnimatorIK(int layerIndex)
 {
   if(animator==null || root==null || !animator.isHuman)return;
   animator.SetIKPositionWeight(AvatarIKGoal.RightHand,1);
   animator.SetIKPositionWeight(AvatarIKGoal.LeftHand,1);
   animator.SetIKPosition(AvatarIKGoal.RightHand,root.TransformPoint(new Vector3(.24f,1.12f,.25f)));
   animator.SetIKPosition(AvatarIKGoal.LeftHand,root.TransformPoint(new Vector3(.24f,1.12f,.57f)));
   animator.SetLookAtWeight(.5f);
   animator.SetLookAtPosition(root.position+root.forward*8+Vector3.up*1.5f);
 }
}
