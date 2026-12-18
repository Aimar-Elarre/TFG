using UnityEngine;

/// <summary>
/// Muestra FPS, tiempo por fotograma y unidades activas en la pantalla.
/// </summary>
public sealed class PerformanceMetricsOverlay : MonoBehaviour
{
    private const float SampleInterval = 0.5f;

    private BoidSystemController boidSystem;
    private FlowFieldSystemController flowFieldSystem;
    private float sampleElapsed;
    private int sampleFrames;
    private float framesPerSecond;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateOverlay()
    {
        var existingOverlay = FindFirstObjectByType<PerformanceMetricsOverlay>();
        if (existingOverlay != null)
            return;

        var overlayObject = new GameObject("Metricas de rendimiento");
        overlayObject.AddComponent<PerformanceMetricsOverlay>();
    }

    private void Update()
    {
        FindSystemsIfNeeded();

        sampleElapsed += Time.unscaledDeltaTime;
        sampleFrames++;

        if (sampleElapsed >= SampleInterval)
        {
            framesPerSecond = sampleFrames / sampleElapsed;
            sampleFrames = 0;
            sampleElapsed = 0f;
        }
    }

    private void OnGUI()
    {
        int activeUnitCount = 0;
        string activeSystemName = "No disponible";

        if (flowFieldSystem != null && flowFieldSystem.isActiveAndEnabled)
        {
            activeUnitCount = flowFieldSystem.ActiveUnitCount;
            activeSystemName = "Campo de Flujo";
        }
        else if (boidSystem != null && boidSystem.isActiveAndEnabled)
        {
            activeUnitCount = boidSystem.ActiveUnitCount;
            activeSystemName = "Boids";
        }

        string frameTime = framesPerSecond > 0f
            ? $"{1000f / framesPerSecond:0.0} ms"
            : "Calculando...";
        string fpsText = framesPerSecond > 0f
            ? $"{framesPerSecond:0}"
            : "Calculando...";

        GUI.Box(new Rect(10f, 10f, 225f, 105f), GUIContent.none);
        GUI.Label(
            new Rect(20f, 18f, 210f, 90f),
            $"Sistema: {activeSystemName}\n" +
            $"FPS: {fpsText}\n" +
            $"Tiempo por fotograma: {frameTime}\n" +
            $"Unidades activas: {activeUnitCount}\n" +
            "Q: cambiar sistema");
    }

    private void FindSystemsIfNeeded()
    {
        if (boidSystem == null)
            boidSystem = FindFirstObjectByType<BoidSystemController>();

        if (flowFieldSystem == null)
            flowFieldSystem = FindFirstObjectByType<FlowFieldSystemController>();
    }
}
