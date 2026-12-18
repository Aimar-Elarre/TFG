using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Divide el suelo en una cuadricula y calcula hacia donde debe moverse
/// cada unidad para llegar al objetivo del raton.
/// </summary>
public sealed class FlowFieldSystemController : MonoBehaviour
{
    [SerializeField] private int unitCount = 100;
    [SerializeField] private float spawnRadius = 8f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField, Range(0f, 0.5f)] private float speedVariation = 0.25f;
    [SerializeField] private float turnSpeed = 4f;
    [SerializeField] private float minimumDistance = 0.65f;
    [SerializeField] private float separationWeight = 3f;
    [SerializeField] private float cellSize = 2f;
    [SerializeField] private float flowUpdateInterval = 0.1f;

    private readonly List<Transform> units = new List<Transform>();
    private readonly List<float> unitSpeeds = new List<float>();
    private readonly Dictionary<Vector2Int, Vector3> flowDirections =
        new Dictionary<Vector2Int, Vector3>();

    private Vector3[] unitPositions;
    private Bounds groundBounds;
    private bool hasGroundBounds;
    private float flowUpdateTimer;

    public int ActiveUnitCount => isActiveAndEnabled ? units.Count : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateController()
    {
        var existingController = FindFirstObjectByType<FlowFieldSystemController>();
        if (existingController != null)
            return;

        var controllerObject = new GameObject("Sistema de Campo de Flujo");
        controllerObject.AddComponent<FlowFieldSystemController>();
    }

    private void Awake()
    {
        FindGroundBounds();
        SpawnUnits();
        UpdateFlowField();
    }

    private void Update()
    {
        flowUpdateTimer -= Time.deltaTime;
        if (flowUpdateTimer <= 0f)
        {
            UpdateFlowField();
            flowUpdateTimer = flowUpdateInterval;
        }

        if (unitPositions == null || unitPositions.Length != units.Count)
            unitPositions = new Vector3[units.Count];

        for (int i = 0; i < units.Count; i++)
            unitPositions[i] = units[i].position;

        for (int i = 0; i < units.Count; i++)
            MoveUnit(i, unitPositions);
    }

    private void SpawnUnits()
    {
        Random.InitState(98765);

        Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        Shader fallbackShader = Shader.Find("Standard");

        for (int i = 0; i < unitCount; i++)
        {
            var unitObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            unitObject.name = $"Unidad de flujo {i + 1}";
            unitObject.transform.SetParent(transform);
            unitObject.transform.position = GetSpawnPosition();
            unitObject.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);

            var collider = unitObject.GetComponent<Collider>();
            if (collider != null)
                Destroy(collider);

            var renderer = unitObject.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.material = urpLitShader != null
                    ? new Material(urpLitShader)
                    : new Material(fallbackShader);
                renderer.material.color = Color.Lerp(Color.yellow, new Color(1f, 0.55f, 0f), Random.value);
            }

            units.Add(unitObject.transform);
            unitSpeeds.Add(moveSpeed * Random.Range(1f - speedVariation, 1f + speedVariation));
        }
    }

    private void UpdateFlowField()
    {
        flowDirections.Clear();

        if (!hasGroundBounds)
            return;

        Vector3 target = MouseTargetController.TargetPosition;
        target.y = 0f;

        int minX = Mathf.FloorToInt((groundBounds.min.x - groundBounds.center.x) / cellSize);
        int maxX = Mathf.CeilToInt((groundBounds.max.x - groundBounds.center.x) / cellSize);
        int minZ = Mathf.FloorToInt((groundBounds.min.z - groundBounds.center.z) / cellSize);
        int maxZ = Mathf.CeilToInt((groundBounds.max.z - groundBounds.center.z) / cellSize);

        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                Vector3 cellPosition = new Vector3(
                    groundBounds.center.x + (x * cellSize),
                    0f,
                    groundBounds.center.z + (z * cellSize));

                Vector3 direction = target - cellPosition;
                direction.y = 0f;
                flowDirections[new Vector2Int(x, z)] =
                    direction.sqrMagnitude > 0.01f
                        ? direction.normalized
                        : Vector3.zero;
            }
        }
    }

    private void MoveUnit(int unitIndex, Vector3[] positions)
    {
        Transform unit = units[unitIndex];
        Vector3 position = positions[unitIndex];
        position.y = 0f;

        int x = Mathf.RoundToInt((position.x - groundBounds.center.x) / cellSize);
        int z = Mathf.RoundToInt((position.z - groundBounds.center.z) / cellSize);

        Vector3 direction = Vector3.zero;
        if (flowDirections.TryGetValue(new Vector2Int(x, z), out Vector3 flowDirection))
            direction = flowDirection;

        if (direction.sqrMagnitude < 0.01f)
        {
            direction = MouseTargetController.TargetPosition - unit.position;
            direction.y = 0f;
        }

        Vector3 separation = Vector3.zero;
        for (int i = 0; i < units.Count; i++)
        {
            if (i == unitIndex)
                continue;

            Vector3 difference = position - positions[i];
            difference.y = 0f;
            float distance = difference.magnitude;

            if (distance > 0f && distance < minimumDistance)
            {
                separation += difference.normalized *
                    ((minimumDistance - distance) / minimumDistance);
            }
        }

        direction += separation * separationWeight;

        if (direction.sqrMagnitude > 0.01f)
        {
            direction.Normalize();
            Vector3 desiredPosition =
                unit.position + direction * unitSpeeds[unitIndex] * Time.deltaTime;
            desiredPosition.y = 1f;
            desiredPosition = KeepMinimumDistance(desiredPosition, unitIndex, positions);

            if (hasGroundBounds)
            {
                desiredPosition.x = Mathf.Clamp(
                    desiredPosition.x,
                    groundBounds.min.x,
                    groundBounds.max.x);
                desiredPosition.z = Mathf.Clamp(
                    desiredPosition.z,
                    groundBounds.min.z,
                    groundBounds.max.z);
            }

            unit.position = desiredPosition;

            Quaternion targetRotation =
                Quaternion.LookRotation(direction, Vector3.up);
            unit.rotation = Quaternion.Slerp(
                unit.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);
        }
    }

    private Vector3 GetSpawnPosition()
    {
        const int maxAttempts = 30;
        float minimumSpawnDistance = minimumDistance;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 candidate = new Vector3(
                Random.Range(-spawnRadius, spawnRadius),
                1f,
                Random.Range(-spawnRadius, spawnRadius));

            bool hasEnoughSpace = true;
            for (int i = 0; i < units.Count; i++)
            {
                if (Vector3.Distance(candidate, units[i].position) < minimumSpawnDistance)
                {
                    hasEnoughSpace = false;
                    break;
                }
            }

            if (hasEnoughSpace)
                return candidate;
        }

        return new Vector3(
            Random.Range(-spawnRadius, spawnRadius),
            1f,
            Random.Range(-spawnRadius, spawnRadius));
    }

    private Vector3 KeepMinimumDistance(Vector3 position, int unitIndex, Vector3[] positions)
    {
        for (int i = 0; i < units.Count; i++)
        {
            if (i == unitIndex)
                continue;

            Vector3 difference = position - positions[i];
            difference.y = 0f;
            float distance = difference.magnitude;

            if (distance < minimumDistance)
            {
                if (distance < 0.001f)
                    difference = (unitIndex < i ? Vector3.right : Vector3.left);
                else
                    difference /= distance;

                position.x = positions[i].x + difference.x * minimumDistance;
                position.z = positions[i].z + difference.z * minimumDistance;
            }
        }

        return position;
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
