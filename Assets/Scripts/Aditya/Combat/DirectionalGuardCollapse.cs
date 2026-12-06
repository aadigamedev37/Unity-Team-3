using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
namespace StealMan.Combat
{
    /// <summary>Small, death-only humanoid ragdoll. No physics cost on live guards.</summary>
    public sealed class DirectionalGuardCollapse : MonoBehaviour
    {
        readonly List<Rigidbody> bodies=new List<Rigidbody>();
        readonly List<Collider> shapes=new List<Collider>();
        readonly List<CharacterJoint> joints=new List<CharacterJoint>();
        readonly List<Transform> bones=new List<Transform>();
        readonly List<Vector3> positions=new List<Vector3>();
        readonly List<Quaternion> rotations=new List<Quaternion>();
        Animator animator;
        bool collapsed;
        public void Fall(Vector3 direction)
        {
            if(collapsed)return;collapsed=true;
            animator=GetComponentInChildren<Animator>();
            var agent=GetComponent<NavMeshAgent>();if(agent!=null)agent.enabled=false;
            foreach(var col in GetComponentsInChildren<Collider>()) col.enabled=false;
            if(animator==null||!animator.isHuman){StartCoroutine(Fallback(direction));return;}
            animator.enabled=false;
            HumanBodyBones[] ids={HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg};
            foreach(var id in ids){
                var bone=animator.GetBoneTransform(id);if(bone==null)continue;
                bones.Add(bone);positions.Add(bone.localPosition);rotations.Add(bone.localRotation);
                var rb=bone.gameObject.AddComponent<Rigidbody>();rb.mass=id==HumanBodyBones.Hips?8:2;
                rb.interpolation=RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                rb.linearDamping=.15f;rb.angularDamping=.7f;rb.maxAngularVelocity=12;
                bodies.Add(rb);
                var col=bone.gameObject.AddComponent<SphereCollider>();
                col.radius=id==HumanBodyBones.Hips?.17f:id==HumanBodyBones.Spine?.19f:id==HumanBodyBones.Head?.12f:.09f;
                shapes.Add(col);
            }
            for(int i=1;i<bodies.Count;i++){
                Transform parent=bodies[i].transform.parent; Rigidbody connected=null;
                while(parent!=null&&connected==null){connected=parent.GetComponent<Rigidbody>();parent=parent.parent;}
                if(connected==null)connected=bodies[0];
                var joint=bodies[i].gameObject.AddComponent<CharacterJoint>();joint.connectedBody=connected;
                joint.enableProjection=true;joint.enableCollision=false;
                joint.lowTwistLimit=new SoftJointLimit{limit=-25};joint.highTwistLimit=new SoftJointLimit{limit=25};
                joint.swing1Limit=new SoftJointLimit{limit=40};joint.swing2Limit=new SoftJointLimit{limit=30};
                joints.Add(joint);
            }
            for(int i=0;i<shapes.Count;i++)for(int j=i+1;j<shapes.Count;j++)Physics.IgnoreCollision(shapes[i],shapes[j]);
            Vector3 push=direction.sqrMagnitude>.001f?direction.normalized:-transform.forward;
            foreach(var rb in bodies)rb.linearVelocity=push*2.5f+Vector3.up*.4f;
            if(bodies.Count>1)bodies[1].AddTorque(Vector3.Cross(Vector3.up,push)*7,ForceMode.Impulse);
            StartCoroutine(Settle());
        }
        IEnumerator Settle(){
            yield return new WaitForSeconds(4);
            foreach(var rb in bodies)if(rb!=null){rb.linearVelocity=Vector3.zero;rb.angularVelocity=Vector3.zero;rb.isKinematic=true;}
            // Corpses must never become new corridor blockers.
            foreach(var col in shapes)if(col!=null)col.enabled=false;
        }
        IEnumerator Fallback(Vector3 direction){
            Quaternion start=transform.rotation;
            Vector3 axis=Vector3.Cross(Vector3.up,direction.normalized);
            if(axis.sqrMagnitude<.01f)axis=transform.right;
            float t=0;while(t<1){t+=Time.deltaTime/0.65f;transform.rotation=Quaternion.AngleAxis(85*Mathf.Clamp01(t*t),axis)*start;yield return null;}
        }
        public void ResetPose(){
            StopAllCoroutines();
            foreach(var j in joints)if(j!=null)Destroy(j);
            foreach(var c in shapes)if(c!=null){c.enabled=false;Destroy(c);}
            foreach(var rb in bodies)if(rb!=null){rb.isKinematic=true;Destroy(rb);}
            for(int i=0;i<bones.Count;i++)if(bones[i]!=null){bones[i].localPosition=positions[i];bones[i].localRotation=rotations[i];}
            joints.Clear();shapes.Clear();bodies.Clear();bones.Clear();positions.Clear();rotations.Clear();
            if(animator!=null){animator.enabled=true;animator.speed=1;}
            collapsed=false;
        }
    }
}