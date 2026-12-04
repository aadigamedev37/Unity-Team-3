using UnityEngine;
namespace StealMan.Environment {
    [RequireComponent(typeof(SectorPowerSwitch))]
    public sealed class StealableSectorBreaker : StealableBase {
        SectorPowerSwitch power;
        void Awake(){power=GetComponent<SectorPowerSwitch>();}
        public override bool CanSteal(){
            var state=FindAnyObjectByType<PlayerShadowStateMachine>();
            return power!=null&&!power.IsPowered&&state!=null&&state.CurrentState==PlayerShadowState.Detached;
        }
        protected override StealableState GetStateAfterSteal(){return StealableState.Ghost;}
        protected override void OnStateChanged(StealableState state){if(state==StealableState.Ghost)power.FlipPowerSwitch();}
    }
}