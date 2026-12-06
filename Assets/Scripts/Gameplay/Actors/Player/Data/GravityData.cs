using System;
using UnityEngine;

[Serializable]
public struct GravityData
{
    public Vector3 gravityDirection;
    public float gravityScale;

    public static GravityData Default => new GravityData
    {
        gravityDirection = Vector3.up,
        gravityScale = -9.81f
    };
}
