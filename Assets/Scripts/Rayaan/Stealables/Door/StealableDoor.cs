using UnityEngine;

public class StealableDoor : StealableBase
{
    [Header("Door References")]
    [SerializeField] private Collider doorCollider;
    [SerializeField] private MeshRenderer doorRenderer;

    [Header("Ghost Visuals")]
    [SerializeField] private Color ghostColor = new Color(0.3f, 0.7f, 1f, 0.35f);

    private Color originalColor;
    private bool hasOriginalColor = false;
    private int colorPropId = -1;

    private void Awake()
    {
        ResolveReferences();
        CacheOriginalColor();
        ApplyCurrentState();
    }

    private void OnValidate()
    {
        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (doorCollider == null)
        {
            // Look for non-trigger collider on self first, then in children
            foreach (var col in GetComponents<Collider>())
            {
                if (!col.isTrigger)
                {
                    doorCollider = col;
                    break;
                }
            }

            if (doorCollider == null)
            {
                foreach (var col in GetComponentsInChildren<Collider>(true))
                {
                    if (!col.isTrigger)
                    {
                        doorCollider = col;
                        break;
                    }
                }
            }
        }

        if (doorRenderer == null)
        {
            doorRenderer = GetComponent<MeshRenderer>() ?? GetComponentInChildren<MeshRenderer>(true);
        }
    }

    private void CacheOriginalColor()
    {
        if (doorRenderer != null && doorRenderer.material != null)
        {
            var mat = doorRenderer.material;
            if (mat.HasProperty("_BaseColor"))
            {
                colorPropId = Shader.PropertyToID("_BaseColor");
            }
            else if (mat.HasProperty("_Color"))
            {
                colorPropId = Shader.PropertyToID("_Color");
            }
            else if (mat.HasProperty("SelectionColor"))
            {
                colorPropId = Shader.PropertyToID("SelectionColor");
            }

            if (colorPropId != -1)
            {
                originalColor = mat.GetColor(colorPropId);
                hasOriginalColor = true;
            }
        }
    }

    protected override StealableState GetStateAfterSteal()
    {
        return StealableState.Ghost;
    }

    protected override void OnStateChanged(StealableState newState)
    {
        ApplyCurrentState();
        Debug.Log($"[StealableDoor] '{gameObject.name}' State Changed To: {newState}");
    }

    private void ApplyCurrentState()
    {
        if (doorCollider == null)
        {
            ResolveReferences();
        }

        // Toggle primary blocking collider
        if (doorCollider != null)
        {
            doorCollider.enabled = !IsGhost;
        }

        // Also ensure all other non-trigger colliders in hierarchy match ghost state
        var allCols = GetComponentsInChildren<Collider>(true);
        foreach (var col in allCols)
        {
            if (!col.isTrigger)
            {
                col.enabled = !IsGhost;
            }
        }

        if (doorRenderer != null)
        {
            // When Ghost, disable cast shadow (shadow was stolen) and tint transparently
            doorRenderer.shadowCastingMode = IsGhost 
                ? UnityEngine.Rendering.ShadowCastingMode.Off 
                : UnityEngine.Rendering.ShadowCastingMode.On;

            if (hasOriginalColor && colorPropId != -1 && doorRenderer.material != null)
            {
                doorRenderer.material.SetColor(colorPropId, IsGhost ? ghostColor : originalColor);
            }
        }
    }
}