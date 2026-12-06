using System;
using UnityEngine;

[Serializable]
public struct MovementData
{
    public Vector3 drag;

    public static MovementData Default => new MovementData
    {
        drag = new Vector3(0.9f, 1f, 0.9f)
    };
}
