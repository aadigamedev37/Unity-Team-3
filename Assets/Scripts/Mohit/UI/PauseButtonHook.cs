using UnityEngine;
using UnityEngine.UI;

namespace Mohit.MetaSystems
{
    // Put this on the pause button. It finds the Pause menu in the current scene, so it works in any level.
    [RequireComponent(typeof(Button))]
    public class PauseButtonHook : MonoBehaviour
    {
        private void Awake()
        {
            GetComponent<Button>().onClick.AddListener(() =>
            {
                var pm = PauseMenuManager.Instance ?? FindAnyObjectByType<PauseMenuManager>(FindObjectsInactive.Include);
                if (pm != null)
                {
                    pm.TogglePause();
                }
                else if (StealMan.Core.GameManager.Instance != null)
                {
                    StealMan.Core.GameManager.Instance.TogglePause();
                }
            });
        }
    }
}