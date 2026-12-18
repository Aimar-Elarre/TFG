using UnityEngine;

/// <summary>
/// Guarda la velocidad actual de una unidad.
/// El controlador central calcula las reglas del movimiento.
/// </summary>
public sealed class BoidUnit : MonoBehaviour
{
    public Vector3 Velocity { get; set; }
    public float MoveSpeed { get; set; }
}
