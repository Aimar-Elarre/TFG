using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Cambia entre los sistemas visuales de control de masas.
/// Q alterna entre Boids y Campo de Flujo.
/// </summary>
public sealed class MassControlSwitcher : MonoBehaviour
{
    private BoidSystemController boidSystem;
    private FlowFieldSystemController flowFieldSystem;
    private bool flowFieldActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateSwitcher()
    {
        var existingSwitcher = FindFirstObjectByType<MassControlSwitcher>();
        if (existingSwitcher != null)
            return;

        var switcherObject = new GameObject("Selector de sistemas");
        switcherObject.AddComponent<MassControlSwitcher>();
    }

    private void Awake()
    {
        boidSystem = FindFirstObjectByType<BoidSystemController>();
        flowFieldSystem = FindFirstObjectByType<FlowFieldSystemController>();
        ApplySelection();
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.qKey.wasPressedThisFrame)
        {
            flowFieldActive = !flowFieldActive;
            ApplySelection();
        }
    }

    private void ApplySelection()
    {
        if (boidSystem != null)
            boidSystem.gameObject.SetActive(!flowFieldActive);

        if (flowFieldSystem != null)
            flowFieldSystem.gameObject.SetActive(flowFieldActive);

        Debug.Log(flowFieldActive
            ? "Sistema activo: Campo de Flujo"
            : "Sistema activo: Boids");
    }
}
