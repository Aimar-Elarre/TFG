using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Crea y mueve una masa de unidades con las reglas sencillas de Boids.
/// Las unidades buscan el objetivo sin intentar mantener una formacion rigida.
/// </summary>
public sealed class BoidSystemController : MonoBehaviour
{
    [SerializeField] private int unitCount = 100;
    [SerializeField] private float neighborDistance = 5f;
    [SerializeField] private float separationDistance = 0.65f;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField, Range(0f, 0.5f)] private float speedVariation = 0.25f;
    [SerializeField] private float turnSpeed = 3f;
    [SerializeField] private float spawnRadius = 8f;
    [SerializeField] private float separationWeight = 2f;
    [SerializeField] private float alignmentWeight = 0.8f;
    [SerializeField] private float cohesionWeight = 0.9f;
    [SerializeField] private float targetWeight = 1.5f;

    private readonly List<BoidUnit> units = new List<BoidUnit>();
    private Vector3[] unitPositions;
    private Bounds groundBounds;
    private bool hasGroundBounds;

    public int ActiveUnitCount => isActiveAndEnabled ? units.Count : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateController()
    {
        var existingController = FindFirstObjectByType<BoidSystemController>();
        if (existingController != null)
            return;

        var controllerObject = new GameObject("Sistema de Boids");
        controllerObject.AddComponent<BoidSystemController>();
    }

    private void Awake()
    {
        FindGroundBounds();
        SpawnUnits();
    }

    private void Update()
    {
        if (unitPositions == null || unitPositions.Length != units.Count)
            unitPositions = new Vector3[units.Count];

        for (int i = 0; i < units.Count; i++)
            unitPositions[i] = units[i].transform.position;

        for (int i = 0; i < units.Count; i++)
            MoveUnit(units[i], i, unitPositions);
    }

    private void SpawnUnits()
    {
        Random.InitState(12345);

        Shader urpLitShader = Shader.Find("Universal Render Pipeline/Lit");
        Shader fallbackShader = Shader.Find("Standard");

        for (int i = 0; i < unitCount; i++)
        {
            var unitObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            unitObject.name = $"Boid {i + 1}";
            unitObject.transform.SetParent(transform);

            Vector3 position = GetSpawnPosition();

            unitObject.transform.position = position;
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
                renderer.material.color = Color.Lerp(Color.blue, Color.cyan, Random.value);
            }

            var unit = unitObject.AddComponent<BoidUnit>();
            unit.MoveSpeed = moveSpeed * Random.Range(1f - speedVariation, 1f + speedVariation);
            Vector3 randomDirection = Random.insideUnitSphere;
            randomDirection.y = 0f;
            unit.Velocity = randomDirection.sqrMagnitude > 0.01f
                ? randomDirection.normalized * unit.MoveSpeed
                : Vector3.forward * unit.MoveSpeed;

            units.Add(unit);
        }
    }

    private void MoveUnit(BoidUnit unit, int unitIndex, Vector3[] positions)
    {
        Vector3 separation = Vector3.zero;
        Vector3 alignment = Vector3.zero;
        Vector3 cohesion = Vector3.zero;
        int nearbyCount = 0;

        for (int i = 0; i < units.Count; i++)
        {
            if (i == unitIndex)
                continue;

            Vector3 difference = positions[unitIndex] - positions[i];
            difference.y = 0f;
            float distance = difference.magnitude;

            if (distance <= 0f || distance >= neighborDistance)
                continue;

            nearbyCount++;
            alignment += units[i].Velocity;
            cohesion += positions[i];

            if (distance < separationDistance)
                separation += difference.normalized *
                    ((separationDistance - distance) / separationDistance);
        }

        Vector3 desiredDirection = Vector3.zero;

        if (nearbyCount > 0)
        {
            alignment = (alignment / nearbyCount).normalized;
            cohesion = ((cohesion / nearbyCount) - unit.transform.position).normalized;

            desiredDirection += separation.normalized * separationWeight;
            desiredDirection += alignment * alignmentWeight;
            desiredDirection += cohesion * cohesionWeight;
        }

        Vector3 toTarget = MouseTargetController.TargetPosition - unit.transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude > 0.01f)
            desiredDirection += toTarget.normalized * targetWeight;

        desiredDirection += GetBoundaryDirection(unit.transform.position);

        if (desiredDirection.sqrMagnitude < 0.01f)
            desiredDirection = unit.Velocity.normalized;

        Vector3 desiredVelocity = desiredDirection.normalized * unit.MoveSpeed;
        unit.Velocity = Vector3.Lerp(unit.Velocity, desiredVelocity, turnSpeed * Time.deltaTime);

        if (unit.Velocity.sqrMagnitude > 0.01f)
            unit.Velocity = unit.Velocity.normalized * unit.MoveSpeed;

        Vector3 newPosition = unit.transform.position + unit.Velocity * Time.deltaTime;
        newPosition.y = 1f;
        newPosition = KeepMinimumDistance(newPosition, unitIndex, positions);

        if (hasGroundBounds)
        {
            newPosition.x = Mathf.Clamp(newPosition.x, groundBounds.min.x, groundBounds.max.x);
            newPosition.z = Mathf.Clamp(newPosition.z, groundBounds.min.z, groundBounds.max.z);
        }

        unit.transform.position = newPosition;

        if (unit.Velocity.sqrMagnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(unit.Velocity.normalized, Vector3.up);
            unit.transform.rotation = Quaternion.Slerp(
                unit.transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);
        }
    }

    private Vector3 GetSpawnPosition()
    {
        const int maxAttempts = 30;
        float minimumSpawnDistance = separationDistance;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            Vector3 candidate = new Vector3(
                Random.Range(-spawnRadius, spawnRadius),
                1f,
                Random.Range(-spawnRadius, spawnRadius));

            bool hasEnoughSpace = true;
            for (int i = 0; i < units.Count; i++)
            {
                if (Vector3.Distance(candidate, units[i].transform.position) < minimumSpawnDistance)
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

            if (distance < separationDistance)
            {
                if (distance < 0.001f)
                    difference = (unitIndex < i ? Vector3.right : Vector3.left);
                else
                    difference /= distance;

                position.x = positions[i].x + difference.x * separationDistance;
                position.z = positions[i].z + difference.z * separationDistance;
            }
        }

        return position;
    }

    private Vector3 GetBoundaryDirection(Vector3 position)
    {
        if (!hasGroundBounds)
            return Vector3.zero;

        Vector3 direction = Vector3.zero;
        float boundaryMargin = 3f;

        if (position.x < groundBounds.min.x + boundaryMargin)
            direction.x += 1f;
        if (position.x > groundBounds.max.x - boundaryMargin)
            direction.x -= 1f;
        if (position.z < groundBounds.min.z + boundaryMargin)
            direction.z += 1f;
        if (position.z > groundBounds.max.z - boundaryMargin)
            direction.z -= 1f;

        return direction.normalized;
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
