using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Convierte la posicion del raton en una posicion sobre el suelo.
/// El simulador puede leer TargetPosition para mover unidades hacia el objetivo.
/// </summary>
public sealed class MouseTargetController : MonoBehaviour
{
    public static Vector3 TargetPosition { get; private set; }

    [SerializeField] private float markerHeight = 0.25f;
    [SerializeField] private float smoothSpeed = 20f;

    private Transform marker;
    private Camera sceneCamera;
    private Plane groundPlane;
    private Bounds groundBounds;
    private bool hasGroundBounds;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateController()
    {
        var existingController = FindFirstObjectByType<MouseTargetController>();
        if (existingController != null)
            return;

        var controllerObject = new GameObject("Controlador de objetivo");
        controllerObject.AddComponent<MouseTargetController>();
    }

    private void Awake()
    {
        sceneCamera = Camera.main;
        groundPlane = new Plane(Vector3.up, Vector3.zero);

        CreateMarker();
        FindGroundBounds();

        TargetPosition = Vector3.zero;
    }

    private void Update()
    {
        if (sceneCamera == null || Mouse.current == null)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Ray mouseRay = sceneCamera.ScreenPointToRay(mousePosition);

        if (!groundPlane.Raycast(mouseRay, out float distance))
            return;

        Vector3 hitPosition = mouseRay.GetPoint(distance);

        if (hasGroundBounds)
        {
            hitPosition.x = Mathf.Clamp(hitPosition.x, groundBounds.min.x, groundBounds.max.x);
            hitPosition.z = Mathf.Clamp(hitPosition.z, groundBounds.min.z, groundBounds.max.z);
        }

        TargetPosition = hitPosition;
        marker.position = Vector3.Lerp(
            marker.position,
            new Vector3(TargetPosition.x, markerHeight, TargetPosition.z),
            1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
    }

    private void CreateMarker()
    {
        marker = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
        marker.name = "Objetivo del raton";
        marker.position = new Vector3(0f, markerHeight, 0f);
        marker.localScale = Vector3.one * 0.8f;

        var markerCollider = marker.GetComponent<Collider>();
        if (markerCollider != null)
            Destroy(markerCollider);

        var markerRenderer = marker.GetComponent<Renderer>();
        if (markerRenderer != null)
        {
            Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            markerRenderer.material = urpLitShader != null
                ? new Material(urpLitShader)
                : new Material(Shader.Find("Standard"));

            markerRenderer.material.color = Color.red;
        }
    }

    private void FindGroundBounds()
    {
        var ground = GameObject.Find("Suelo");
        if (ground == null)
            return;

        var groundCollider = ground.GetComponent<Collider>();
        if (groundCollider == null)
            return;

        groundBounds = groundCollider.bounds;
        hasGroundBounds = true;
    }
}
